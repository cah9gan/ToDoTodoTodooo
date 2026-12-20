namespace TimeManager.Services.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "TimeManager.Api";
    public string Audience { get; set; } = "TimeManager.Client";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public int EmailVerificationHours { get; set; } = 24;
    public int PasswordResetMinutes { get; set; } = 30;

    // Параметры Argon2id (разумный баланс безопасности и скорости на обычном сервере; в тестах можно снизить).
    public int Argon2MemorySizeKb { get; set; } = 65536;
    public int Argon2Iterations { get; set; } = 3;
    public int Argon2DegreeOfParallelism { get; set; } = 2;

    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";
    public int TokenCleanupIntervalHours { get; set; } = 6;
    public bool TokenCleanupDisabled { get; set; }
}
