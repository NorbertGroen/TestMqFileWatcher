namespace TestMqFileWatcher;

public class QueueManagerOptions
{
    public string QueueManagerName { get; set; } = "";
    public string HostName { get; set; } = "";
    public int Port { get; set; } = 1414;
    public string Channel { get; set; } = "";
    public string? UserName { get; set; }
    public string? Password { get; set; }
}

public class WatcherOptions
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Filter { get; set; } = "*.*";
    public string QueueName { get; set; } = "";
}
