using System.Globalization;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class EveryDayAtTrigger(TimeProvider time) : ITrigger
{
    public string Id => "every_day_at";

    public string Description => "Fires every day at the given time (UTC).";

    public ParamSchema Params { get; } = new([new ParamDefinition("time", ParamTypes.Time, "Time of day, HH:mm (UTC).")]);

    public IReadOnlyList<string> Outputs { get; } = ["date", "time"];

    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        var at = TimeOnly.ParseExact(ctx.Params["time"], "HH:mm", CultureInfo.InvariantCulture);
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (TimeOnly.FromDateTime(now.UtcDateTime) < at || ctx.Cursor == today)
        {
            return Task.FromResult(new PollResult([], ctx.Cursor));
        }

        var outputs = new Dictionary<string, string>
        {
            ["date"] = today,
            ["time"] = at.ToString("HH:mm", CultureInfo.InvariantCulture),
        };
        return Task.FromResult(new PollResult([new TriggerEvent(today, outputs)], today));
    }
}
