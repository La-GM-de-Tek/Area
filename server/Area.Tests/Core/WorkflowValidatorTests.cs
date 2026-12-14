using Area.Core.Workflows;
using static Area.Tests.Core.Fakes;

namespace Area.Tests.Core;

public class WorkflowValidatorTests
{
    private static readonly WorkflowValidator Validator = new(Registry());

    private static readonly TriggerNode Tick = new("test.tick", Params(("at", "09:00")));

    [Fact]
    public void Accepts_a_valid_workflow()
    {
        var workflow = new Workflow(
            Tick,
            [Echo("n1", "Day {{ trigger.date }}")],
            new Condition("{{ n1.text }}", "contains", "{{ trigger.time }}"),
            [Echo("n2", "{{ n1.text }}")],
            [Echo("n3", "{{ trigger.time }}")]);

        Assert.Empty(Validator.Validate(workflow));
    }

    [Fact]
    public void Rejects_unknown_trigger_and_reaction_types()
    {
        var errors = Validator.Validate(Chain(new TriggerNode("test.nope", Params()), new ReactionNode("n1", "nope.echo", Params())));

        Assert.Contains("Unknown trigger 'test.nope'.", errors["trigger.type"]);
        Assert.Contains("Unknown reaction 'nope.echo'.", errors["main[0].type"]);
    }

    [Fact]
    public void Requires_at_least_one_reaction()
    {
        var errors = Validator.Validate(new Workflow(Tick, [], null, [], []));

        Assert.Contains("main", errors.Keys);
    }

    [Fact]
    public void Checks_parameters_against_the_schema()
    {
        var node = new ReactionNode("n1", "test.echo", Params(("count", "many"), ("extra", "1")));

        var errors = Validator.Validate(Chain(new TriggerNode("test.tick", Params(("at", "9h"))), node));

        Assert.Equal(["'9h' is not a valid time."], errors["trigger.params.at"]);
        Assert.Equal(["Required."], errors["main[0].params.text"]);
        Assert.Equal(["'many' is not a valid number."], errors["main[0].params.count"]);
        Assert.Equal(["Unknown parameter."], errors["main[0].params.extra"]);
    }

    [Fact]
    public void Rejects_references_to_later_nodes_unknown_outputs_and_bad_syntax()
    {
        var workflow = new Workflow(
            Tick,
            [Echo("n1", "{{ n2.text }} {{ trigger.nope }} {{ oops }}"), Echo("n2", "ok")],
            null,
            [],
            []);

        var errors = Validator.Validate(workflow)["main[0].params.text"];

        Assert.Contains("'n2' is not an earlier node.", errors);
        Assert.Contains("'trigger' has no output 'nope'.", errors);
        Assert.Contains("'{{ oops }}' is not a reference. Write {{ node.key }}.", errors);
    }

    [Fact]
    public void A_branch_cannot_reference_the_other_branch()
    {
        var workflow = new Workflow(
            Tick,
            [],
            new Condition("{{ trigger.time }}", "exists", null),
            [Echo("n1", "{{ n2.text }}")],
            [Echo("n2", "ok")]);

        Assert.Contains("'n2' is not an earlier node.", Validator.Validate(workflow)["then[0].params.text"]);
    }

    [Fact]
    public void Rejects_duplicate_and_reserved_node_ids()
    {
        var workflow = new Workflow(Tick, [Echo("n1", "a"), Echo("n1", "b"), Echo("trigger", "c"), Echo("n-4", "d")], null, [], []);

        var errors = Validator.Validate(workflow);

        Assert.Equal(["'n1' is used twice."], errors["main[1].id"]);
        Assert.Equal(["'trigger' is reserved."], errors["main[2].id"]);
        Assert.Equal(["Use only letters, digits and underscores."], errors["main[3].id"]);
    }

    [Fact]
    public void Branches_need_a_condition_and_conditions_need_a_known_operator()
    {
        var withoutCondition = Validator.Validate(new Workflow(Tick, [], null, [Echo("n1", "a")], []));
        var badCondition = Validator.Validate(new Workflow(Tick, [Echo("n1", "a")], new Condition("{{ n1.text }}", "like", null), [], []));

        Assert.Contains("condition", withoutCondition.Keys);
        Assert.Contains("condition.op", badCondition.Keys);
        Assert.Contains("condition.right", badCondition.Keys);
    }

    private static Workflow Chain(TriggerNode trigger, ReactionNode node) => new(trigger, [node], null, [], []);

    private static ReactionNode Echo(string id, string text) => new(id, "test.echo", Params(("text", text)));
}
