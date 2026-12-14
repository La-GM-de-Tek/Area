using Area.Core.Connectors;

namespace Area.Tests.Core;

public class ConnectorRegistryTests
{
    [Fact]
    public void Finds_a_registered_connector_by_id()
    {
        var registry = new ConnectorRegistry([new FakeConnector("github")]);

        Assert.NotNull(registry.Find("github"));
        Assert.Null(registry.Find("gitlab"));
    }

    [Fact]
    public void Finds_triggers_and_reactions_by_type()
    {
        var registry = Fakes.Registry();

        Assert.Equal("tick", registry.FindTrigger("test.tick")?.Id);
        Assert.Equal("echo", registry.FindReaction("test.echo")?.Id);
        Assert.Null(registry.FindTrigger("test.echo"));
        Assert.Null(registry.FindReaction("other.echo"));
        Assert.Null(registry.FindReaction("echo"));
    }

    [Fact]
    public void Rejects_two_connectors_with_the_same_id()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => new ConnectorRegistry([new FakeConnector("github"), new FakeConnector("github")]));

        Assert.Contains("github", ex.Message);
    }

    [Fact]
    public void Rejects_a_connector_declaring_the_same_trigger_twice()
    {
        var connector = new FakeConnector("github", [new FakeTrigger("issue_created"), new FakeTrigger("issue_created")]);

        Assert.Throws<InvalidOperationException>(() => new ConnectorRegistry([connector]));
    }

    private sealed class FakeConnector(string id, IReadOnlyList<ITrigger>? triggers = null) : IConnector
    {
        public string Id => id;
        public AuthKind Auth => AuthKind.None;
        public IReadOnlyList<ITrigger> Triggers => triggers ?? [];
        public IReadOnlyList<IReaction> Reactions => [];
    }

    private sealed class FakeTrigger(string id) : ITrigger
    {
        public string Id => id;
        public string Description => id;
        public ParamSchema Params => ParamSchema.Empty;
        public IReadOnlyList<string> Outputs => [];

        public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct) =>
            Task.FromResult(new PollResult([], null));
    }
}
