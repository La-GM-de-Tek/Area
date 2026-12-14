namespace Area.Server.Infra.Entities;

public sealed class UserIdentity
{
	public Guid Id { get; set; }

	public Guid UserId { get; set; }

	public User User { get; set; } = null!;

	public required string Provider { get; set; }

	public required string Subject { get; set; }

	public string? Email { get; set; }

	public DateTimeOffset CreatedAt { get; set; }

	public DateTimeOffset LastLoginAt { get; set; }
}
