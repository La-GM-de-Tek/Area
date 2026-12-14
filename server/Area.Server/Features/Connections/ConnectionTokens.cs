using Area.Core.Connectors;
using Area.Server.Infra;
using Area.Server.Infra.Crypto;
using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;

namespace Area.Server.Features.Connections;

/// <summary>
/// Reads, encrypts and refreshes the tokens of <c>service_connections</c>.
/// The connectors only ever see a decrypted access token, through <see cref="IAccessTokenSource"/>.
/// </summary>
public sealed partial class ConnectionTokens(
    AreaDbContext db,
    ITokenProtector protector,
    OAuthServices services,
    OAuthClient client,
    TimeProvider clock,
    ILogger<ConnectionTokens> logger)
{
    /// <summary>An access token is refreshed when it expires within this delay.</summary>
    public static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);

    public IAccessTokenSource For(Guid userId) => new Source(this, userId);

    public async Task<string> GetAccessTokenAsync(Guid userId, string service, CancellationToken ct)
    {
        ServiceConnection connection = await db.ServiceConnections
            .FirstOrDefaultAsync(c => c.UserId == userId && c.Service == service, ct)
            ?? throw ConnectionRequiredException.NotConnected(service);

        DateTimeOffset now = clock.GetUtcNow();
        if (connection.AccessTokenExpiresAt is not { } expiresAt || expiresAt - RefreshMargin > now)
        {
            return protector.Unprotect(connection.AccessToken, AccessContext(connection));
        }

        if (connection.RefreshToken is null)
        {
            throw ConnectionRequiredException.Revoked(service);
        }

        OAuthServices.OAuthService settings = services.Find(service)
            ?? throw new InvalidOperationException($"The '{service}' service is not configured on this server.");
        string refreshToken = protector.Unprotect(connection.RefreshToken, RefreshContext(connection));
        (OAuthClient.RefreshOutcome outcome, OAuthClient.Tokens? tokens) = await client.RefreshAsync(settings, refreshToken, ct);

        if (outcome == OAuthClient.RefreshOutcome.Revoked)
        {
            // The user revoked the access on the service side: the stored tokens are useless.
            db.ServiceConnections.Remove(connection);
            await db.SaveChangesAsync(ct);
            LogRevoked(logger, service, userId);
            throw ConnectionRequiredException.Revoked(service);
        }

        Store(connection, tokens!);
        await db.SaveChangesAsync(ct);
        return tokens!.AccessToken;
    }

    /// <summary>Encrypts the tokens into the connection. The caller saves.</summary>
    public void Store(ServiceConnection connection, OAuthClient.Tokens tokens)
    {
        connection.AccessToken = protector.Protect(tokens.AccessToken, AccessContext(connection));
        if (tokens.RefreshToken is not null)
        {
            connection.RefreshToken = protector.Protect(tokens.RefreshToken, RefreshContext(connection));
        }

        connection.AccessTokenExpiresAt = tokens.ExpiresAt;
        connection.Scopes = string.Join(' ', tokens.Scopes);
        connection.UpdatedAt = clock.GetUtcNow();
    }

    /// <summary>The token to revoke on disconnection: the refresh token revokes the whole grant at Google.</summary>
    public string RevocableToken(ServiceConnection connection) =>
        connection.RefreshToken is not null
            ? protector.Unprotect(connection.RefreshToken, RefreshContext(connection))
            : protector.Unprotect(connection.AccessToken, AccessContext(connection));

    private static string AccessContext(ServiceConnection c) => $"{c.UserId}:{c.Service}:access";

    private static string RefreshContext(ServiceConnection c) => $"{c.UserId}:{c.Service}:refresh";

    [LoggerMessage(Level = LogLevel.Information, Message = "The {Service} connection of user {UserId} was revoked, it is removed")]
    private static partial void LogRevoked(ILogger logger, string service, Guid userId);

    private sealed class Source(ConnectionTokens tokens, Guid userId) : IAccessTokenSource
    {
        public Task<string> GetAsync(string connectorId, CancellationToken ct) =>
            tokens.GetAccessTokenAsync(userId, connectorId, ct);
    }
}
