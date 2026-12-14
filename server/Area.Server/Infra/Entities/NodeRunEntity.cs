using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

public sealed class NodeRunEntity
{
    public Guid Id { get; set; }

    public Guid RunId { get; set; }

    public int Position { get; set; }

    public required string NodeId { get; set; }

    public required string Status { get; set; }

    public Dictionary<string, string> Outputs { get; set; } = [];

    public string? Error { get; set; }
}

public sealed class NodeRunEntityConfiguration : IEntityTypeConfiguration<NodeRunEntity>
{
    public void Configure(EntityTypeBuilder<NodeRunEntity> builder)
    {
        builder.Property(n => n.NodeId).HasMaxLength(64);
        builder.Property(n => n.Status).HasMaxLength(20);
        builder.Property(n => n.Outputs).HasJsonConversion();
    }
}
