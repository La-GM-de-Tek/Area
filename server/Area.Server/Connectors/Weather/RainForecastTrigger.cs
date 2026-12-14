using System.Globalization;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Weather;

public sealed class RainForecastTrigger(OpenMeteo meteo) : ITrigger
{
    public string Id => "rain_forecast";

    public string Description => "Fires when rain is forecast tomorrow in the given city.";

    public ParamSchema Params { get; } = new([new ParamDefinition("city", ParamTypes.String, "City name, e.g. Paris.")]);

    public IReadOnlyList<string> Outputs { get; } = ["city", "date", "rain_mm"];

    public async Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        var forecast = await meteo.TomorrowAsync(ctx.Params["city"], ct);

        if (forecast.RainMm is not > 0 || ctx.Cursor == forecast.Date)
        {
            return new PollResult([], ctx.Cursor);
        }

        var outputs = new Dictionary<string, string>
        {
            ["city"] = forecast.City,
            ["date"] = forecast.Date,
            ["rain_mm"] = forecast.RainMm.Value.ToString(CultureInfo.InvariantCulture),
        };
        return new PollResult([new TriggerEvent(forecast.Date, outputs)], forecast.Date);
    }
}
