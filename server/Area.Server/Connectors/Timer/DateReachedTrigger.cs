using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class DateReachedTrigger : ITrigger
{
    public string Id => "date_reached";

    public string Description => "Fires once, when the given date and time is reached.";

    public ParamSchema Params { get; } = new([new ParamDefinition("at", "datetime", "Date and time, ISO 8601.")]);

    public IReadOnlyList<string> Outputs { get; } = ["date", "time"];

    // TODO: implement with the HookScheduler
    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct) =>
        throw new NotImplementedException();
}
