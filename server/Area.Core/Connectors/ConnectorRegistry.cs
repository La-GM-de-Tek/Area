namespace Area.Core.Connectors;

public sealed class ConnectorRegistry
{
    private readonly Dictionary<string, IConnector> _byId;

    public ConnectorRegistry(IEnumerable<IConnector> connectors)
    {
        _byId = new Dictionary<string, IConnector>(StringComparer.Ordinal);
        foreach (var connector in connectors)
        {
            if (!_byId.TryAdd(connector.Id, connector))
            {
                throw new InvalidOperationException($"Connector '{connector.Id}' is registered twice.");
            }

            EnsureUniqueIds(connector.Id, "trigger", connector.Triggers.Select(t => t.Id));
            EnsureUniqueIds(connector.Id, "reaction", connector.Reactions.Select(r => r.Id));
        }
    }

    public IReadOnlyCollection<IConnector> All => _byId.Values;

    public IConnector? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The connector of a <c>connector.component</c> type, e.g. <c>gmail</c> for <c>gmail.send_mail</c>.</summary>
    public IConnector? ConnectorOf(string type) => Split(type).Connector;

    public ITrigger? FindTrigger(string type) => Split(type) is ({ } connector, var id) ? connector.Triggers.FirstOrDefault(t => t.Id == id) : null;

    public IReaction? FindReaction(string type) => Split(type) is ({ } connector, var id) ? connector.Reactions.FirstOrDefault(r => r.Id == id) : null;

    private (IConnector? Connector, string Id) Split(string type)
    {
        var dot = type.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? (null, string.Empty) : (Find(type[..dot]), type[(dot + 1)..]);
    }

    private static void EnsureUniqueIds(string connectorId, string kind, IEnumerable<string> ids)
    {
        var duplicate = ids.GroupBy(id => id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Connector '{connectorId}' declares {kind} '{duplicate.Key}' twice.");
        }
    }
}
