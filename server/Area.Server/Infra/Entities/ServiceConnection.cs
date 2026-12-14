using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

/// <summary>
/// A service (Gmail, GitHub...) a user connected with OAuth2. Tokens are encrypted with <c>ITokenProtector</c>.
/// </summary>
public sealed class ServiceConnection
{
	public Guid Id { get; set; }
	public Guid UserId { get; set; }

	public required string Service { get; set; }

	public required string AccessToken { get; set; }
	public string? RefreshToken { get; set; }
	public DateTimeOffset? AccessTokenExpiresAt { get; set; }

	public required string Scopes { get; set; }

	public DateTimeOffset ConnectedAt { get; set; }
	public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ServiceConnectionConfiguration : IEntityTypeConfiguration<ServiceConnection>
{
	public void Configure(EntityTypeBuilder<ServiceConnection> builder)
	{
		builder.Property(c => c.Service).HasMaxLength(32);
		builder.Property(c => c.Scopes).HasMaxLength(1024);
		builder.HasIndex(c => new
		{
			c.UserId,
			c.Service
		}).IsUnique();
		builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
	}
}
