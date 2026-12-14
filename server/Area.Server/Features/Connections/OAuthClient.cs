using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Area.Server.Features.Connections;

/// <summary>
/// Calls the token endpoints of the OAuth2 services. Never logs a token or a code.
/// </summary>
public sealed partial class OAuthClient(IHttpClientFactory httpClients, TimeProvider clock, ILogger<OAuthClient> logger)
{
    public const string HttpClientName = "oauth";

    public sealed record Tokens(string AccessToken, string? RefreshToken, DateTimeOffset? ExpiresAt, IReadOnlyList<string> Scopes);

    public enum RefreshOutcome
    {
        Refreshed,

        /// <summary>The service refused the refresh token (<c>invalid_grant</c>): the user revoked the access.</summary>
        Revoked,
    }

    public async Task<Tokens?> ExchangeCodeAsync(
        OAuthServices.OAuthService service, string code, string redirectUri, string codeVerifier, CancellationToken ct)
    {
        using HttpResponseMessage response = await PostAsync(service.TokenEndpoint, new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = service.ClientId,
            ["client_secret"] = service.ClientSecret,
            ["code_verifier"] = codeVerifier,
        }, ct);

        if (!response.IsSuccessStatusCode)
        {
            LogTokenEndpointRefused(logger, service.Name, (int)response.StatusCode);
            return null;
        }

        return await ReadAsync(service, response, previousRefreshToken: null, ct);
    }

    /// <exception cref="HttpRequestException">The service could not be reached or failed: try again later.</exception>
    public async Task<(RefreshOutcome Outcome, Tokens? Tokens)> RefreshAsync(
        OAuthServices.OAuthService service, string refreshToken, CancellationToken ct)
    {
        using HttpResponseMessage response = await PostAsync(service.TokenEndpoint, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = service.ClientId,
            ["client_secret"] = service.ClientSecret,
        }, ct);

        if (response.IsSuccessStatusCode)
        {
            Tokens? tokens = await ReadAsync(service, response, refreshToken, ct);
            return tokens is null
                ? throw new HttpRequestException($"The token endpoint of {service.Name} answered an unreadable body.")
                : (RefreshOutcome.Refreshed, tokens);
        }

        if (await IsInvalidGrantAsync(response, ct))
        {
            return (RefreshOutcome.Revoked, null);
        }

        LogTokenEndpointRefused(logger, service.Name, (int)response.StatusCode);
        throw new HttpRequestException(
            $"The token endpoint of {service.Name} answered {(int)response.StatusCode}.", null, response.StatusCode);
    }

    /// <summary>Best effort: a failure is logged, the local tokens are deleted anyway.</summary>
    public async Task RevokeAsync(OAuthServices.OAuthService service, string token, CancellationToken ct)
    {
        if (service.RevocationEndpoint is null)
        {
            return;
        }

        try
        {
            using HttpResponseMessage response = await PostAsync(
                service.RevocationEndpoint, new Dictionary<string, string> { ["token"] = token }, ct);

            if (!response.IsSuccessStatusCode)
            {
                LogRevocationFailed(logger, service.Name, (int)response.StatusCode, null);
            }
        }
        catch (HttpRequestException e)
        {
            LogRevocationFailed(logger, service.Name, null, e);
        }
    }

    private async Task<HttpResponseMessage> PostAsync(string endpoint, Dictionary<string, string> form, CancellationToken ct)
    {
        using HttpClient http = httpClients.CreateClient(HttpClientName);
        using FormUrlEncodedContent content = new(form);
        return await http.PostAsync(endpoint, content, ct);
    }

    private async Task<Tokens?> ReadAsync(
        OAuthServices.OAuthService service, HttpResponseMessage response, string? previousRefreshToken, CancellationToken ct)
    {
        TokenResponse? body;
        try
        {
            body = await response.Content.ReadFromJsonAsync<TokenResponse>(ct);
        }
        catch (JsonException)
        {
            body = null;
        }

        if (body is not { AccessToken: { Length: > 0 } accessToken })
        {
            LogUnreadableBody(logger, service.Name);
            return null;
        }

        DateTimeOffset? expiresAt = body.ExpiresIn is > 0 ? clock.GetUtcNow().AddSeconds(body.ExpiresIn.Value) : null;
        // Absent scope means "what was asked" (RFC 6749 §5.1).
        IReadOnlyList<string> scopes = body.Scope is { Length: > 0 } scope
            ? scope.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            : service.Scopes;

        // A refresh answer usually omits the refresh token: the old one stays valid.
        return new Tokens(accessToken, body.RefreshToken ?? previousRefreshToken, expiresAt, scopes);
    }

    private static async Task<bool> IsInvalidGrantAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode is not (System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Unauthorized))
        {
            return false;
        }

        try
        {
            ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ct);
            return error?.Error == "invalid_grant";
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token endpoint of {Service} answered {Status}")]
    private static partial void LogTokenEndpointRefused(ILogger logger, string service, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token endpoint of {Service} answered an unreadable body")]
    private static partial void LogUnreadableBody(ILogger logger, string service);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not revoke a token of {Service} (status {Status})")]
    private static partial void LogRevocationFailed(ILogger logger, string service, int? status, Exception? e);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int? ExpiresIn,
        [property: JsonPropertyName("scope")] string? Scope);

    private sealed record ErrorResponse([property: JsonPropertyName("error")] string? Error);
}
