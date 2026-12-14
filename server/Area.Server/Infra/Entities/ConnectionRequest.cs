using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

/// <summary>
/// One attempt to connect a service, from <c>authorize</c> to <c>complete</c>.
/// The state and the one-time code are stored hashed; each is usable once.
/// </summary>
public sealed class ConnectionRequest
{
	public Guid Id { get; set; }
	public Guid UserId { get; set; }

	public required string Service { get; set; }

	public required byte[] StateHash { get; set; }
	public required string CodeVerifier { get; set; }
	public required string RedirectUri { get; set; }
	public DateTimeOffset ExpiresAt { get; set; }
	public DateTimeOffset? StateConsumedAt { get; set; }

	public byte[]? CodeHash { get; set; }

	/// <summary>Authorization code of the service, encrypted, kept until <c>complete</c> redeems it.</summary>
	public string? ServiceCode { get; set; }

	public DateTimeOffset? CodeExpiresAt { get; set; }
	public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class ConnectionRequestConfiguration : IEntityTypeConfiguration<ConnectionRequest>
{
	public void Configure(EntityTypeBuilder<ConnectionRequest> builder)
	{
		builder.Property(r => r.Service).HasMaxLength(32);
		builder.HasIndex(r => r.StateHash).IsUnique();
		builder.HasIndex(r => r.CodeHash).IsUnique();
		builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
	}
}
