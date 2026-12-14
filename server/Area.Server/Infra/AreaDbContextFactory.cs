using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Area.Server.Infra;

public sealed class AreaDbContextFactory : IDesignTimeDbContextFactory<AreaDbContext>
{
	public AreaDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<AreaDbContext>().UseNpgsql().UseSnakeCaseNamingConvention().Options);
}
