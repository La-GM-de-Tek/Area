using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Area.Server.Infra;

public static class InfraServiceCollectionExtensions
{
    public static IServiceCollection AddInfra(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = BuildConnectionString(config);

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AreaDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHealthChecks().AddDbContextCheck<AreaDbContext>("database");
        services.AddHostedService<DatabaseMigrator>();
        return services;
    }

    // Same variable names as the postgres image (see .env.example and docker-compose.yml).
    private static string BuildConnectionString(IConfiguration config) =>
        new NpgsqlConnectionStringBuilder
        {
            Host = Required(config, "POSTGRES_HOST"),
            Port = int.Parse(config["POSTGRES_PORT"] ?? "5432"),
            Database = Required(config, "POSTGRES_DB"),
            Username = Required(config, "POSTGRES_USER"),
            Password = Required(config, "POSTGRES_PASSWORD"),
        }.ConnectionString;

    private static string Required(IConfiguration config, string key) =>
        config[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Missing {key}. Set it in .env (see .env.example and README.md).");
}
