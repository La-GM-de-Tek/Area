namespace Area.Server.Engine;

public sealed class EngineOptions
{
    public const string Section = "Engine";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);

    public int PollParallelism { get; set; } = 4;

    public TimeSpan WorkerIdleDelay { get; set; } = TimeSpan.FromSeconds(2);
}
