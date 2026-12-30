using System.IO.Compression;
using System.Text;
using System.Text.Json.Serialization;
using DevPath.Api.Middleware;
using DevPath.Api.Security;
using DevPath.Core.Domain;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Security;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Render / Cloud PORT binding
var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!builder.Environment.IsEnvironment("Testing") && int.TryParse(portEnv, out var port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Database: PostgreSQL (supports ConnectionStrings:DefaultConnection, Render DATABASE_URL URI, or DEVPATH_DB_CONNECTION)
var rawConnection = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(rawConnection))
    rawConnection = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrWhiteSpace(rawConnection))
    rawConnection = Environment.GetEnvironmentVariable("DEVPATH_DB_CONNECTION");

var normalizedConnection = ConnectionStringHelper.NormalizePostgresConnectionString(rawConnection ?? string.Empty);

if (!builder.Environment.IsEnvironment("Testing"))
{
    if (string.IsNullOrWhiteSpace(normalizedConnection))
    {
        normalizedConnection = "Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=postgres";
    }

    builder.Services.AddDbContext<DevPathDbContext>(options =>
        options.UseNpgsql(normalizedConnection, npgsql =>
        {
            npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
            npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
        }));
}

// Fast Brotli + Gzip compression for API JSON & static assets (shrinks payloads ~75-85%)
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([
        "application/json",
        "application/javascript",
        "text/javascript",
        "text/css",
        "image/svg+xml"
    ]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);

// Application services
builder.Services.AddSingleton<PasswordHashService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddHttpClient<IEmailSender, EmailDeliveryService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<CompetencyService>();
builder.Services.AddScoped<CurriculumSeedService>();
builder.Services.AddScoped<AdaptiveRecommendationService>();

// Authentication (JWT Bearer)
var jwtKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(jwtKey))
    jwtKey = Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");

if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
    {
        jwtKey = "DevPath-Local-Development-Only-Signing-Key-Change-In-Prod-2026!";
    }
    else
    {
        throw new InvalidOperationException("Jwt:SigningKey (or JWT_SIGNING_KEY, min 32 chars) must be set in Production.");
    }
}
builder.Configuration["Jwt:SigningKey"] = jwtKey;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "DevPath.Api",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "DevPath.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers()
    .AddJsonOptions(opt =>
    {
        opt.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "DAYRO Academy API (Powered by DevPath)",
        Version = "v1",
        Description = "DAYRO Academy — Personal Software Engineering Learning & Competency Platform REST API, powered by DevPath."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });
});

var app = builder.Build();

// Auto-apply EF Core migrations on startup (ideal for Render first deploy; disable via AUTO_MIGRATE=false)
if (!app.Environment.IsEnvironment("Testing"))
{
    var autoMigrate = !string.Equals(Environment.GetEnvironmentVariable("AUTO_MIGRATE"), "false", StringComparison.OrdinalIgnoreCase);
    if (autoMigrate)
    {
        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("StartupMigration");
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<DevPathDbContext>();
            db.Database.Migrate();
            logger.LogInformation("Database migrations verified and up to date.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Automatic database migration failed during startup.");
            throw;
        }
    }
}

app.UseForwardedHeaders();
app.UseResponseCompression();
app.UseMiddleware<ExceptionHandlingMiddleware>();

var enableSwagger = app.Environment.IsDevelopment() ||
    string.Equals(Environment.GetEnvironmentVariable("ENABLE_SWAGGER"), "true", StringComparison.OrdinalIgnoreCase);
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "DevPath API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.File.Name;
        var hasVersionQuery = ctx.Context.Request.Query.ContainsKey("v");

        if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
            ctx.Context.Response.Headers.Pragma = "no-cache";
            ctx.Context.Response.Headers.Expires = "0";
        }
        else if (hasVersionQuery && (
            path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
        {
            // Cache-busted (?v=XX) static assets can be cached aggressively by the browser
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else if (path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache, must-revalidate";
        }
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/v1/health", () => Results.Ok(new { status = "healthy", utc = DateTime.UtcNow }));
app.MapFallbackToFile("index.html").AddEndpointFilter(async (ctx, next) =>
{
    ctx.HttpContext.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    return await next(ctx);
});

app.Run();

public partial class Program;
