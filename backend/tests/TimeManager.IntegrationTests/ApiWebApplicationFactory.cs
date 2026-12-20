using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TimeManager.Data;
using TimeManager.Services.Security;

namespace TimeManager.IntegrationTests;

public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentDictionary<string, string> VerificationTokens { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentDictionary<string, string> PasswordResetTokens { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentDictionary<string, string> EmailChangeTokens { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentQueue<(string OldEmail, string NewEmail)> EmailChangedNotifications { get; } = new();
    public ConcurrentQueue<(string Email, string Subject, string Body)> ReminderEmails { get; } = new();

    public Task SendEmailVerificationAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        VerificationTokens[email] = rawToken;
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        PasswordResetTokens[email] = rawToken;
        return Task.CompletedTask;
    }

    public Task SendEmailChangeVerificationAsync(string newEmail, string rawToken, CancellationToken cancellationToken = default)
    {
        EmailChangeTokens[newEmail] = rawToken;
        return Task.CompletedTask;
    }

    public Task SendEmailChangedNotificationAsync(string oldEmail, string newEmail, CancellationToken cancellationToken = default)
    {
        EmailChangedNotifications.Enqueue((oldEmail, newEmail));
        return Task.CompletedTask;
    }

    public Task SendReminderEmailAsync(string email, string subject, string bodyText, CancellationToken cancellationToken = default)
    {
        ReminderEmails.Enqueue((email, subject, bodyText));
        return Task.CompletedTask;
    }
}

public sealed class FakeWebPushSender : IWebPushSender
{
    public ConcurrentQueue<(string Endpoint, string Payload)> Sent { get; } = new();
    public ConcurrentDictionary<string, bool> ExpiredEndpoints { get; } = new(StringComparer.Ordinal);

    public Task<WebPushSendResult> SendAsync(TimeManager.Domain.Entities.PushSubscription subscription, string payloadJson, CancellationToken cancellationToken = default)
    {
        if (ExpiredEndpoints.ContainsKey(subscription.Endpoint))
        {
            return Task.FromResult(new WebPushSendResult(false, true, "410 Gone"));
        }

        Sent.Enqueue((subscription.Endpoint, payloadJson));
        return Task.FromResult(new WebPushSendResult(true, false));
    }
}

public sealed class MutableTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public MutableTimeProvider(DateTimeOffset initialUtcNow)
    {
        _utcNow = initialUtcNow;
    }

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    public override DateTimeOffset GetUtcNow() => _utcNow;
}

public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _sqliteConnection;
    private readonly bool _disableRateLimiting;
    private readonly int _authPermitLimit;

    public FakeEmailSender EmailSender { get; } = new();
    public FakeWebPushSender WebPushSender { get; } = new();
    public MutableTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    public ApiWebApplicationFactory(bool disableRateLimiting = true, int authPermitLimit = 20)
    {
        _disableRateLimiting = disableRateLimiting;
        _authPermitLimit = authPermitLimit;
        _sqliteConnection = new SqliteConnection("Data Source=:memory:");
        _sqliteConnection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ApplyMigrationsOnStartup"] = "false",
                ["Jwt:Issuer"] = "TimeManager.Tests",
                ["Jwt:Audience"] = "TimeManager.Tests",
                ["Jwt:SigningKey"] = "INTEGRATION_TEST_SIGNING_KEY_AT_LEAST_32_BYTES_LONG!",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "30",
                ["Security:Argon2MemorySizeKb"] = "8192",
                ["Security:Argon2Iterations"] = "1",
                ["Security:Argon2DegreeOfParallelism"] = "1",
                ["Security:TokenCleanupDisabled"] = "true",
                ["Reminders:Disabled"] = "true",
                ["WebPush:PublicKey"] = "TEST_PUBLIC_KEY",
                ["WebPush:PrivateKey"] = "TEST_PRIVATE_KEY",
                ["RateLimiting:Disabled"] = _disableRateLimiting ? "true" : "false",
                ["RateLimiting:AuthPermitLimit"] = _authPermitLimit.ToString()
            });
        });

        builder.ConfigureServices(services =>
        {
            // Применяем тестовые переопределения RateLimiting тоже через ConfigureAppConfiguration —
            // для полного детерминизма перерегистрируем политику auth после Program.cs не требуется,
            // так как builder.Configuration в AddRateLimiter читается после ConfigureAppConfiguration.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_sqliteConnection));

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);

            services.RemoveAll<IWebPushSender>();
            services.AddSingleton<IWebPushSender>(WebPushSender);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _sqliteConnection.Dispose();
        }
    }
}
