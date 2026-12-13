using Area.Core.Connectors;

namespace Area.Server.Connectors.Weather;

public sealed class WeatherConnector(IHttpClientFactory http) : IConnector
{
    public string Id => "weather";

    public AuthKind Auth => AuthKind.None;

    public IReadOnlyList<ITrigger> Triggers { get; } = [new RainForecastTrigger(new(http)), new TemperatureBelowTrigger(new(http))];

    public IReadOnlyList<IReaction> Reactions { get; } = [];
}
