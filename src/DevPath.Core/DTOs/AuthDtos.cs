using System.ComponentModel.DataAnnotations;

namespace DevPath.Core.DTOs;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(3), MaxLength(100)] string Username,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [MaxLength(150)] string? DisplayName);

public record LoginRequest(
    [Required] string EmailOrUsername,
    [Required] string Password);

public record MagicLinkRequest(
    [Required, EmailAddress, MaxLength(256)] string Email);

public record MagicLinkRequestedResponse(
    string Message,
    int ExpiresInMinutes,
    int ResendCooldownSeconds,
    string? DevVerificationUrl = null);

public record MagicLinkVerifyRequest(
    [Required, MinLength(16), MaxLength(256)] string Token);

public record AuthResponse(
    string Token,
    DateTime ExpiresAtUtc,
    UserProfileDto User,
    bool IsNewAccount = false);

public record UserProfileDto(
    Guid Id,
    string Email,
    string Username,
    string DisplayName,
    int FocusDurationMinutes,
    int BreakDurationMinutes,
    List<int> RevisionIntervalsDays,
    string ThemePreference,
    DateTime CreatedAtUtc,
    bool IsEmailVerified = false);

public record UpdateSettingsRequest(
    [MaxLength(150)] string? DisplayName,
    [Range(5, 180)] int FocusDurationMinutes,
    [Range(1, 60)] int BreakDurationMinutes,
    List<int>? RevisionIntervalsDays,
    [MaxLength(20)] string? ThemePreference);
