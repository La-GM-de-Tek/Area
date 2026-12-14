using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra;

public sealed class AreaDbContext : DbContext
{
	public DbSet<User> Users => Set<User>();
	public DbSet<UserIdentity> UserIdentities => Set<UserIdentity>();
	public DbSet<Session> Sessions => Set<Session>();
	public DbSet<EmailConfirmation> EmailConfirmations => Set<EmailConfirmation>();
	public DbSet<OidcLoginRequest> OidcLoginRequests => Set<OidcLoginRequest>();
	public DbSet<OidcLoginCode> OidcLoginCodes => Set<OidcLoginCode>();
	public DbSet<WorkflowEntity> Workflows => Set<WorkflowEntity>();
	public DbSet<NodeEntity> Nodes => Set<NodeEntity>();
	public DbSet<TriggerEventEntity> TriggerEvents => Set<TriggerEventEntity>();
	public DbSet<RunEntity> Runs => Set<RunEntity>();
	public DbSet<NodeRunEntity> NodeRuns => Set<NodeRunEntity>();
	public DbSet<ServiceConnection> ServiceConnections => Set<ServiceConnection>();
	public DbSet<ConnectionRequest> ConnectionRequests => Set<ConnectionRequest>();

	public AreaDbContext(DbContextOptions<AreaDbContext> options)
	: base(options)
	{
	}

	protected override void OnModelCreating(ModelBuilder model)
	{
		model.Entity<User>(ConfigureUser);
		model.Entity<UserIdentity>(ConfigureIdentity);
		model.Entity<Session>(ConfigureSession);
		model.Entity<EmailConfirmation>(ConfigureEmailConfirmation);
		model.Entity<OidcLoginRequest>(ConfigureLoginRequest);
		model.Entity<OidcLoginCode>(ConfigureLoginCode);
		model.ApplyConfigurationsFromAssembly(typeof(AreaDbContext).Assembly);
	}

	private static void ConfigureUser(EntityTypeBuilder<User> user)
	{
		user.Property(u => u.Username).HasMaxLength(32);
		user.Property(u => u.NormalizedUsername).HasMaxLength(32);
		user.Property(u => u.Email).HasMaxLength(254);
		user.Property(u => u.NormalizedEmail).HasMaxLength(254);
		user.HasIndex(u => u.NormalizedUsername).IsUnique();
		user.HasIndex(u => u.NormalizedEmail).IsUnique();
	}

	private static void ConfigureIdentity(EntityTypeBuilder<UserIdentity> identity)
	{
		identity.Property(i => i.Provider).HasMaxLength(32);
		identity.Property(i => i.Subject).HasMaxLength(255);
		identity.Property(i => i.Email).HasMaxLength(254);

		identity.HasIndex(i => new
		{
			i.Provider,
			i.Subject
		}).IsUnique();

		identity.HasOne(i => i.User).WithMany(u => u.Identities).OnDelete(DeleteBehavior.Cascade);
	}

	private static void ConfigureSession(EntityTypeBuilder<Session> session)
	{
		session.HasIndex(s => s.TokenHash).IsUnique();
		session.HasOne(s => s.User).WithMany().OnDelete(DeleteBehavior.Cascade);
	}

	private static void ConfigureEmailConfirmation(EntityTypeBuilder<EmailConfirmation> confirmation)
	{
		confirmation.HasIndex(c => c.TokenHash).IsUnique();
		confirmation.HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);
	}

	private static void ConfigureLoginRequest(EntityTypeBuilder<OidcLoginRequest> request)
	{
		request.Property(r => r.Provider).HasMaxLength(32);
		request.HasIndex(r => r.StateHash).IsUnique();
	}

	private static void ConfigureLoginCode(EntityTypeBuilder<OidcLoginCode> code)
	{
		code.HasIndex(c => c.CodeHash).IsUnique();
		code.HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);
	}
}
