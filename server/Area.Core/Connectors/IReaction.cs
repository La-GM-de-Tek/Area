namespace Area.Core.Connectors;

public interface IReaction
{
    string Id { get; }

    string Description { get; }

    ParamSchema Params { get; }

    IReadOnlyList<string> Outputs { get; }

    Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct);
}

public sealed record ReactionContext(
    IReadOnlyDictionary<string, string> Params,
    string? AccessToken,
    string IdempotencyKey);

public sealed record NodeOutput(IReadOnlyDictionary<string, string> Values);
