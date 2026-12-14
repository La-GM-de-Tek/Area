using Area.Core.Connectors;
using Area.Core.Engine;
using Area.Core.Workflows;
using static Area.Tests.Core.Fakes;

namespace Area.Tests.Core;

public class WorkflowEngineTests
{
    private static readonly Guid RunId = Guid.Parse("01938a2e-0000-7000-8000-000000000001");

    private static readonly TriggerNode Tick = new("test.tick", Params(("at", "09:00")));

    private static readonly Dictionary<string, string> TriggerOutputs = new() { ["date"] = "2026-12-13", ["time"] = "09:00" };

    [Fact]
    public async Task Runs_the_main_chain_and_passes_outputs_from_node_to_node()
    {
        var echo = NewEcho();
        var workflow = new Workflow(Tick, [Node("n1", "Day {{ trigger.date }}"), Node("n2", "{{ n1.text }}!")], null, [], []);

        var result = await new WorkflowEngine(Registry(echo)).RunAsync(workflow, TriggerOutputs, RunId, default);

        Assert.True(result.Succeeded);
        Assert.Equal(["trigger", "n1", "n2"], result.Nodes.Select(n => n.NodeId));
        Assert.Equal("Day 2026-12-13!", echo.Calls[1].Params["text"]);
        Assert.Equal($"{RunId}:n2", echo.Calls[1].IdempotencyKey);
    }

    [Theory]
    [InlineData("09:00", "yes", "true")]
    [InlineData("10:00", "no", "false")]
    public async Task Follows_the_branch_chosen_by_the_condition(string right, string expected, string result)
    {
        var echo = NewEcho();
        var workflow = new Workflow(
            Tick,
            [],
            new Condition("{{ trigger.time }}", "equals", right),
            [Node("yes", "then")],
            [Node("no", "else")]);

        var run = await new WorkflowEngine(Registry(echo)).RunAsync(workflow, TriggerOutputs, RunId, default);

        Assert.Equal(["trigger", "condition", expected], run.Nodes.Select(n => n.NodeId));
        Assert.Equal(result, run.Nodes[1].Outputs["result"]);
        Assert.Single(echo.Calls);
    }

    [Fact]
    public async Task Stops_at_the_first_failing_node()
    {
        var echo = NewEcho();
        var fail = new RecordingReaction("fail", ParamSchema.Empty, [], _ => throw new InvalidOperationException("API down"));
        var workflow = new Workflow(
            Tick,
            [new ReactionNode("n1", "test.fail", Params()), Node("n2", "never")],
            null,
            [],
            []);

        var result = await new WorkflowEngine(Registry(echo, fail)).RunAsync(workflow, TriggerOutputs, RunId, default);

        Assert.False(result.Succeeded);
        Assert.Equal("API down", result.Nodes[^1].Error);
        Assert.Empty(echo.Calls);
    }

    [Fact]
    public async Task Fails_a_node_whose_reaction_no_longer_exists()
    {
        var workflow = new Workflow(Tick, [new ReactionNode("n1", "gone.away", Params())], null, [], []);

        var result = await new WorkflowEngine(Registry()).RunAsync(workflow, TriggerOutputs, RunId, default);

        Assert.Equal("Unknown reaction 'gone.away'.", result.Nodes[^1].Error);
    }

    [Fact]
    public async Task Gives_the_owner_access_token_to_the_reactions_of_OAuth2_services_only()
    {
        var echo = NewEcho();
        var mail = NewEcho();
        var registry = new ConnectorRegistry([
            new FakeConnector("test", [], [echo]),
            new FakeConnector("mail", [], [mail], AuthKind.OAuth2),
        ]);
        var workflow = new Workflow(
            Tick,
            [Node("n1", "plain"), new ReactionNode("n2", "mail.echo", Params(("text", "{{ n1.text }}")))],
            null,
            [],
            []);

        var result = await new WorkflowEngine(registry).RunAsync(workflow, TriggerOutputs, RunId, new Tokens("mail-token"), default);

        Assert.True(result.Succeeded);
        Assert.Null(Assert.Single(echo.Calls).AccessToken);
        Assert.Equal("mail-token", Assert.Single(mail.Calls).AccessToken);
    }

    [Fact]
    public async Task Fails_the_node_of_a_service_the_owner_has_not_connected()
    {
        var mail = NewEcho();
        var registry = new ConnectorRegistry([new FakeConnector("mail", [], [mail], AuthKind.OAuth2)]);
        var workflow = new Workflow(Tick, [new ReactionNode("n1", "mail.echo", Params(("text", "hi")))], null, [], []);

        var result = await new WorkflowEngine(registry).RunAsync(workflow, TriggerOutputs, RunId, default);

        Assert.False(result.Succeeded);
        Assert.Contains("'mail' service is not connected", result.Nodes[^1].Error);
        Assert.Empty(mail.Calls);
    }

    private sealed class Tokens(string token) : IAccessTokenSource
    {
        public Task<string> GetAsync(string connectorId, CancellationToken ct) => Task.FromResult(token);
    }

    private static RecordingReaction NewEcho() =>
        new("echo", Fakes.Echo.Params, ["text"], p => new Dictionary<string, string> { ["text"] = p["text"] });

    private static ReactionNode Node(string id, string text) => new(id, "test.echo", Params(("text", text)));
}
