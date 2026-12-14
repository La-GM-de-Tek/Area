using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;

namespace Area.Server.Features.Auth.Oidc;

public sealed class ExternalAccounts
{
	public const string AccountExistsError = "account_exists";
	public const string MissingEmailError = "email_required";

	private readonly AreaDbContext _db;
	private readonly TimeProvider _clock;
	private readonly ILogger<ExternalAccounts> _logger;

	public ExternalAccounts(AreaDbContext db, TimeProvider clock, ILogger<ExternalAccounts> logger)
	{
		_db = db;
		_clock = clock;
		_logger = logger;
	}

	public async Task<(Guid? UserId, string? Error)> ResolveAsync(
		OidcClient.ExternalIdentity identity, CancellationToken ct)
	{
		for (int attempt = 0; ; attempt++)
		{
			try
			{
				return await ResolveOnceAsync(identity, ct);
			}
			catch (DbUpdateException e) when (e.IsUniqueViolation() && attempt == 0)
			{
				_db.ChangeTracker.Clear();
			}
		}
	}

	private async Task<(Guid? UserId, string? Error)> ResolveOnceAsync(
		OidcClient.ExternalIdentity identity, CancellationToken ct)
	{
		DateTimeOffset now = _clock.GetUtcNow();
		UserIdentity? linked = await _db.UserIdentities
			.FirstOrDefaultAsync(i => i.Provider == identity.Provider && i.Subject == identity.Subject, ct);

		if (linked is not null)
		{
			linked.LastLoginAt = now;
			linked.Email = identity.Email;
			await _db.SaveChangesAsync(ct);
			return (linked.UserId, null);
		}

		if (string.IsNullOrEmpty(identity.Email) || !Accounts.IsValidEmail(identity.Email))
		{
			return (null, MissingEmailError);
		}

		string normalizedEmail = Accounts.Normalize(identity.Email);
		User? existing = await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
		return existing is null
			? await CreateAsync(identity, identity.Email, now, ct)
			: await LinkAsync(existing, identity, now, ct);
	}

	private async Task<(Guid? UserId, string? Error)> LinkAsync(
		User existing, OidcClient.ExternalIdentity identity, DateTimeOffset now, CancellationToken ct)
	{
		if (!identity.EmailVerified)
		{
			_logger.LogWarning(
				"Refused to link a {Provider} identity to user {UserId}: email not verified",
				identity.Provider,
				existing.Id);
			return (null, AccountExistsError);
		}

		if (existing.EmailConfirmedAt is null)
		{
			existing.PasswordHash = null;
			existing.EmailConfirmedAt = now;
		}

		_db.UserIdentities.Add(NewIdentity(identity, existing.Id, now));
		await _db.SaveChangesAsync(ct);
		_logger.LogInformation(
			"Linked a {Provider} identity to existing user {UserId}", identity.Provider, existing.Id);
		return (existing.Id, null);
	}

	private async Task<(Guid? UserId, string? Error)> CreateAsync(
		OidcClient.ExternalIdentity identity, string email, DateTimeOffset now, CancellationToken ct)
	{
		string username = await Accounts.FreeUsernameFromEmailAsync(_db.Users, email, ct);

		User user = new User()
		{
			Id = Guid.CreateVersion7(),
			Username = username,
			NormalizedUsername = username,
			Email = email,
			NormalizedEmail = Accounts.Normalize(email),
			EmailConfirmedAt = identity.EmailVerified ? now : null,
			CreatedAt = now,
		};

		user.Identities.Add(NewIdentity(identity, user.Id, now));
		_db.Users.Add(user);
		await _db.SaveChangesAsync(ct);
		_logger.LogInformation("Created user {UserId} from a {Provider} identity", user.Id, identity.Provider);
		return (user.Id, null);
	}

	private static UserIdentity NewIdentity(OidcClient.ExternalIdentity identity, Guid userId, DateTimeOffset now)
	{
		return new UserIdentity()
		{
			Id = Guid.CreateVersion7(),
			UserId = userId,
			Provider = identity.Provider,
			Subject = identity.Subject,
			Email = identity.Email,
			CreatedAt = now,
			LastLoginAt = now,
		};
	}
}
