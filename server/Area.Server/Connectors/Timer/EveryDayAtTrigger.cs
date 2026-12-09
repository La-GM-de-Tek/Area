using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class EveryDayAtTrigger : ITrigger
{
    public string Id => "every_day_at";

    public string Description => "Fires every day at the given time (UTC).";

    public ParamSchema Params { get; } = new([new ParamDefinition("time", "time", "Time of day, HH:mm (UTC).")]);

    public IReadOnlyList<string> Outputs { get; } = ["date", "time"];

    // TODO: implement with the HookScheduler
    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct) =>
        throw new NotImplementedException();
}
