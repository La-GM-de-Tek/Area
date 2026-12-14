using Area.Server.Features.Auth.Oidc;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Area.Server.Features.Auth;

public static class AuthServiceCollectionExtensions
{
	public static IServiceCollection AddAuth(this IServiceCollection services, IConfiguration config)
	{
		services.Configure<AuthOptions>(config.GetSection("Auth"));

		services
			.AddAuthentication(SessionAuthenticationHandler.SchemeName)
			.AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
			SessionAuthenticationHandler.SchemeName, null);
		services.AddAuthorization();
		services.AddAuthRateLimiting(config);

		services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
		services.AddScoped<Sessions>();
		services.AddScoped<ConfirmationEmails>();

		services.AddHttpClient(OidcProviders.HttpClientName, http => http.Timeout = TimeSpan.FromSeconds(10));
		services.AddSingleton(
			sp => OidcProviders.FromConfiguration(
				config,
				sp.GetRequiredService<IHttpClientFactory>()
			)
		);
		services.AddScoped<OidcClient>();
		services.AddScoped<ExternalAccounts>();
		return services;
	}

	public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
	{
		app.MapGroup("/auth")
			.WithTags("Auth")
			.MapAccounts()
			.MapOidc();
		return app;
	}
}
