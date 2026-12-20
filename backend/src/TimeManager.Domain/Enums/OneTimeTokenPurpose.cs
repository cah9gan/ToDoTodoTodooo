namespace TimeManager.Domain.Enums;

/// <summary>
/// Назначение одноразового токена, хранимого в виде SHA-256 хеша.
/// </summary>
public enum OneTimeTokenPurpose
{
    EmailVerification = 0,
    PasswordReset = 1,
    EmailChange = 2
}
