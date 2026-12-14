using Area.Server.Connectors;
using Area.Server.Connectors.Console;
using Area.Server.Connectors.Timer;
using Area.Server.Connectors.Weather;
using Area.Server.Engine;
using Area.Server.Features.Auth;
using Area.Server.Features.Catalog;
using Area.Server.Features.Runs;
using Area.Server.Features.Workflows;
using Area.Server.Infra;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddInfra(builder.Configuration);
builder.Services.AddAuth(builder.Configuration);
builder.Services.AddHttpClient();

builder.Services
	.AddConnectorRegistry()
	.AddConnector<TimerConnector>()
	.AddConnector<WeatherConnector>()
	.AddConnector<ConsoleConnector>();

builder.Services.AddEngine(builder.Configuration);

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapAbout();
app.MapAuth();
app.MapWorkflows();
app.MapRuns();

await app.MigrateDatabaseAsync();

app.Run();
