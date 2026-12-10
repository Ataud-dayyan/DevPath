using DevPath.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DevPath.Infrastructure.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DevPathDbContext>
{
    public DevPathDbContext CreateDbContext(string[] args)
    {
        var raw = Environment.GetEnvironmentVariable("DEVPATH_DB_CONNECTION")
            ?? Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=postgres";

        var conn = ConnectionStringHelper.NormalizePostgresConnectionString(raw);
        var optionsBuilder = new DbContextOptionsBuilder<DevPathDbContext>();
        optionsBuilder.UseNpgsql(conn);
        return new DevPathDbContext(optionsBuilder.Options);
    }
}
