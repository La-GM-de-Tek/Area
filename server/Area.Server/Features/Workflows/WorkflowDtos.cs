using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Area.Core.Workflows;
using Area.Server.Infra.Entities;

namespace Area.Server.Features.Workflows;

public sealed record WorkflowInput(
    string? Name,
    bool? Enabled,
    TriggerInput? Trigger,
    IReadOnlyList<NodeInput>? Main,
    ConditionInput? Condition,
    IReadOnlyList<NodeInput>? Then,
    IReadOnlyList<NodeInput>? Else)
{
    public Workflow ToWorkflow(Dictionary<string, string[]> errors) =>
        new(
            new TriggerNode(Trigger?.Type ?? string.Empty, ToParams("trigger", Trigger?.Params, errors)),
            ToNodes(Branches.Main, Main, errors),
            Condition is null ? null : new Condition(Condition.Left ?? string.Empty, Condition.Op ?? string.Empty, Condition.Right),
            ToNodes(Branches.Then, Then, errors),
            ToNodes(Branches.Else, Else, errors));

    private static List<ReactionNode> ToNodes(string branch, IReadOnlyList<NodeInput>? nodes, Dictionary<string, string[]> errors) =>
        [.. (nodes ?? []).Select((node, i) =>
            new ReactionNode(node.Id ?? string.Empty, node.Type ?? string.Empty, ToParams($"{branch}[{i}]", node.Params, errors)))];

    private static Dictionary<string, string> ToParams(string path, Dictionary<string, JsonElement>? values, Dictionary<string, string[]> errors)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in values ?? [])
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    result[name] = value.GetString()!;
                    break;
                case JsonValueKind.Number:
                    result[name] = value.GetRawText();
                    break;
                case JsonValueKind.True or JsonValueKind.False:
                    result[name] = value.GetBoolean().ToString(CultureInfo.InvariantCulture).ToLowerInvariant();
                    break;
                case JsonValueKind.Null:
                    break;
                default:
                    errors[$"{path}.params.{name}"] = ["Must be a string, a number or a boolean."];
                    break;
            }
        }

        return result;
    }
}

public sealed record TriggerInput(string? Type, Dictionary<string, JsonElement>? Params);

public sealed record NodeInput(string? Id, string? Type, Dictionary<string, JsonElement>? Params);

public sealed record ConditionInput(string? Left, string? Op, string? Right);

public sealed record EnabledInput(bool? Enabled);

public sealed record WorkflowDto(
    Guid Id,
    string Name,
    bool Enabled,
    TriggerDto Trigger,
    IReadOnlyList<NodeDto> Main,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ConditionDto? Condition,
    IReadOnlyList<NodeDto> Then,
    IReadOnlyList<NodeDto> Else)
{
    public static WorkflowDto From(WorkflowEntity entity)
    {
        var workflow = entity.ToWorkflow();
        return new(
            entity.Id,
            entity.Name,
            entity.Enabled,
            new TriggerDto(workflow.Trigger.Type, workflow.Trigger.Params),
            ToDtos(workflow.Main),
            workflow.Condition is { } c ? new ConditionDto(c.Left, c.Op, c.Right) : null,
            ToDtos(workflow.Then),
            ToDtos(workflow.Else));
    }

    private static List<NodeDto> ToDtos(IReadOnlyList<ReactionNode> nodes) =>
        [.. nodes.Select(n => new NodeDto(n.Id, n.Type, n.Params))];
}

public sealed record TriggerDto(string Type, IReadOnlyDictionary<string, string> Params);

public sealed record NodeDto(string Id, string Type, IReadOnlyDictionary<string, string> Params);

public sealed record ConditionDto(
    string Left,
    string Op,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Right);
