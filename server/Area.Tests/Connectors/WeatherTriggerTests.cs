using System.Net;
using Area.Core.Connectors;
using Area.Server.Connectors.Weather;

namespace Area.Tests.Connectors;

public class WeatherTriggerTests
{
    private const string Paris = """{"results":[{"name":"Paris","latitude":48.85341,"longitude":2.3488}]}""";

    [Fact]
    public async Task Rain_forecast_fires_when_rain_is_forecast_tomorrow()
    {
        var result = await new RainForecastTrigger(Meteo(Paris, Forecast("0.5", "5.0"))).PollAsync(Context(), default);

        var e = Assert.Single(result.Events);
        Assert.Equal("2026-12-13", e.ExternalId);
        Assert.Equal("Paris", e.Outputs["city"]);
        Assert.Equal("2026-12-13", e.Outputs["date"]);
        Assert.Equal("0.5", e.Outputs["rain_mm"]);
        Assert.Equal("2026-12-13", result.NextCursor);
    }

    [Fact]
    public async Task Rain_forecast_does_not_fire_without_rain()
    {
        var result = await new RainForecastTrigger(Meteo(Paris, Forecast("0.0", "5.0"))).PollAsync(Context(), default);

        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Rain_forecast_does_not_fire_twice_for_the_same_day()
    {
        var trigger = new RainForecastTrigger(Meteo(Paris, Forecast("0.5", "5.0")));

        var result = await trigger.PollAsync(Context(cursor: "2026-12-13"), default);

        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Temperature_below_fires_under_the_threshold()
    {
        var trigger = new TemperatureBelowTrigger(Meteo(Paris, Forecast("0.0", "-2.5")));

        var result = await trigger.PollAsync(Context("0"), default);

        var e = Assert.Single(result.Events);
        Assert.Equal("2026-12-13", e.ExternalId);
        Assert.Equal("Paris", e.Outputs["city"]);
        Assert.Equal("-2.5", e.Outputs["temperature_min"]);
    }

    [Fact]
    public async Task Temperature_below_does_not_fire_at_or_above_the_threshold()
    {
        var trigger = new TemperatureBelowTrigger(Meteo(Paris, Forecast("0.0", "0.0")));

        var result = await trigger.PollAsync(Context("0"), default);

        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Temperature_below_does_not_fire_twice_for_the_same_day()
    {
        var trigger = new TemperatureBelowTrigger(Meteo(Paris, Forecast("0.0", "-2.5")));

        var result = await trigger.PollAsync(Context("0", "2026-12-13"), default);

        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Fails_when_the_city_is_unknown()
    {
        var trigger = new RainForecastTrigger(Meteo("{}", Forecast("0.5", "5.0")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => trigger.PollAsync(Context(), default));
    }

    private static string Forecast(string rain, string min) =>
        $$$"""{"daily":{"time":["2026-12-12","2026-12-13"],"rain_sum":[0.0,{{{rain}}}],"temperature_2m_min":[0.0,{{{min}}}]}}""";

    private static TriggerContext Context(string? threshold = null, string? cursor = null)
    {
        var parameters = new Dictionary<string, string> { ["city"] = "Paris" };
        if (threshold is not null)
        {
            parameters["threshold"] = threshold;
        }

        return new(parameters, cursor, null);
    }

    private static OpenMeteo Meteo(string geocoding, string forecast) => new(new FakeHttp(geocoding, forecast));

    private sealed class FakeHttp(string geocoding, string forecast) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(geocoding, forecast));
    }

    private sealed class Handler(string geocoding, string forecast) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.RequestUri!.Host.StartsWith("geocoding") ? geocoding : forecast;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
