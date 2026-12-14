using System.Globalization;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Weather;

public sealed class TemperatureBelowTrigger(OpenMeteo meteo) : ITrigger
{
    public string Id => "temperature_below";

    public string Description => "Fires when the minimum temperature forecast tomorrow in the given city is below the threshold.";

    public ParamSchema Params { get; } = new([
        new ParamDefinition("city", ParamTypes.String, "City name, e.g. Paris."),
        new ParamDefinition("threshold", ParamTypes.Number, "Temperature in °C."),
    ]);

    public IReadOnlyList<string> Outputs { get; } = ["city", "date", "temperature_min"];

    public async Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        var threshold = double.Parse(ctx.Params["threshold"], CultureInfo.InvariantCulture);
        var forecast = await meteo.TomorrowAsync(ctx.Params["city"], ct);

        if (forecast.TemperatureMin is not { } min || min >= threshold || ctx.Cursor == forecast.Date)
        {
            return new PollResult([], ctx.Cursor);
        }

        var outputs = new Dictionary<string, string>
        {
            ["city"] = forecast.City,
            ["date"] = forecast.Date,
            ["temperature_min"] = min.ToString(CultureInfo.InvariantCulture),
        };
        return new PollResult([new TriggerEvent(forecast.Date, outputs)], forecast.Date);
    }
}
