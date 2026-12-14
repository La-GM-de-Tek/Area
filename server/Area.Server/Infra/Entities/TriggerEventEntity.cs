using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

public sealed class TriggerEventEntity
{
    public Guid Id { get; set; }

    public Guid WorkflowId { get; set; }

    public required string ExternalId { get; set; }

    public Dictionary<string, string> Outputs { get; set; } = [];

    public DateTimeOffset ReceivedAt { get; set; }
}

public sealed class TriggerEventEntityConfiguration : IEntityTypeConfiguration<TriggerEventEntity>
{
    public void Configure(EntityTypeBuilder<TriggerEventEntity> builder)
    {
        builder.Property(e => e.Outputs).HasJsonConversion();
        builder.HasIndex(e => new { e.WorkflowId, e.ExternalId }).IsUnique();
        builder.HasOne<WorkflowEntity>().WithMany().HasForeignKey(e => e.WorkflowId).OnDelete(DeleteBehavior.Cascade);
    }
}
