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

    public DevPathWebFactory()
    {
        _postgresTestConn = Environment.GetEnvironmentVariable("DEVPATH_TEST_CONNECTION");
        _sqliteConnection = new SqliteConnection("DataSource=:memory:");
        if (string.IsNullOrWhiteSpace(_postgresTestConn))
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

            if (!string.IsNullOrWhiteSpace(_postgresTestConn))
            {
                services.AddDbContext<DevPathDbContext>(opt => opt.UseNpgsql(_postgresTestConn));
            }
            else
            {
                services.AddDbContext<DevPathDbContext>(opt => opt.UseSqlite(_sqliteConnection));
            }

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DevPathDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _sqliteConnection.Dispose();
    }
}
