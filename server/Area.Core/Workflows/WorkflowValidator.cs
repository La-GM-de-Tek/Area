using System.Text.RegularExpressions;
using Area.Core.Connectors;
using Area.Core.Templating;

namespace Area.Core.Workflows;

public sealed partial class WorkflowValidator(ConnectorRegistry registry)
{
    public Dictionary<string, string[]> Validate(Workflow workflow)
    {
        var errors = new ValidationErrors();
        var scope = new Dictionary<string, IReadOnlyList<string>?>(StringComparer.Ordinal);

        CheckTrigger(workflow.Trigger, scope, errors);
        CheckNodeIds(workflow, errors);
        CheckChain(Branches.Main, workflow.Main, scope, errors);
        CheckCondition(workflow, scope, errors);
        CheckChain(Branches.Then, workflow.Then, new(scope, StringComparer.Ordinal), errors);
        CheckChain(Branches.Else, workflow.Else, new(scope, StringComparer.Ordinal), errors);

        if (workflow.Main.Count + workflow.Then.Count + workflow.Else.Count == 0)
        {
            errors.Add(Branches.Main, "A workflow needs at least one reaction.");
        }

        return errors.ToDictionary();
    }

    private void CheckTrigger(TriggerNode node, Dictionary<string, IReadOnlyList<string>?> scope, ValidationErrors errors)
    {
        var trigger = registry.FindTrigger(node.Type);
        if (trigger is null)
        {
            errors.Add("trigger.type", $"Unknown trigger '{node.Type}'.");
        }
        else
        {
            CheckParams("trigger", trigger.Params, node.Params, scope, errors);
        }

        scope[Workflow.TriggerId] = trigger?.Outputs;
    }

    private static void CheckNodeIds(Workflow workflow, ValidationErrors errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, node) in Nodes(workflow))
        {
            if (!NodeId().IsMatch(node.Id))
            {
                errors.Add($"{path}.id", "Use only letters, digits and underscores.");
            }
            else if (node.Id is Workflow.TriggerId or Workflow.ConditionId)
            {
                errors.Add($"{path}.id", $"'{node.Id}' is reserved.");
            }
            else if (!seen.Add(node.Id))
            {
                errors.Add($"{path}.id", $"'{node.Id}' is used twice.");
            }
        }
    }

    private void CheckChain(
        string branch,
        IReadOnlyList<ReactionNode> nodes,
        Dictionary<string, IReadOnlyList<string>?> scope,
        ValidationErrors errors)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var path = $"{branch}[{i}]";
            var reaction = registry.FindReaction(node.Type);
            if (reaction is null)
            {
                errors.Add($"{path}.type", $"Unknown reaction '{node.Type}'.");
            }
            else
            {
                CheckParams(path, reaction.Params, node.Params, scope, errors);
            }

            scope.TryAdd(node.Id, reaction?.Outputs);
        }
    }

    private static void CheckCondition(
        Workflow workflow,
        IReadOnlyDictionary<string, IReadOnlyList<string>?> scope,
        ValidationErrors errors)
    {
        if (workflow.Condition is not { } condition)
        {
            if (workflow.Then.Count + workflow.Else.Count > 0)
            {
                errors.Add("condition", "The then and else branches need a condition.");
            }

            return;
        }

        if (!ConditionOperators.All.Contains(condition.Op))
        {
            errors.Add("condition.op", $"Unknown operator '{condition.Op}'. Use one of: {string.Join(", ", ConditionOperators.All)}.");
        }

        if (string.IsNullOrWhiteSpace(condition.Left))
        {
            errors.Add("condition.left", "Required.");
        }

        if (condition.Op != ConditionOperators.Exists && condition.Right is null)
        {
            errors.Add("condition.right", "Required.");
        }

        CheckReferences("condition.left", condition.Left, scope, errors);
        CheckReferences("condition.right", condition.Right ?? string.Empty, scope, errors);
    }

    private static void CheckParams(
        string path,
        ParamSchema schema,
        IReadOnlyDictionary<string, string> values,
        IReadOnlyDictionary<string, IReadOnlyList<string>?> scope,
        ValidationErrors errors)
    {
        foreach (var field in schema.Fields)
        {
            if (field.Required && (!values.TryGetValue(field.Name, out var value) || string.IsNullOrWhiteSpace(value)))
            {
                errors.Add($"{path}.params.{field.Name}", "Required.");
            }
        }

        foreach (var (name, value) in values)
        {
            var key = $"{path}.params.{name}";
            var field = schema.Fields.FirstOrDefault(f => f.Name == name);
            if (field is null)
            {
                errors.Add(key, "Unknown parameter.");
                continue;
            }

            if (!CheckReferences(key, value, scope, errors) && value.Length > 0 && !ParamTypes.Accepts(field.Type, value))
            {
                errors.Add(key, $"'{value}' is not a valid {field.Type}.");
            }
        }
    }

    private static bool CheckReferences(
        string key,
        string text,
        IReadOnlyDictionary<string, IReadOnlyList<string>?> scope,
        ValidationErrors errors)
    {
        var references = Template.References(text);
        foreach (var reference in references)
        {
            if (reference is not { NodeId: { } node, Key: { } output })
            {
                errors.Add(key, $"'{reference.Text}' is not a reference. Write {{{{ node.key }}}}.");
            }
            else if (!scope.TryGetValue(node, out var outputs))
            {
                errors.Add(key, $"'{node}' is not an earlier node.");
            }
            else if (outputs is not null && !outputs.Contains(output))
            {
                errors.Add(key, $"'{node}' has no output '{output}'.");
            }
        }

        return references.Count > 0;
    }

    private static IEnumerable<(string Path, ReactionNode Node)> Nodes(Workflow workflow) => workflow.Main.Select((n, i) => ($"{Branches.Main}[{i}]", n)).Concat(workflow.Then.Select((n, i) => ($"{Branches.Then}[{i}]", n))).Concat(workflow.Else.Select((n, i) => ($"{Branches.Else}[{i}]", n)));

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex NodeId();

    private sealed class ValidationErrors
    {
        private readonly Dictionary<string, List<string>> _byKey = new(StringComparer.Ordinal);

        public void Add(string key, string message)
        {
            if (!_byKey.TryGetValue(key, out var messages))
            {
                _byKey[key] = messages = [];
            }

            messages.Add(message);
        }

        public Dictionary<string, string[]> ToDictionary() => _byKey.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);
    }
}
