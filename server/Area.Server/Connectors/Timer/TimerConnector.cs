using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class TimerConnector : IConnector
{
    public string Id => "timer";

    public AuthKind Auth => AuthKind.None;

    public IReadOnlyList<ITrigger> Triggers { get; } = [new EveryDayAtTrigger(), new DateReachedTrigger()];

    public IReadOnlyList<IReaction> Reactions { get; } = [];
}
