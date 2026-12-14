using Area.Server.Infra.Crypto;

namespace Area.Server.Features.Connections;

public static class ConnectionsServiceCollectionExtensions
{
    public static IServiceCollection AddConnections(this IServiceCollection services, IConfiguration config)
    {
        // Built on first use: a server without TOKEN_ENCRYPTION_KEY still serves /about.json.
        services.AddSingleton<ITokenProtector>(_ => AesGcmTokenProtector.FromConfiguration(config));
        services.AddSingleton(_ => OAuthServices.FromConfiguration(config));
        services.AddHttpClient(OAuthClient.HttpClientName, http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddScoped<OAuthClient>();
        services.AddScoped<ConnectionTokens>();
        return services;
    }
}
