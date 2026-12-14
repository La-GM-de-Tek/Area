using Area.Server.Connectors;
using Area.Server.Connectors.Timer;
using Area.Server.Connectors.Weather;
using Area.Server.Features.Auth;
using Area.Server.Features.Catalog;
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
	.AddConnector<WeatherConnector>();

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

await app.MigrateDatabaseAsync();

app.Run();
