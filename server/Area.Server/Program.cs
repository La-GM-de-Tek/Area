using Area.Server.Connectors;
using Area.Server.Connectors.Timer;
using Area.Server.Connectors.Weather;
using Area.Server.Features.Catalog;
using Area.Server.Infra;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddInfra(builder.Configuration);
builder.Services.AddHttpClient();

builder.Services
    .AddConnectorRegistry()
    .AddConnector<TimerConnector>()
    .AddConnector<WeatherConnector>();

var app = builder.Build();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapAbout();

app.Run();
