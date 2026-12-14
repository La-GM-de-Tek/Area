using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;

namespace Area.Server.Infra;

public sealed class AreaDbContext(DbContextOptions<AreaDbContext> options) : DbContext(options)
{
    public DbSet<WorkflowEntity> Workflows => Set<WorkflowEntity>();
    public DbSet<NodeEntity> Nodes => Set<NodeEntity>();
    public DbSet<TriggerEventEntity> TriggerEvents => Set<TriggerEventEntity>();
    public DbSet<RunEntity> Runs => Set<RunEntity>();
    public DbSet<NodeRunEntity> NodeRuns => Set<NodeRunEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseSnakeCaseNamingConvention();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AreaDbContext).Assembly);
}
