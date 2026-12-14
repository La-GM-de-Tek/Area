namespace Area.Server.Infra.Entities;

public sealed class OidcLoginCode
{
	public Guid Id { get; set; }

	public required byte[] CodeHash { get; set; }

	public Guid UserId { get; set; }

	public User User { get; set; } = null!;

	public required string CodeChallenge { get; set; }

	public DateTimeOffset ExpiresAt { get; set; }

	public DateTimeOffset? ConsumedAt { get; set; }
}
