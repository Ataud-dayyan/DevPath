using System.Collections.Concurrent;
using DevPath.Core.Domain;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DevPath.Tests;

public sealed record SentMagicEmail(string ToEmail, string MagicLinkUrl, int ExpiresInMinutes);

public sealed class RecordingEmailSender : IEmailSender
{
    public ConcurrentQueue<SentMagicEmail> Sent { get; } = new();
    public bool IsLiveProviderConfigured => true;
    public string ActiveProviderName => "TestRecorder";

    public Task SendMagicLinkEmailAsync(string toEmail, string magicLinkUrl, int expiresInMinutes, CancellationToken ct = default)
    {
        Sent.Enqueue(new SentMagicEmail(toEmail, magicLinkUrl, expiresInMinutes));
        return Task.CompletedTask;
    }

    public SentMagicEmail? LatestFor(string email) =>
        Sent.Reverse().FirstOrDefault(e => string.Equals(e.ToEmail, email, StringComparison.OrdinalIgnoreCase));
}

public class DevPathWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _sqliteConnection;
    private readonly string? _postgresTestConn;

    public bool IsUsingPostgres => !string.IsNullOrWhiteSpace(_postgresTestConn);
    public RecordingEmailSender EmailRecorder { get; } = new();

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

            var emailDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IEmailSender));
            if (emailDescriptor is not null) services.Remove(emailDescriptor);
            services.AddSingleton<IEmailSender>(EmailRecorder);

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
