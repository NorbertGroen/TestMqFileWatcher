using TestMqFileWatcher;

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MQCLNTCF")))
{
    Environment.SetEnvironmentVariable("MQCLNTCF", Path.Combine(AppContext.BaseDirectory, "mqclient.ini"));
}

var builder = Host.CreateApplicationBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets(typeof(FolderWatcherWorker).Assembly, optional: true);
}

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "TestMqFileWatcher";
});

var queueManager = builder.Configuration
    .GetRequiredSection("QueueManager")
    .Get<QueueManagerOptions>()
    ?? throw new InvalidOperationException("QueueManager configuration is required.");

var watchers = builder.Configuration
    .GetSection("Watchers")
    .Get<List<WatcherOptions>>() ?? new();

RegisterWatchers(builder.Services, watchers, queueManager);

using var host = builder.Build();
await host.RunAsync();

static void RegisterWatchers(
    IServiceCollection services,
    List<WatcherOptions> watchers,
    QueueManagerOptions queueManager)
{
    for (var index = 0; index < watchers.Count; index++)
    {
        var watcher = watchers[index];
        if (string.IsNullOrWhiteSpace(watcher.Name))
        {
            watcher.Name = $"Watcher{index + 1}";
        }

        services.AddSingleton<IHostedService>(serviceProvider =>
        {
            var logger = serviceProvider
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger($"FileWatcher.{watcher.Name}");

            return new FolderWatcherWorker(watcher, queueManager, logger);
        });
    }
}
