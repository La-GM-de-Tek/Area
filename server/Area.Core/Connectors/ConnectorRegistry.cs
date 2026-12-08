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

    private static void EnsureUniqueIds(string connectorId, string kind, IEnumerable<string> ids)
    {
        var duplicate = ids.GroupBy(id => id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Connector '{connectorId}' declares {kind} '{duplicate.Key}' twice.");
        }
    }
}
