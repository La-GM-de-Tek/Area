namespace Area.Core.Connectors;

public interface ITrigger
{
    string Id { get; }

    string Description { get; }

    ParamSchema Params { get; }

    IReadOnlyList<string> Outputs { get; }

    Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct);
}

public sealed record TriggerContext(
    IReadOnlyDictionary<string, string> Params,
    string? Cursor,
    string? AccessToken);

public sealed record PollResult(IReadOnlyList<TriggerEvent> Events, string? NextCursor);

public sealed record TriggerEvent(string ExternalId, IReadOnlyDictionary<string, string> Outputs);
