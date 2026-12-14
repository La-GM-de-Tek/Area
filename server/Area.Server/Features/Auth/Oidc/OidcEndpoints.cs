using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.Text.RegularExpressions;

namespace Area.Server.Features.Auth.Oidc;

public static partial class OidcEndpoints
{
	public const string LoginFailedError = "login_failed";
	public const string AccessDeniedError = "access_denied";

	public sealed record OidcExchangeRequest(string? Code, string? CodeVerifier);

	public static RouteGroupBuilder MapOidc(this RouteGroupBuilder auth)
	{
		RouteGroupBuilder oidc = auth.MapGroup("/oidc").RequireRateLimiting(AuthRateLimiting.Policy);
		oidc.MapGet("/{provider}/start", Start).WithName("startOidcLogin");
		oidc.MapGet("/{provider}/callback", Callback).WithName("handleOidcCallback");
		oidc.MapPost("/exchange", Exchange).WithName("exchangeOidcCode");
		return auth;
	}

	[GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
	private static partial Regex CodeChallengePattern();

	[GeneratedRegex("^[A-Za-z0-9._~-]{43,128}$")]
	private static partial Regex CodeVerifierPattern();

	private static async Task<IResult> Start(
		[AsParameters] StartQuery query, [AsParameters] StartServices services, CancellationToken ct)
	{
		if (services.Providers.Find(query.Provider) is not OidcProviders.OidcProvider idp)
		{
			return UnknownProvider();
		}

		Dictionary<string, string[]> errors = ValidateStart(query, services.Options.Value);

		if (errors.Count > 0)
		{
			return Results.ValidationProblem(errors);
		}

		string state = SecretTokens.New();
		OidcLoginRequest request = NewLoginRequest(idp, query, state, services);
		services.Db.OidcLoginRequests.Add(request);
		await services.Db.SaveChangesAsync(ct);

		OpenIdConnectConfiguration metadata = await idp.Metadata.GetConfigurationAsync(ct);
		return Results.Redirect(
			AuthorizationUrl(metadata.AuthorizationEndpoint, idp, request, state, services.Options.Value));
	}

	private static Dictionary<string, string[]> ValidateStart(StartQuery query, AuthOptions options)
	{
		Dictionary<string, string[]> errors = [];

		if (query.RedirectUri is null ||
			!options.AllowedRedirectUris.Contains(query.RedirectUri, StringComparer.Ordinal))
		{
			errors["redirect_uri"] = ["Not in the server's allow list."];
		}

		if (query.CodeChallenge is null || !CodeChallengePattern().IsMatch(query.CodeChallenge))
		{
			errors["code_challenge"] = ["Base64url SHA-256 of the code verifier (43 characters)."];
		}

		return errors;
	}

	private static OidcLoginRequest NewLoginRequest(
		OidcProviders.OidcProvider idp, StartQuery query, string state, StartServices services)
	{
		return new OidcLoginRequest()
		{
			Id = Guid.CreateVersion7(),
			StateHash = SecretTokens.Hash(state),
			Provider = idp.Name,
			Nonce = SecretTokens.New(),
			CodeVerifier = SecretTokens.New(),
			RedirectUri = query.RedirectUri!,
			ClientCodeChallenge = query.CodeChallenge!,
			ExpiresAt = services.Clock.GetUtcNow() + services.Options.Value.OidcLoginLifetime,
		};
	}

	private static string AuthorizationUrl(
		string endpoint, OidcProviders.OidcProvider idp, OidcLoginRequest request, string state, AuthOptions options)
	{
		Dictionary<string, string?> parameters = new Dictionary<string, string?>()
		{
			["response_type"] = "code",
			["client_id"] = idp.ClientId,
			["redirect_uri"] = CallbackUrl(options, idp),
			["scope"] = idp.Scope,
			["state"] = state,
			["nonce"] = request.Nonce,
			["code_challenge"] = SecretTokens.S256(request.CodeVerifier),
			["code_challenge_method"] = "S256",
			["prompt"] = "select_account",
		};

		return QueryHelpers.AddQueryString(endpoint, parameters);
	}

	private static async Task<IResult> Callback(
		[AsParameters] CallbackQuery query, [AsParameters] CallbackServices services, CancellationToken ct)
	{
		if (services.Providers.Find(query.Provider) is not OidcProviders.OidcProvider idp)
		{
			return UnknownProvider();
		}

		OidcLoginRequest? request = await ConsumeStateAsync(services, idp, query.State, ct);

		if (request is null)
		{
			return RejectedState(services.Logger, services.Http);
		}

		if (query.Error is not null || string.IsNullOrEmpty(query.Code))
		{
			string error = query.Error == AccessDeniedError ? AccessDeniedError : LoginFailedError;
			return BackToClient(request.RedirectUri, "error", error);
		}

		OidcClient.ExternalIdentity? identity = await IdentifyAsync(services, idp, query.Code, request, ct);

		if (identity is null)
		{
			return BackToClient(request.RedirectUri, "error", LoginFailedError);
		}

		(Guid? userId, string? accountError) = await services.Accounts.ResolveAsync(identity, ct);

		if (userId is null)
		{
			return BackToClient(request.RedirectUri, "error", accountError ?? LoginFailedError);
		}

		string loginCode = await IssueLoginCodeAsync(services, userId.Value, request.ClientCodeChallenge, ct);
		return BackToClient(request.RedirectUri, "code", loginCode);
	}

	private static async Task<OidcLoginRequest?> ConsumeStateAsync(
		CallbackServices services, OidcProviders.OidcProvider idp, string? state, CancellationToken ct)
	{
		if (string.IsNullOrEmpty(state))
		{
			return null;
		}

		byte[] stateHash = SecretTokens.Hash(state);
		DateTimeOffset now = services.Clock.GetUtcNow();
		int consumed = await services.Db.OidcLoginRequests
			.Where(r => r.StateHash == stateHash && r.Provider == idp.Name && r.ConsumedAt == null && r.ExpiresAt > now)
			.ExecuteUpdateAsync(r => r.SetProperty(x => x.ConsumedAt, now), ct);

		if (consumed == 0)
		{
			return null;
		}

		return await services.Db.OidcLoginRequests.AsNoTracking().SingleAsync(r => r.StateHash == stateHash, ct);
	}

	private static async Task<OidcClient.ExternalIdentity?> IdentifyAsync(
		CallbackServices services,
		OidcProviders.OidcProvider idp,
		string code,
		OidcLoginRequest request,
		CancellationToken ct)
	{
		string callbackUrl = CallbackUrl(services.Options.Value, idp);
		string? idToken = await services.Client.ExchangeCodeAsync(idp, code, callbackUrl, request.CodeVerifier, ct);
		return idToken is null ? null : await services.Client.ValidateIdTokenAsync(idp, idToken, request.Nonce, ct);
	}

	private static async Task<string> IssueLoginCodeAsync(
		CallbackServices services, Guid userId, string codeChallenge, CancellationToken ct)
	{
		string loginCode = SecretTokens.New();

		services.Db.OidcLoginCodes.Add(new OidcLoginCode()
		{
			Id = Guid.CreateVersion7(),
			CodeHash = SecretTokens.Hash(loginCode),
			UserId = userId,
			CodeChallenge = codeChallenge,
			ExpiresAt = services.Clock.GetUtcNow() + services.Options.Value.LoginCodeLifetime,
		});

		await services.Db.SaveChangesAsync(ct);
		return loginCode;
	}

	private static async Task<IResult> Exchange(
		OidcExchangeRequest request, AreaDbContext db, Sessions sessions, TimeProvider clock, CancellationToken ct)
	{
		if (string.IsNullOrEmpty(request.Code) ||
			request.CodeVerifier is null ||
			!CodeVerifierPattern().IsMatch(request.CodeVerifier))
		{
			return Results.ValidationProblem(new Dictionary<string, string[]>()
			{
				["codeVerifier"] = ["A code and a code verifier of 43 to 128 characters are required."],
			});
		}

		byte[] codeHash = SecretTokens.Hash(request.Code);
		DateTimeOffset now = clock.GetUtcNow();
		int consumed = await db.OidcLoginCodes
			.Where(c => c.CodeHash == codeHash && c.ConsumedAt == null && c.ExpiresAt > now)
			.ExecuteUpdateAsync(c => c.SetProperty(x => x.ConsumedAt, now), ct);

		if (consumed == 0)
		{
			return InvalidCode();
		}

		OidcLoginCode loginCode = await db.OidcLoginCodes.AsNoTracking().SingleAsync(c => c.CodeHash == codeHash, ct);

		if (!SecretTokens.FixedTimeEquals(SecretTokens.S256(request.CodeVerifier), loginCode.CodeChallenge))
		{
			return InvalidCode();
		}

		return Results.Ok(await sessions.CreateAsync(loginCode.UserId, ct));
	}

	private static string CallbackUrl(AuthOptions options, OidcProviders.OidcProvider idp) =>
		$"{options.ServerPublicUrl.TrimEnd('/')}/auth/oidc/{idp.Name}/callback";

	private static IResult BackToClient(string redirectUri, string key, string value) =>
		Results.Redirect(QueryHelpers.AddQueryString(redirectUri, key, value));

	private static IResult RejectedState(ILogger logger, HttpContext http)
	{
		logger.LogWarning(
			"Rejected OpenID Connect callback with an unknown, expired or used state from {RemoteAddress}",
			AuthRateLimiting.ClientAddress(http));
		return Results.Problem(
			statusCode: StatusCodes.Status400BadRequest, title: "Unknown, expired or already used state.");
	}

	private static IResult InvalidCode() =>
		Results.Problem(
			statusCode: StatusCodes.Status400BadRequest,
			title: "Unknown, expired or already used code, or wrong code verifier.");

	private static IResult UnknownProvider() =>
		Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Unknown identity provider.");

	private sealed record StartQuery(
			[FromRoute(Name = "provider")] string Provider,
			[FromQuery(Name = "redirect_uri")] string? RedirectUri,
			[FromQuery(Name = "code_challenge")] string? CodeChallenge);

	private sealed record StartServices(
			OidcProviders Providers, AreaDbContext Db, TimeProvider Clock, IOptions<AuthOptions> Options);

	private sealed record CallbackQuery(
			[FromRoute(Name = "provider")] string Provider,
			[FromQuery(Name = "state")] string? State,
			[FromQuery(Name = "code")] string? Code,
			[FromQuery(Name = "error")] string? Error);

	private sealed record CallbackServices(
			OidcProviders Providers,
			OidcClient Client,
			ExternalAccounts Accounts,
			AreaDbContext Db,
			TimeProvider Clock,
			IOptions<AuthOptions> Options,
			HttpContext Http,
			ILogger<OidcLoginRequest> Logger);
}
