using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

public sealed class RunEntity
{
    public Guid Id { get; set; }

    public Guid WorkflowId { get; set; }

    public Guid TriggerEventId { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public List<NodeRunEntity> Nodes { get; set; } = [];
}

public sealed class RunEntityConfiguration : IEntityTypeConfiguration<RunEntity>
{
    public void Configure(EntityTypeBuilder<RunEntity> builder)
    {
        builder.Property(r => r.Status).HasMaxLength(20);
        builder.HasIndex(r => new { r.Status, r.CreatedAt });
        builder.HasIndex(r => r.WorkflowId);
        builder.HasOne<WorkflowEntity>().WithMany().HasForeignKey(r => r.WorkflowId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TriggerEventEntity>().WithMany().HasForeignKey(r => r.TriggerEventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Nodes).WithOne().HasForeignKey(n => n.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}
