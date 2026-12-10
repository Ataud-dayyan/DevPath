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
    IWebHostEnvironment env) : ControllerBase
{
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

        // Seed the editable starter C# & .NET Backend Engineering curriculum from external JSON packs
        var seedDir = ResolveSeedDirectory();
        if (seedDir is not null)
        {
            await seeder.SeedStarterCurriculumForUserAsync(user.Id, seedDir, ct);
        }

        var (token, expires) = jwtTokens.GenerateToken(user);
        return Created("/api/v1/auth/me", new AuthResponse(token, expires, MapProfile(user)));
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
        u.CreatedAtUtc);
}
