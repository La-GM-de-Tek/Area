using Area.Core.Connectors;

namespace Area.Server.Connectors;

public static class ConnectorServiceCollectionExtensions
{
    public static IServiceCollection AddConnector<TConnector>(this IServiceCollection services)
        where TConnector : class, IConnector
    {
        services.AddSingleton<IConnector, TConnector>();
        return services;
    }

    public static IServiceCollection AddConnectorRegistry(this IServiceCollection services)
    {
        services.AddSingleton<ConnectorRegistry>();
        return services;
    }
}
