namespace TimeManager.Services.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "TimeManager.Api";
    public string Audience { get; set; } = "TimeManager.Client";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
    public int RefreshGraceWindowSeconds { get; set; } = 15;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Logging"; // Logging | Smtp
    public SmtpOptions Smtp { get; set; } = new();
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "noreply@timemanager.local";
    public string FromName { get; set; } = "TimeManager";
    public bool UseSsl { get; set; }
    public bool UseStartTls { get; set; }
}

public sealed class WebPushOptions
{
    public const string SectionName = "WebPush";

    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
    public string Subject { get; set; } = "mailto:noreply@timemanager.local";
}

public sealed class ReminderOptions
{
    public const string SectionName = "Reminders";

    public bool Disabled { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    public int LookbackMinutes { get; set; } = 15;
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
