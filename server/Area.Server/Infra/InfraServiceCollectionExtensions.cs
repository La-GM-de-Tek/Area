using Microsoft.EntityFrameworkCore;

namespace Area.Server.Infra;

public static class InfraServiceCollectionExtensions
{
    public static IServiceCollection AddInfra(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Missing connection string 'Default'. Set ConnectionStrings__Default (see README.md or docker-compose.yml).");

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AreaDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHealthChecks().AddDbContextCheck<AreaDbContext>("database");
        return services;
    }
}
