namespace Area.Core.Connectors;

/// <summary>
/// Gives the access token of the workflow owner for an OAuth2 service.
/// Implemented by the server, which reads and refreshes the stored tokens.
/// </summary>
public interface IAccessTokenSource
{
    /// <exception cref="ConnectionRequiredException">The user has not connected the service, or its access was revoked.</exception>
    Task<string> GetAsync(string connectorId, CancellationToken ct);
}

public sealed class ConnectionRequiredException(string connectorId, string message) : InvalidOperationException(message)
{
    public string ConnectorId { get; } = connectorId;
    public static ConnectionRequiredException NotConnected(string connectorId) =>
        new(connectorId, $"The '{connectorId}' service is not connected. Connect it on the Connections page.");
    public static ConnectionRequiredException Revoked(string connectorId) =>
        new(connectorId, $"Access to the '{connectorId}' service was revoked or expired. Connect it again on the Connections page.");
}

public sealed class NoAccessTokens : IAccessTokenSource
{
    public static readonly NoAccessTokens Instance = new();
    public Task<string> GetAsync(string connectorId, CancellationToken ct) =>
        throw ConnectionRequiredException.NotConnected(connectorId);
}
