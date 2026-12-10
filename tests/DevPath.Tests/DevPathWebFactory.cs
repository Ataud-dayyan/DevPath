using DevPath.Core.Domain;
using DevPath.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DevPath.Tests;

public class DevPathWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _sqliteConnection;
    private readonly string? _postgresTestConn;

    public bool IsUsingPostgres => !string.IsNullOrWhiteSpace(_postgresTestConn);

    public DevPathWebFactory()
    {
        var raw = Environment.GetEnvironmentVariable("DEVPATH_TEST_CONNECTION");
        _postgresTestConn = string.IsNullOrWhiteSpace(raw)
            ? null
            : ConnectionStringHelper.NormalizePostgresConnectionString(raw);

        _sqliteConnection = new SqliteConnection("DataSource=:memory:");
        if (!IsUsingPostgres)
        {
            _sqliteConnection.Open();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<DevPathDbContext>));
            if (descriptor is not null) services.Remove(descriptor);

            if (IsUsingPostgres)
            {
                services.AddDbContext<DevPathDbContext>(opt => opt.UseNpgsql(_postgresTestConn!));
            }
            else
            {
                services.AddDbContext<DevPathDbContext>(opt => opt.UseSqlite(_sqliteConnection));
            }

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DevPathDbContext>();
            if (IsUsingPostgres)
            {
                db.Database.Migrate();
            }
            else
            {
                db.Database.EnsureCreated();
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _sqliteConnection.Dispose();
    }
}
