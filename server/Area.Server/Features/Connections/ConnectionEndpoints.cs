using System.Security.Claims;
using Area.Server.Features.Auth;
using Area.Server.Infra;
using Area.Server.Infra.Crypto;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Area.Server.Features.Connections;

/// <summary>
/// Connects a user's account to an OAuth2 service (authorization code + PKCE, state and code used once):
/// <c>authorize</c> (client) → service login → <c>callback</c> (service) → <c>complete</c> (client).
/// The one-time code lets the server check that the user who completes is the one who started.
/// </summary>
public static partial class ConnectionEndpoints
{
    public const string AccessDeniedError = "access_denied";
    public const string ConnectionFailedError = "connection_failed";
    public sealed record ConnectionDto(string Service, DateTimeOffset ConnectedAt);
    public sealed record AuthorizeConnectionRequest(string? RedirectUri);
    public sealed record AuthorizeConnectionResponse(string AuthorizationUrl);
    public sealed record CompleteConnectionRequest(string? Code);

    public static IEndpointRouteBuilder MapConnections(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/connections").WithTags("Connections");
        group.MapGet(string.Empty, List).WithName("listConnections").RequireAuthorization();
        group.MapDelete("/{service}", Disconnect).WithName("disconnectService").RequireAuthorization();
        group.MapPost("/{service}/authorize", Authorize).WithName("authorizeService")
            .RequireAuthorization().RequireRateLimiting(AuthRateLimiting.Policy);
        group.MapGet("/{service}/callback", Callback).WithName("handleServiceCallback")
            .RequireRateLimiting(AuthRateLimiting.Policy);
        group.MapPost("/{service}/complete", Complete).WithName("completeServiceConnection")
            .RequireAuthorization().RequireRateLimiting(AuthRateLimiting.Policy);
        return app;
    }

    private static async Task<IResult> List(ClaimsPrincipal user, AreaDbContext db, CancellationToken ct)
    {
        Guid userId = user.UserId();
        List<ConnectionDto> connections = await db.ServiceConnections
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Service)
            .Select(c => new ConnectionDto(c.Service, c.ConnectedAt))
            .ToListAsync(ct);
        return Results.Ok(connections);
    }

    private static async Task<IResult> Disconnect(
        string service,
        ClaimsPrincipal user,
        AreaDbContext db,
        ConnectionTokens tokens,
        OAuthServices services,
        OAuthClient client,
        CancellationToken ct)
    {
        Guid userId = user.UserId();
        ServiceConnection? connection = await db.ServiceConnections
            .FirstOrDefaultAsync(c => c.UserId == userId && c.Service == service, ct);

        if (connection is null)
        {
            return NotFound("This service is not connected.");
        }

        if (services.Find(service) is { } settings)
        {
            await client.RevokeAsync(settings, tokens.RevocableToken(connection), ct);
        }

        db.ServiceConnections.Remove(connection);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Authorize(
        string service,
        AuthorizeConnectionRequest request,
        ClaimsPrincipal user,
        [AsParameters] Services deps,
        CancellationToken ct)
    {
        if (deps.OAuth.Find(service) is not { } settings)
        {
            return UnknownService();
        }

        AuthOptions options = deps.Options.Value;
        if (request.RedirectUri is null || !options.AllowedRedirectUris.Contains(request.RedirectUri, StringComparer.Ordinal))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["redirectUri"] = ["Not in the server's allow list."],
            });
        }

        string state = SecretTokens.New();
        ConnectionRequest pending = new()
        {
            Id = Guid.CreateVersion7(),
            UserId = user.UserId(),
            Service = settings.Name,
            StateHash = SecretTokens.Hash(state),
            CodeVerifier = SecretTokens.New(),
            RedirectUri = request.RedirectUri,
            ExpiresAt = deps.Clock.GetUtcNow() + options.OidcLoginLifetime,
        };
        deps.Db.ConnectionRequests.Add(pending);
        await deps.Db.SaveChangesAsync(ct);

        Dictionary<string, string?> parameters = new()
        {
            ["response_type"] = "code",
            ["client_id"] = settings.ClientId,
            ["redirect_uri"] = CallbackUrl(options, settings.Name),
            ["scope"] = string.Join(' ', settings.Scopes),
            ["state"] = state,
            ["code_challenge"] = SecretTokens.S256(pending.CodeVerifier),
            ["code_challenge_method"] = "S256",
        };
        foreach ((string key, string value) in settings.ExtraAuthorizationParameters)
        {
            parameters[key] = value;
        }

        return Results.Ok(new AuthorizeConnectionResponse(QueryHelpers.AddQueryString(settings.AuthorizationEndpoint, parameters)));
    }

    private static async Task<IResult> Callback(
        [AsParameters] CallbackQuery query,
        [AsParameters] Services deps,
        HttpContext http,
        ILogger<ConnectionRequest> logger,
        CancellationToken ct)
    {
        if (deps.OAuth.Find(query.Service) is not { } settings)
        {
            return UnknownService();
        }

        ConnectionRequest? pending = await ConsumeStateAsync(deps, settings.Name, query.State, ct);
        if (pending is null)
        {
            LogRejectedState(logger, settings.Name, AuthRateLimiting.ClientAddress(http));
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest, title: "Unknown, expired or already used state.");
        }

        if (query.Error is not null || string.IsNullOrEmpty(query.Code))
        {
            string error = query.Error == AccessDeniedError ? AccessDeniedError : ConnectionFailedError;
            return BackToClient(pending.RedirectUri, "error", error);
        }

        string code = SecretTokens.New();
        pending.CodeHash = SecretTokens.Hash(code);
        pending.ServiceCode = deps.Protector.Protect(query.Code, ServiceCodeContext(pending));
        pending.CodeExpiresAt = deps.Clock.GetUtcNow() + deps.Options.Value.LoginCodeLifetime;
        await deps.Db.SaveChangesAsync(ct);

        return BackToClient(pending.RedirectUri, "code", code);
    }

    private static async Task<IResult> Complete(
        string service,
        CompleteConnectionRequest request,
        ClaimsPrincipal user,
        [AsParameters] Services deps,
        ConnectionTokens tokens,
        OAuthClient client,
        CancellationToken ct)
    {
        if (deps.OAuth.Find(service) is not { } settings)
        {
            return UnknownService();
        }

        if (string.IsNullOrEmpty(request.Code))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["Required."] });
        }

        byte[] codeHash = SecretTokens.Hash(request.Code);
        DateTimeOffset now = deps.Clock.GetUtcNow();
        int consumed = await deps.Db.ConnectionRequests
            .Where(r => r.CodeHash == codeHash && r.Service == settings.Name && r.CompletedAt == null && r.CodeExpiresAt > now)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.CompletedAt, now), ct);

        if (consumed == 0)
        {
            return InvalidCode();
        }

        ConnectionRequest pending = await deps.Db.ConnectionRequests.AsNoTracking().SingleAsync(r => r.CodeHash == codeHash, ct);
        if (pending.UserId != user.UserId())
        {
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Another user started this connection.");
        }

        string serviceCode = deps.Protector.Unprotect(pending.ServiceCode!, ServiceCodeContext(pending));
        OAuthClient.Tokens? granted = await client.ExchangeCodeAsync(
            settings, serviceCode, CallbackUrl(deps.Options.Value, settings.Name), pending.CodeVerifier, ct);

        if (granted is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The service refused the authorization.");
        }

        string[] missing = [.. settings.Scopes.Except(granted.Scopes, StringComparer.Ordinal)];
        if (missing.Length > 0)
        {
            await client.RevokeAsync(settings, granted.RefreshToken ?? granted.AccessToken, ct);
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["scope"] = [$"Every permission is needed. Missing: {string.Join(", ", missing)}."],
            });
        }

        ServiceConnection connection = await SaveConnectionAsync(deps.Db, tokens, pending, granted, now, ct);
        return Results.Ok(new ConnectionDto(connection.Service, connection.ConnectedAt));
    }

    private static async Task<ServiceConnection> SaveConnectionAsync(
        AreaDbContext db,
        ConnectionTokens tokens,
        ConnectionRequest pending,
        OAuthClient.Tokens granted,
        DateTimeOffset now,
        CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            ServiceConnection? connection = await db.ServiceConnections
                .FirstOrDefaultAsync(c => c.UserId == pending.UserId && c.Service == pending.Service, ct);

            if (connection is null)
            {
                connection = new ServiceConnection
                {
                    Id = Guid.CreateVersion7(),
                    UserId = pending.UserId,
                    Service = pending.Service,
                    AccessToken = string.Empty,
                    Scopes = string.Empty,
                    ConnectedAt = now,
                };
                db.ServiceConnections.Add(connection);
            }
            else
            {
                connection.ConnectedAt = now;
            }

            tokens.Store(connection, granted);

            try
            {
                await db.SaveChangesAsync(ct);
                return connection;
            }
            catch (DbUpdateException e) when (e.IsUniqueViolation() && attempt == 0)
            {
                // Two completions of the same service at once: the second one updates the first.
                db.ChangeTracker.Clear();
            }
        }
    }

    private static async Task<ConnectionRequest?> ConsumeStateAsync(
        Services deps, string service, string? state, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(state))
        {
            return null;
        }

        byte[] stateHash = SecretTokens.Hash(state);
        DateTimeOffset now = deps.Clock.GetUtcNow();
        int consumed = await deps.Db.ConnectionRequests
            .Where(r => r.StateHash == stateHash && r.Service == service && r.StateConsumedAt == null && r.ExpiresAt > now)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.StateConsumedAt, now), ct);

        return consumed == 0 ? null : await deps.Db.ConnectionRequests.SingleAsync(r => r.StateHash == stateHash, ct);
    }

    private static string CallbackUrl(AuthOptions options, string service) =>
        $"{options.ServerPublicUrl.TrimEnd('/')}/connections/{service}/callback";

    private static string ServiceCodeContext(ConnectionRequest pending) => $"{pending.Id}:{pending.Service}:code";

    private static IResult BackToClient(string redirectUri, string key, string value) =>
        Results.Redirect(QueryHelpers.AddQueryString(redirectUri, key, value));

    private static IResult InvalidCode() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["code"] = ["Unknown, expired or already used code."],
        });

    private static IResult UnknownService() => NotFound("Unknown service, or not configured on this server.");

    private static IResult NotFound(string title) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: title);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Rejected a {Service} connection callback with an unknown, expired or used state from {RemoteAddress}")]
    private static partial void LogRejectedState(ILogger logger, string service, string remoteAddress);

    private sealed record CallbackQuery(
        [FromRoute(Name = "service")] string Service,
        [FromQuery(Name = "state")] string? State,
        [FromQuery(Name = "code")] string? Code,
        [FromQuery(Name = "error")] string? Error);

    private sealed record Services(
        OAuthServices OAuth, AreaDbContext Db, ITokenProtector Protector, TimeProvider Clock, IOptions<AuthOptions> Options);
}
