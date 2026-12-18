using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Security.Cryptography;
using Testcontainers.PostgreSql;

namespace Area.Tests.Integration;

/// <summary>
/// One real PostgreSQL (same image as docker-compose.yml) shared by every integration test.
/// Needs Docker. Run only the unit tests with: dotnet test --filter "Category!=Integration".
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Database = "area_tests";
    public const string Username = "area";
    public const string Password = "area";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase(Database)
        .WithUsername(Username)
        .WithPassword(Password)
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public string Host => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort);

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>The real server, wired to this database through the same variables as docker-compose.yml.</summary>
    public WebApplicationFactory<Program> CreateServer() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("POSTGRES_HOST", Host)
            .UseSetting("POSTGRES_PORT", Port.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .UseSetting("POSTGRES_DB", Database)
            .UseSetting("POSTGRES_USER", Username)
            .UseSetting("POSTGRES_PASSWORD", Password)
            .UseSetting("TOKEN_ENCRYPTION_KEY", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
