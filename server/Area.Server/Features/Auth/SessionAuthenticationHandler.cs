using Area.Server.Infra;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace Area.Server.Features.Auth;

public sealed class SessionAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
	public const string SchemeName = "Session";

	private const string BearerPrefix = "Bearer ";

	private readonly AreaDbContext _db;
	private readonly TimeProvider _clock;

	public SessionAuthenticationHandler(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory logger,
		UrlEncoder encoder,
		AreaDbContext db,
		TimeProvider clock)
	: base(options, logger, encoder)
	{
		_db = db;
		_clock = clock;
	}

	protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		string? header = Request.Headers.Authorization;

		if (header is null || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
		{
			return AuthenticateResult.NoResult();
		}

		string token = header[BearerPrefix.Length..].Trim();

		if (token.Length == 0)
		{
			return AuthenticateResult.Fail("Empty bearer token.");
		}

		SessionOwner? session = await FindSessionAsync(SecretTokens.Hash(token));

		if (session is null)
		{
			return AuthenticateResult.Fail("Unknown or expired session.");
		}

		return AuthenticateResult.Success(Ticket(session));
	}

	protected override Task HandleChallengeAsync(AuthenticationProperties properties)
	{
		Response.Headers.WWWAuthenticate = "Bearer";
		return Results.Problem(
			statusCode: StatusCodes.Status401Unauthorized, title: "Missing, invalid or expired token.")
			.ExecuteAsync(Context);
	}

	private Task<SessionOwner?> FindSessionAsync(byte[] hash)
	{
		DateTimeOffset now = _clock.GetUtcNow();
		return _db.Sessions
			.AsNoTracking()
			.Where(s => s.TokenHash == hash && s.ExpiresAt > now)
			.Select(s => new SessionOwner(s.Id, s.UserId))
			.FirstOrDefaultAsync(Context.RequestAborted);
	}

	private static AuthenticationTicket Ticket(SessionOwner session)
	{
		Claim[] claims =
		[
			new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()),
			new Claim(ClaimsPrincipalExtensions.SessionIdClaim, session.Id.ToString()),
		];
		ClaimsPrincipal principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
		return new AuthenticationTicket(principal, SchemeName);
	}

	private sealed record SessionOwner(Guid Id, Guid UserId);
}
