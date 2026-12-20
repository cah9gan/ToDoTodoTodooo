namespace TimeManager.Services.Contracts;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string DisplayName,
    string? TimeZoneId);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record VerifyEmailRequest(string Token);

public sealed record ResendVerificationRequest(string Email);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record UpdateProfileRequest(string DisplayName, string TimeZoneId);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ChangeEmailRequest(string CurrentPassword, string NewEmail);

public sealed record ConfirmEmailChangeRequest(string Token);

public sealed record SessionMetadata(string? UserAgent, string? IpAddress);

public sealed record SessionResponse(
    Guid Id,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastUsedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    string? UserAgent,
    string? IpAddress,
    bool IsCurrent);

public sealed record UserProfileResponse(
    Guid Id,
    string Email,
    string DisplayName,
    string TimeZoneId,
    bool IsEmailConfirmed,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string? PendingEmail = null);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    UserProfileResponse User);
