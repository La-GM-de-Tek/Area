namespace Area.Server.Infra.Entities;

public sealed class Session
{
	public Guid Id { get; set; }

	public Guid UserId { get; set; }

	public User User { get; set; } = null!;

	public required byte[] TokenHash { get; set; }

	public DateTimeOffset CreatedAt { get; set; }

	public DateTimeOffset ExpiresAt { get; set; }
}
