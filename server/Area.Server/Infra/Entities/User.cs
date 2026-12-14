namespace Area.Server.Infra.Entities;

public sealed class User
{
	public Guid Id { get; set; }

	public required string Username { get; set; }

	public required string NormalizedUsername { get; set; }

	public required string Email { get; set; }

	public required string NormalizedEmail { get; set; }

	public string? PasswordHash { get; set; }

	public DateTimeOffset? EmailConfirmedAt { get; set; }

	public DateTimeOffset CreatedAt { get; set; }

	public List<UserIdentity> Identities { get; } = [];
}
