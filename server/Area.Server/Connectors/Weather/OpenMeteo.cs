using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Area.Server.Connectors.Weather;

public sealed record Forecast(string City, string Date, double? RainMm, double? TemperatureMin);

public sealed class OpenMeteo(IHttpClientFactory http)
{
    public async Task<Forecast> TomorrowAsync(string city, CancellationToken ct)
    {
        var client = http.CreateClient();

        var search = await client.GetFromJsonAsync<GeocodingResponse>(
            $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1", ct);
        var place = search?.Results?.FirstOrDefault()
            ?? throw new InvalidOperationException($"City '{city}' not found.");

        var lat = place.Latitude.ToString(CultureInfo.InvariantCulture);
        var lon = place.Longitude.ToString(CultureInfo.InvariantCulture);
        var forecast = await client.GetFromJsonAsync<ForecastResponse>(
            $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&daily=rain_sum,temperature_2m_min&timezone=UTC&forecast_days=2", ct)
            ?? throw new InvalidOperationException("Empty forecast.");

        return new Forecast(place.Name, forecast.Daily.Time[1], forecast.Daily.RainSum[1], forecast.Daily.TemperatureMin[1]);
    }

    private sealed record GeocodingResponse(IReadOnlyList<Place>? Results);

    private sealed record Place(string Name, double Latitude, double Longitude);

    private sealed record ForecastResponse(Daily Daily);

    private sealed record Daily(
        IReadOnlyList<string> Time,
        [property: JsonPropertyName("rain_sum")] IReadOnlyList<double?> RainSum,
        [property: JsonPropertyName("temperature_2m_min")] IReadOnlyList<double?> TemperatureMin);
}
