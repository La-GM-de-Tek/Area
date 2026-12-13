using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class TimerConnector(TimeProvider time) : IConnector
{
    public string Id => "timer";

    public AuthKind Auth => AuthKind.None;

    public IReadOnlyList<ITrigger> Triggers { get; } = [new EveryDayAtTrigger(time), new DateReachedTrigger(time)];

    public IReadOnlyList<IReaction> Reactions { get; } = [];
}
