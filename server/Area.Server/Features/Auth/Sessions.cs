using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Area.Server.Features.Auth;

public sealed class Sessions
{
	public sealed record SessionResponse(string Token, DateTimeOffset ExpiresAt);

	private readonly AreaDbContext _db;
	private readonly TimeProvider _clock;
	private readonly IOptions<AuthOptions> _options;

	public Sessions(AreaDbContext db, TimeProvider clock, IOptions<AuthOptions> options)
	{
		_db = db;
		_clock = clock;
		_options = options;
	}

	public async Task<SessionResponse> CreateAsync(Guid userId, CancellationToken ct)
	{
		DateTimeOffset now = _clock.GetUtcNow();
		string token = SecretTokens.New();

		Session session = new Session()
		{
			Id = Guid.CreateVersion7(),
			UserId = userId,
			TokenHash = SecretTokens.Hash(token),
			CreatedAt = now,
			ExpiresAt = now + _options.Value.SessionLifetime,
		};

		await _db.Sessions.Where(s => s.UserId == userId && s.ExpiresAt <= now).ExecuteDeleteAsync(ct);
		_db.Sessions.Add(session);
		await _db.SaveChangesAsync(ct);
		return new SessionResponse(token, session.ExpiresAt);
	}
}
