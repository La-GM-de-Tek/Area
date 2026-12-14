using Area.Core.Connectors;
using Area.Core.Templating;
using Area.Core.Workflows;

namespace Area.Core.Engine;

public sealed record NodeResult(string NodeId, bool Succeeded, IReadOnlyDictionary<string, string> Outputs, string? Error);

public sealed record RunResult(IReadOnlyList<NodeResult> Nodes)
{
    public bool Succeeded => Nodes.All(n => n.Succeeded);
}

public sealed class WorkflowEngine(ConnectorRegistry registry)
{
    private static readonly IReadOnlyDictionary<string, string> NoOutputs = new Dictionary<string, string>();

    public async Task<RunResult> RunAsync(
        Workflow workflow,
        IReadOnlyDictionary<string, string> triggerOutputs,
        Guid runId,
        CancellationToken ct)
    {
        var values = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            [Workflow.TriggerId] = triggerOutputs,
        };
        var results = new List<NodeResult> { new(Workflow.TriggerId, true, triggerOutputs, null) };

        if (!await RunChainAsync(workflow.Main, values, results, runId, ct) || workflow.Condition is null)
        {
            return new RunResult(results);
        }

        var matched = ConditionEvaluator.Evaluate(workflow.Condition, values);
        var outputs = new Dictionary<string, string> { ["result"] = matched ? "true" : "false" };
        results.Add(new NodeResult(Workflow.ConditionId, true, outputs, null));

        await RunChainAsync(matched ? workflow.Then : workflow.Else, values, results, runId, ct);
        return new RunResult(results);
    }

    private async Task<bool> RunChainAsync(
        IReadOnlyList<ReactionNode> chain,
        Dictionary<string, IReadOnlyDictionary<string, string>> values,
        List<NodeResult> results,
        Guid runId,
        CancellationToken ct)
    {
        foreach (var node in chain)
        {
            var result = await RunNodeAsync(node, values, runId, ct);
            results.Add(result);
            if (!result.Succeeded)
            {
                return false;
            }

            values[node.Id] = result.Outputs;
        }

        return true;
    }

    private async Task<NodeResult> RunNodeAsync(
        ReactionNode node,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> values,
        Guid runId,
        CancellationToken ct)
    {
        var reaction = registry.FindReaction(node.Type);
        if (reaction is null)
        {
            return new NodeResult(node.Id, false, NoOutputs, $"Unknown reaction '{node.Type}'.");
        }

        try
        {
            var context = new ReactionContext(Template.Render(node.Params, values), null, $"{runId}:{node.Id}");
            var output = await reaction.ExecuteAsync(context, ct);
            return new NodeResult(node.Id, true, output.Values, null);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return new NodeResult(node.Id, false, NoOutputs, ex.Message);
        }
    }
}
