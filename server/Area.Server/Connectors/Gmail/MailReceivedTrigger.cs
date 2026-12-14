using System.Globalization;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Gmail;

/// <summary>
/// Cursor: time of the newest mail seen, in Unix milliseconds. The first poll only sets it to now,
/// so enabling a workflow does not replay the whole inbox.
/// </summary>
public sealed class MailReceivedTrigger(GmailApi gmail, TimeProvider time) : ITrigger
{
    /// <summary>At most this many new mails are read per poll; older ones beyond it are skipped.</summary>
    public const int MaxPerPoll = 20;
    public string Id => "mail_received";
    public string Description => "Fires when a new email arrives in the Gmail inbox.";

    public ParamSchema Params { get; } = new([
        new ParamDefinition("from", ParamTypes.String, "Only mails from this address, e.g. boss@example.com.", Required: false),
        new ParamDefinition("query", ParamTypes.String, "Extra Gmail search filter, e.g. subject:invoice has:attachment.", Required: false),
    ]);

    public IReadOnlyList<string> Outputs { get; } = ["message_id", "thread_id", "from", "to", "subject", "snippet", "date"];

    public async Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        if (ctx.Cursor is null || !long.TryParse(ctx.Cursor, CultureInfo.InvariantCulture, out long cursor))
        {
            string now = time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            return new PollResult([], now);
        }

        string token = ctx.AccessToken ?? throw ConnectionRequiredException.NotConnected("gmail");
        IReadOnlyList<string> ids = await gmail.ListMessageIdsAsync(token, Query(ctx.Params, cursor), MaxPerPoll, ct);

        List<GmailMessage> fresh = [];
        foreach (string id in ids)
        {
            GmailMessage message = await gmail.GetMessageAsync(token, id, ct);
            if (message.ReceivedAt.ToUnixTimeMilliseconds() > cursor)
            {
                fresh.Add(message);
            }
        }

        fresh.Sort((a, b) => a.ReceivedAt.CompareTo(b.ReceivedAt));
        long next = fresh.Count == 0 ? cursor : fresh[^1].ReceivedAt.ToUnixTimeMilliseconds();
        return new PollResult([.. fresh.Select(ToEvent)], next.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Gmail's <c>after:</c> takes seconds: the same second is listed again and filtered on the exact time.</summary>
    public static string Query(IReadOnlyDictionary<string, string> parameters, long cursorMs)
    {
        List<string> parts = ["in:inbox", $"after:{cursorMs / 1000}"];

        if (parameters.TryGetValue("from", out string? from) && !string.IsNullOrWhiteSpace(from))
        {
            parts.Add($"from:\"{from.Trim().Replace("\"", string.Empty, StringComparison.Ordinal)}\"");
        }

        if (parameters.TryGetValue("query", out string? query) && !string.IsNullOrWhiteSpace(query))
        {
            parts.Add($"({query.Trim()})");
        }

        return string.Join(' ', parts);
    }

    private static TriggerEvent ToEvent(GmailMessage message) =>
        new(message.Id, new Dictionary<string, string>
        {
            ["message_id"] = message.Id,
            ["thread_id"] = message.ThreadId,
            ["from"] = message.Headers.GetValueOrDefault("From", string.Empty),
            ["to"] = message.Headers.GetValueOrDefault("To", string.Empty),
            ["subject"] = message.Headers.GetValueOrDefault("Subject", string.Empty),
            ["snippet"] = message.Snippet,
            ["date"] = message.ReceivedAt.ToString("O", CultureInfo.InvariantCulture),
        });
}
