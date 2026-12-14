using Area.Core.Connectors;

namespace Area.Tests.Core;

public static class Fakes
{
    public static readonly RecordingReaction Echo = new(
        "echo",
        new ParamSchema([
            new ParamDefinition("text", ParamTypes.String, "Text."),
            new ParamDefinition("count", ParamTypes.Number, "Count.", Required: false),
        ]),
        ["text"],
        p => new Dictionary<string, string> { ["text"] = p["text"] });

    public static ConnectorRegistry Registry(params IReaction[] reactions) =>
        new([
            new FakeConnector(
                "test",
                [new FakeTrigger("tick", new ParamSchema([new ParamDefinition("at", ParamTypes.Time, "Time.")]), ["date", "time"])],
                reactions.Length == 0 ? [Echo] : reactions),
        ]);

    public static Dictionary<string, string> Params(params (string Name, string Value)[] values) =>
        values.ToDictionary(v => v.Name, v => v.Value);
}

public sealed class FakeConnector(
    string id, IReadOnlyList<ITrigger> triggers, IReadOnlyList<IReaction> reactions, AuthKind auth = AuthKind.None) : IConnector
{
    public string Id => id;
    public AuthKind Auth => auth;
    public IReadOnlyList<ITrigger> Triggers => triggers;
    public IReadOnlyList<IReaction> Reactions => reactions;
}

public sealed class FakeTrigger(string id, ParamSchema parameters, IReadOnlyList<string> outputs) : ITrigger
{
    public string Id => id;
    public string Description => id;
    public ParamSchema Params => parameters;
    public IReadOnlyList<string> Outputs => outputs;

    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct) => Task.FromResult(new PollResult([], ctx.Cursor));
}

public sealed class RecordingReaction(
    string id,
    ParamSchema parameters,
    IReadOnlyList<string> outputs,
    Func<IReadOnlyDictionary<string, string>, Dictionary<string, string>> execute) : IReaction
{
    public List<ReactionContext> Calls { get; } = [];

    public string Id => id;
    public string Description => id;
    public ParamSchema Params => parameters;
    public IReadOnlyList<string> Outputs => outputs;

    public Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct)
    {
        Calls.Add(ctx);
        return Task.FromResult(new NodeOutput(execute(ctx.Params)));
    }
}
