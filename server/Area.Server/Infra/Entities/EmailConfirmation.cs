namespace Area.Server.Infra.Entities;

public sealed class EmailConfirmation
{
	public Guid Id { get; set; }

	public Guid UserId { get; set; }

	public User User { get; set; } = null!;

	public required byte[] TokenHash { get; set; }

	public DateTimeOffset ExpiresAt { get; set; }

	public DateTimeOffset? ConsumedAt { get; set; }
}
