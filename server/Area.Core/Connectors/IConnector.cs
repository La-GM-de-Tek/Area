namespace Area.Core.Connectors;

public interface IConnector
{
    string Id { get; }

    AuthKind Auth { get; }

    IReadOnlyList<ITrigger> Triggers { get; }

    IReadOnlyList<IReaction> Reactions { get; }
}

public enum AuthKind
{
    None,
    OAuth2,
}
