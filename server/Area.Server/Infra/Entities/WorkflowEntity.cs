using Area.Core.Workflows;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Area.Server.Infra.Entities;

public sealed class WorkflowEntity
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public bool Enabled { get; set; }

    public required string TriggerType { get; set; }

    public Dictionary<string, string> TriggerParams { get; set; } = [];

    public string? TriggerCursor { get; set; }

    public int TriggerRevision { get; set; }

    public string? ConditionLeft { get; set; }

    public string? ConditionOp { get; set; }

    public string? ConditionRight { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<NodeEntity> Nodes { get; set; } = [];

    public Workflow ToWorkflow() =>
        new(
            new TriggerNode(TriggerType, TriggerParams),
            Branch(Branches.Main),
            ConditionOp is null ? null : new Condition(ConditionLeft ?? string.Empty, ConditionOp, ConditionRight),
            Branch(Branches.Then),
            Branch(Branches.Else));

    public void Define(Workflow workflow)
    {
        var triggerParams = new Dictionary<string, string>(workflow.Trigger.Params, StringComparer.Ordinal);
        if (TriggerType != workflow.Trigger.Type || !SameParams(TriggerParams, triggerParams))
        {
            TriggerType = workflow.Trigger.Type;
            TriggerParams = triggerParams;
            TriggerCursor = null;
            TriggerRevision++;
        }

        ConditionLeft = workflow.Condition?.Left;
        ConditionOp = workflow.Condition?.Op;
        ConditionRight = workflow.Condition?.Right;

        Nodes.Clear();
        Nodes.AddRange(ToEntities(Branches.Main, workflow.Main));
        Nodes.AddRange(ToEntities(Branches.Then, workflow.Then));
        Nodes.AddRange(ToEntities(Branches.Else, workflow.Else));
    }

    private List<ReactionNode> Branch(string branch) =>
        [.. Nodes.Where(n => n.Branch == branch).OrderBy(n => n.Position).Select(n => new ReactionNode(n.NodeId, n.Type, n.Params))];

    private IEnumerable<NodeEntity> ToEntities(string branch, IReadOnlyList<ReactionNode> nodes) =>
        nodes.Select((node, position) => new NodeEntity
        {
            WorkflowId = Id,
            NodeId = node.Id,
            Branch = branch,
            Position = position,
            Type = node.Type,
            Params = new Dictionary<string, string>(node.Params, StringComparer.Ordinal),
        });

    private static bool SameParams(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var value) && value == p.Value);
}

public sealed class WorkflowEntityConfiguration : IEntityTypeConfiguration<WorkflowEntity>
{
    public void Configure(EntityTypeBuilder<WorkflowEntity> builder)
    {
        builder.Property(w => w.Name).HasMaxLength(100);
        builder.Property(w => w.TriggerType).HasMaxLength(100);
        builder.Property(w => w.TriggerParams).HasJsonConversion();
        builder.Property(w => w.ConditionOp).HasMaxLength(20);
        builder.HasIndex(w => w.Enabled);
        builder.HasMany(w => w.Nodes).WithOne().HasForeignKey(n => n.WorkflowId).OnDelete(DeleteBehavior.Cascade);
    }
}
