using System.Globalization;
using Area.Core.Connectors;
using Area.Server.Connectors.Weather;

namespace Area.Tests.Live;

/// <summary>
/// Calls the real Open-Meteo API (no account needed). Excluded from the PR checks, run every night:
/// dotnet test --filter "Category=Live". A failure means the API changed or is down, not that a PR broke something.
/// </summary>
[Trait("Category", "Live")]
public class OpenMeteoLiveTests
{
    private static readonly OpenMeteo Meteo = new(new RealHttp());

    [Fact]
    public async Task Tomorrow_forecast_has_the_expected_shape()
    {
        var forecast = await Meteo.TomorrowAsync("Paris", default);

        Assert.Equal("Paris", forecast.City);
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(tomorrow, forecast.Date);
        Assert.NotNull(forecast.RainMm);
        Assert.NotNull(forecast.TemperatureMin);
    }

    [Fact]
    public async Task Weather_triggers_poll_without_error()
    {
        var context = new TriggerContext(new Dictionary<string, string> { ["city"] = "Paris", ["threshold"] = "100" }, null, null);

        var rain = await new RainForecastTrigger(Meteo).PollAsync(context, default);
        var cold = await new TemperatureBelowTrigger(Meteo).PollAsync(context, default);

        // Below 100 °C is always true: the event proves the whole chain works on real data.
        Assert.Single(cold.Events);
        Assert.True(rain.Events.Count <= 1);
    }

    private sealed class RealHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new() { Timeout = TimeSpan.FromSeconds(30) };
    }
}
