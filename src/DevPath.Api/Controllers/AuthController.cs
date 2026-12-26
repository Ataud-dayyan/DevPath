using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DevPath.Api.Extensions;
using DevPath.Api.Middleware;
using DevPath.Api.Security;
using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Security;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(
    DevPathDbContext db,
    PasswordHashService passwordHasher,
    JwtTokenService jwtTokens,
    CurriculumSeedService seeder,
    IEmailSender emailSender,
    IConfiguration configuration,
    IWebHostEnvironment env) : ControllerBase
{
    [HttpPost("magic-link/request")]
    [AllowAnonymous]
    public async Task<ActionResult<MagicLinkRequestedResponse>> RequestMagicLink(
        [FromBody] MagicLinkRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;

        if (!emailSender.IsLiveProviderConfigured && !env.IsDevelopment() && !env.IsEnvironment("Testing"))
        {
            throw new DomainException(
                "Email sign-in is not configured on this server yet. Set BREVO_API_KEY (or RESEND_API_KEY) and EMAIL_FROM in environment variables.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var expiryMinutes = Math.Clamp(configuration.GetValue<int?>("Email:TokenExpiryMinutes") ?? 15, 5, 60);
        var defaultCooldown = env.IsEnvironment("Testing") ? 0 : 30;
        var cooldownSeconds = Math.Clamp(configuration.GetValue<int?>("Email:CooldownSeconds") ?? defaultCooldown, 0, 300);

        var windowStart = now.AddMinutes(-15);
        var recentTokens = await db.EmailLoginTokens
            .AsNoTracking()
            .Where(t => t.Email == email && t.CreatedAtUtc >= windowStart)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        if (recentTokens.Count >= 5)
        {
            throw new DomainException(
                "Too many sign-in link requests for this email. Please wait a few minutes and check your inbox or spam folder.",
                StatusCodes.Status429TooManyRequests);
        }

        if (cooldownSeconds > 0 && recentTokens.Count > 0)
        {
            var elapsed = (now - recentTokens[0]).TotalSeconds;
            if (elapsed < cooldownSeconds)
            {
                var remaining = Math.Max(1, (int)Math.Ceiling(cooldownSeconds - elapsed));
                throw new DomainException(
                    $"A sign-in link was just sent. Please wait {remaining}s before requesting another.",
                    StatusCodes.Status429TooManyRequests);
            }
        }

        var rawToken = GenerateUrlSafeToken();
        var tokenHash = ComputeSha256Hex(rawToken);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        if (ip is not null && ip.Length > 64) ip = ip[..64];

        var tokenEntity = new EmailLoginToken
        {
            Email = email,
            TokenHash = tokenHash,
            ExpiresAtUtc = now.AddMinutes(expiryMinutes),
            RequestedIp = ip
        };

        var baseUrl = ResolvePublicBaseUrl();
        var magicLinkUrl = $"{baseUrl}/?magic_token={Uri.EscapeDataString(rawToken)}";

        // Send the email first so failed deliveries never trigger false 429 cooldowns
        await emailSender.SendMagicLinkEmailAsync(email, magicLinkUrl, expiryMinutes, ct);

        db.EmailLoginTokens.Add(tokenEntity);
        await db.SaveChangesAsync(ct);

        // Only expose a direct dev preview link when running locally in Development with no live email API key
        string? devPreview = env.IsDevelopment() && !emailSender.IsLiveProviderConfigured
            ? magicLinkUrl
            : null;

        return Ok(new MagicLinkRequestedResponse(
            "Sign-in link sent. Check your inbox (and spam folder) and click the confirmation link to continue.",
            expiryMinutes,
            cooldownSeconds,
            devPreview));
    }

    [HttpPost("magic-link/verify")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> VerifyMagicLink(
        [FromBody] MagicLinkVerifyRequest req, CancellationToken ct)
    {
        var rawToken = req.Token.Trim();
        var tokenHash = ComputeSha256Hex(rawToken);
        var now = DateTime.UtcNow;

        var record = await db.EmailLoginTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (record is null || record.UsedAtUtc is not null || record.ExpiresAtUtc < now)
        {
            throw new UnauthorizedAccessException(
                "This sign-in link is invalid or has expired. Please request a fresh link.");
        }

        // Mark this token and any older unused tokens for the same email as consumed
        record.UsedAtUtc = now;
        var otherUnused = await db.EmailLoginTokens
            .Where(t => t.Email == record.Email && t.Id != record.Id && t.UsedAtUtc == null)
            .ToListAsync(ct);
        foreach (var old in otherUnused)
            old.UsedAtUtc = now;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == record.Email, ct);
        var isNewAccount = false;

        if (user is null)
        {
            isNewAccount = true;
            var username = await GenerateUniqueUsernameAsync(record.Email, ct);
            var displayName = DeriveDisplayName(record.Email);
            var randomSecret = GenerateUrlSafeToken();

            user = new User
            {
                Email = record.Email,
                Username = username,
                DisplayName = displayName,
                PasswordHash = passwordHasher.HashPassword(randomSecret),
                EmailVerifiedAtUtc = now
            };

            db.Users.Add(user);
            await db.SaveChangesAsync(ct);

            var seedDir = ResolveSeedDirectory();
            if (seedDir is not null)
            {
                await seeder.SeedStarterCurriculumForUserAsync(user.Id, seedDir, ct);
            }
        }
        else
        {
            user.EmailVerifiedAtUtc ??= now;
            await db.SaveChangesAsync(ct);
        }

        var (token, expires) = jwtTokens.GenerateToken(user);
        return Ok(new AuthResponse(token, expires, MapProfile(user), isNewAccount));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var username = req.Username.Trim();

        if (await db.Users.AnyAsync(u => u.Email == email || u.Username == username, ct))
            throw new DomainException("An account with that email or username already exists.", StatusCodes.Status409Conflict);

        var user = new User
        {
            Email = email,
            Username = username,
            DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? username : req.DisplayName.Trim(),
            PasswordHash = passwordHasher.HashPassword(req.Password)
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        var seedDir = ResolveSeedDirectory();
        if (seedDir is not null)
        {
            await seeder.SeedStarterCurriculumForUserAsync(user.Id, seedDir, ct);
        }

        var (token, expires) = jwtTokens.GenerateToken(user);
        return Created("/api/v1/auth/me", new AuthResponse(token, expires, MapProfile(user), true));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var lookup = req.EmailOrUsername.Trim();
        var lower = lookup.ToLowerInvariant();

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.Email == lower || u.Username == lookup, ct);

        if (user is null || !passwordHasher.VerifyPassword(req.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email/username or password.");

        var (token, expires) = jwtTokens.GenerateToken(user);
        return Ok(new AuthResponse(token, expires, MapProfile(user)));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new KeyNotFoundException("User account not found.");
        return Ok(MapProfile(user));
    }

    [HttpPut("settings")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> UpdateSettings([FromBody] UpdateSettingsRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new KeyNotFoundException("User account not found.");

        if (!string.IsNullOrWhiteSpace(req.DisplayName))
            user.DisplayName = req.DisplayName.Trim();

        user.FocusDurationMinutes = req.FocusDurationMinutes;
        user.BreakDurationMinutes = req.BreakDurationMinutes;

        if (req.RevisionIntervalsDays is { Count: > 0 })
        {
            var sanitized = req.RevisionIntervalsDays.Where(d => d >= 1 && d <= 365).Distinct().OrderBy(d => d).ToList();
            if (sanitized.Count == 0)
                throw new DomainException("Revision intervals must contain at least one positive day value (1-365).");
            user.RevisionIntervalsJson = JsonHelpers.Serialize(sanitized);
        }

        if (!string.IsNullOrWhiteSpace(req.ThemePreference))
        {
            var theme = req.ThemePreference.Trim().ToLowerInvariant() switch
            {
                "dark" => "midnight",
                "light" => "daylight",
                var t => t
            };
            if (theme is not ("midnight" or "daylight" or "emerald" or "nord" or "sunset"))
                throw new DomainException("ThemePreference must be one of: midnight, daylight, emerald, nord, sunset.");
            user.ThemePreference = theme;
        }

        await db.SaveChangesAsync(ct);
        return Ok(MapProfile(user));
    }

    private string ResolvePublicBaseUrl()
    {
        var configured = configuration["Email:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(configured))
            configured = Environment.GetEnvironmentVariable("APP_BASE_URL");
        if (string.IsNullOrWhiteSpace(configured))
            configured = Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL");

        if (!string.IsNullOrWhiteSpace(configured) &&
            Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return configured.Trim().TrimEnd('/');
        }

        return $"{Request.Scheme}://{Request.Host}".TrimEnd('/');
    }

    private async Task<string> GenerateUniqueUsernameAsync(string email, CancellationToken ct)
    {
        var local = email.Split('@')[0];
        var cleaned = Regex.Replace(local.ToLowerInvariant(), @"[^a-z0-9._-]", "");
        if (cleaned.Length < 3) cleaned = $"learner_{cleaned}";
        if (cleaned.Length > 60) cleaned = cleaned[..60];

        if (!await db.Users.AnyAsync(u => u.Username == cleaned, ct))
            return cleaned;

        for (var i = 0; i < 8; i++)
        {
            var suffix = RandomNumberGenerator.GetHexString(4, lowercase: true);
            var candidate = $"{cleaned}_{suffix}";
            if (!await db.Users.AnyAsync(u => u.Username == candidate, ct))
                return candidate;
        }

        return $"user_{Guid.NewGuid():N}"[..16];
    }

    private static string DeriveDisplayName(string email)
    {
        var local = email.Split('@')[0];
        var parts = Regex.Split(local, @"[._\-+]+")
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => char.ToUpperInvariant(p[0]) + (p.Length > 1 ? p[1..] : string.Empty))
            .ToList();
        var joined = string.Join(' ', parts);
        return string.IsNullOrWhiteSpace(joined) ? "Learner" : (joined.Length > 80 ? joined[..80] : joined);
    }

    private static string GenerateUrlSafeToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private string? ResolveSeedDirectory()
    {
        var candidates = new[]
        {
            Path.Combine(env.ContentRootPath, "content", "seed"),
            Path.Combine(env.ContentRootPath, "..", "..", "content", "seed"),
            Path.Combine(AppContext.BaseDirectory, "content", "seed")
        };
        return candidates.Select(Path.GetFullPath).FirstOrDefault(Directory.Exists);
    }

    private static UserProfileDto MapProfile(User u) => new(
        u.Id,
        u.Email,
        u.Username,
        u.DisplayName,
        u.FocusDurationMinutes,
        u.BreakDurationMinutes,
        RevisionScheduler.GetIntervals(u.RevisionIntervalsJson),
        u.ThemePreference,
        u.CreatedAtUtc,
        u.EmailVerifiedAtUtc.HasValue);
}
