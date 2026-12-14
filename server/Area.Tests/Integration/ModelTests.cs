using Area.Server.Infra;
using Microsoft.EntityFrameworkCore;

namespace Area.Tests.Integration;

public class ModelTests
{
    [Fact]
    public void Every_model_change_has_a_migration()
    {
        // No connection is opened: EF compares the model with the last migration snapshot.
        using var db = new AreaDbContext(
            new DbContextOptionsBuilder<AreaDbContext>()
                .UseNpgsql("Host=unused")
                .UseSnakeCaseNamingConvention()
                .Options);

        Assert.False(
            db.Database.HasPendingModelChanges(),
            "The EF Core model changed without a migration. Run: dotnet ef migrations add <Name> --project Area.Server");
    }
}
