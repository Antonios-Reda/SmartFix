using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record RegisterCustomerRequest(
    string FullName, string Email, string Password, string? Phone, string PreferredLanguage = "ar");

public sealed record RegisterTechnicianRequest(
    string FullName, string Nickname, string Email, string Password, string Phone, string PreferredLanguage,
    string? Bio, int YearsOfExperience, int[] SkillCategoryIds, int[] AreaIds);

public sealed record LoginRequest(string Email, string Password, UserRole Role);

public sealed record ForgotPasswordRequest(string Email, UserRole Role);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AuthUserDto(
    int Id,
    UserRole Role,
    string Email,
    string FullName,
    string PreferredLanguage,
    string? Nickname,
    VerificationStatus? VerificationStatus,
    bool HasProfilePhoto);

/// <summary>Internal result handed to the API layer so it can set cookies.</summary>
public sealed record AuthSession(
    AuthUserDto User,
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);

public sealed record PasswordResetIssued(string? TokenForDevelopmentOnly);
