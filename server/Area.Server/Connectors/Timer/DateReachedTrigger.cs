using System.Globalization;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Timer;

public sealed class DateReachedTrigger(TimeProvider time) : ITrigger
{
    public string Id => "date_reached";

    public string Description => "Fires once, when the given date and time is reached.";

    public ParamSchema Params { get; } = new([new ParamDefinition("at", ParamTypes.DateTime, "Date and time, ISO 8601.")]);

    public IReadOnlyList<string> Outputs { get; } = ["date", "time"];

    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        var at = DateTimeOffset.Parse(ctx.Params["at"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();
        var id = at.ToString("O", CultureInfo.InvariantCulture);

        if (time.GetUtcNow() < at || ctx.Cursor == id)
        {
            return Task.FromResult(new PollResult([], ctx.Cursor));
        }

        var outputs = new Dictionary<string, string>
        {
            ["date"] = at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["time"] = at.ToString("HH:mm", CultureInfo.InvariantCulture),
        };
        return Task.FromResult(new PollResult([new TriggerEvent(id, outputs)], id));
    }
}
