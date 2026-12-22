using System.Threading.Channels;

namespace TestMqFileWatcher;

public class FolderWatcherWorker : BackgroundService
{
    private readonly WatcherOptions _options;
    private readonly QueueManagerOptions _queueManager;
    private readonly ILogger _logger;
    private readonly Channel<string> _files = Channel.CreateUnbounded<string>();
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);

    public FolderWatcherWorker(WatcherOptions options, QueueManagerOptions queueManager, ILogger logger)
    {
        _options = options;
        _queueManager = queueManager;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Directory.CreateDirectory(_options.Path);

        using var watcher = new FileSystemWatcher(_options.Path, _options.Filter)
        {
            IncludeSubdirectories = false,
            InternalBufferSize = 64 * 1024
        };
        watcher.Created += (_, e) => Enqueue(e.FullPath);
        watcher.Renamed += (_, e) => Enqueue(e.FullPath);
        watcher.Error += (_, e) => _logger.LogError(e.GetException(), "[{Name}] Watcher error", _options.Name);
        watcher.EnableRaisingEvents = true;

        // Bestanden die er al lagen voordat de watcher startte
        foreach (var file in Directory.EnumerateFiles(_options.Path, _options.Filter, SearchOption.TopDirectoryOnly))
            Enqueue(file);

        _logger.LogInformation("[{Name}] Watching {Path} ({Filter}) -> {Queue}", _options.Name, _options.Path, _options.Filter, _options.QueueName);

        using var sender = new QueueSender(_queueManager, _options.QueueName);
        try
        {
            await foreach (var file in _files.Reader.ReadAllAsync(stoppingToken))
                await ProcessAsync(file, sender, stoppingToken);
        }
        catch (OperationCanceledException ex) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation(ex, "[{Name}] Watcher stopped", _options.Name);
        }
    }

    private void Enqueue(string path)
    {
        lock (_pending)
            if (!_pending.Add(path)) return;
        _files.Writer.TryWrite(path);
    }

    private async Task ProcessAsync(string path, QueueSender sender, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (!File.Exists(path)) return;
                    var text = await ReadWhenReadyAsync(path, ct);
                    sender.Send(text);
                    _logger.LogInformation("[{Name}] Sent {File} to {Queue}", _options.Name, path, _options.QueueName);
                    File.Delete(path);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "[{Name}] Failed to send {File}, retrying in 5s", _options.Name, path);
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                }
            }
        }
        finally
        {
            lock (_pending) _pending.Remove(path);
        }
    }

    // Wacht tot de schrijver klaar is (bestand niet meer vergrendeld)
    private static async Task<string> ReadWhenReadyAsync(string path, CancellationToken ct)
    {
        const int maxRetries = 20;
        for (var attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                return await ReadFileAsync(path, ct);
            }
            catch (IOException)
            {
                await Task.Delay(500, ct);
            }
        }

        return await ReadFileAsync(path, ct);
    }

    private static async Task<string> ReadFileAsync(string path, CancellationToken ct)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(fs);
        return await reader.ReadToEndAsync(ct);
    }
}
