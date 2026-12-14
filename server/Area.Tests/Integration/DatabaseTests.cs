using Area.Server.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Area.Tests.Integration;

[Trait("Category", "Integration")]
[Collection(PostgresCollection.Name)]
public class DatabaseTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Health_endpoint_is_healthy_with_a_real_database()
    {
        await using var server = postgres.CreateServer();
        var client = server.CreateClient();

        using var response = await client.GetAsync("/health");

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Migrations_apply_from_scratch_then_roll_back_to_an_empty_database()
    {
        await using var db = CreateContext();
        var migrator = db.GetService<IMigrator>();

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());

        await migrator.MigrateAsync(Migration.InitialDatabase);

        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0, await UserTableCount(db));
    }

    private AreaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AreaDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    // Tables left behind by the migrations, EF's own bookkeeping tables excepted.
    private static Task<int> UserTableCount(AreaDbContext db) =>
        db.Database
            .SqlQuery<int>($"""
                SELECT count(*)::int AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name NOT LIKE '\_\_EF%'
                """)
            .SingleAsync();
}
