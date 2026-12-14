using Area.Core.Connectors;

namespace Area.Server.Connectors.Console;

public sealed class ConsoleConnector(ILogger<ConsoleConnector> logger) : IConnector
{
    public string Id => "console";

    public AuthKind Auth => AuthKind.None;

    public IReadOnlyList<ITrigger> Triggers { get; } = [];

    public IReadOnlyList<IReaction> Reactions { get; } = [new PrintReaction(logger)];
}
