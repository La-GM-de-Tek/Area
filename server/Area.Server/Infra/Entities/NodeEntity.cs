using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

public sealed class NodeEntity
{
    public Guid Id { get; set; }

    public Guid WorkflowId { get; set; }

    public required string NodeId { get; set; }

    public required string Branch { get; set; }

    public int Position { get; set; }

    public required string Type { get; set; }

    public Dictionary<string, string> Params { get; set; } = [];
}

public sealed class NodeEntityConfiguration : IEntityTypeConfiguration<NodeEntity>
{
    public void Configure(EntityTypeBuilder<NodeEntity> builder)
    {
        builder.Property(n => n.NodeId).HasMaxLength(64);
        builder.Property(n => n.Branch).HasMaxLength(10);
        builder.Property(n => n.Type).HasMaxLength(100);
        builder.Property(n => n.Params).HasJsonConversion();
        builder.HasIndex(n => new { n.WorkflowId, n.NodeId }).IsUnique();
    }
}
