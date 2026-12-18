using Area.Server.Connectors;
using Area.Server.Connectors.Console;
using Area.Server.Connectors.Gmail;
using Area.Server.Connectors.Timer;
using Area.Server.Connectors.Weather;
using Area.Server.Engine;
using Area.Server.Features.Auth;
using Area.Server.Features.Catalog;
using Area.Server.Features.Connections;
using Area.Server.Features.Runs;
using Area.Server.Features.Workflows;
using Area.Server.Infra;
using Area.Server.Infra.Crypto;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddInfra(builder.Configuration);
builder.Services.AddAuth(builder.Configuration);
builder.Services.AddConnections(builder.Configuration);
builder.Services.AddHttpClient();

builder.Services
	.AddConnectorRegistry()
	.AddConnector<TimerConnector>()
	.AddConnector<WeatherConnector>()
	.AddConnector<ConsoleConnector>()
	.AddConnector<GmailConnector>();

builder.Services.AddEngine(builder.Configuration);

WebApplication app = builder.Build();

// Stops here on a missing or invalid TOKEN_ENCRYPTION_KEY, instead of failing on the first run or connection.
app.Services.GetRequiredService<ITokenProtector>();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapAbout();
app.MapAuth();
app.MapConnections();
app.MapWorkflows();
app.MapRuns();

await app.MigrateDatabaseAsync();

app.Run();
