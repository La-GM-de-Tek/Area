using Area.Server.Connectors;
using Area.Server.Connectors.Console;
using Area.Server.Connectors.Timer;
using Area.Server.Connectors.Weather;
using Area.Server.Engine;
using Area.Server.Features.Catalog;
using Area.Server.Features.Runs;
using Area.Server.Features.Workflows;
using Area.Server.Infra;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddInfra(builder.Configuration);
builder.Services.AddHttpClient();

builder.Services
    .AddConnectorRegistry()
    .AddConnector<TimerConnector>()
    .AddConnector<WeatherConnector>()
    .AddConnector<ConsoleConnector>();

builder.Services.AddEngine(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapAbout();
app.MapWorkflows();
app.MapRuns();

app.Run();
