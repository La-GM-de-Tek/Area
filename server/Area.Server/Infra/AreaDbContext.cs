using Microsoft.EntityFrameworkCore;

namespace Area.Server.Infra;

public sealed class AreaDbContext(DbContextOptions<AreaDbContext> options) : DbContext(options);
