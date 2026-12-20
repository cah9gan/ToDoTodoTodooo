using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeManager.Services.Options;

namespace TimeManager.Services.Security;

/// <summary>
/// Абстракция отправки писем. В v1 используется dev-реализация с логированием ссылок/токенов.
/// </summary>
public interface IEmailSender
{
    Task SendEmailVerificationAsync(string email, string rawToken, CancellationToken cancellationToken = default);
    Task SendPasswordResetAsync(string email, string rawToken, CancellationToken cancellationToken = default);
}

public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;
    private readonly SecurityOptions _options;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger, IOptions<SecurityOptions> options)
    {
        _logger = logger;
        _options = options.Value;
    }

    public Task SendEmailVerificationAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_options.FrontendBaseUrl.TrimEnd('/')}/verify-email?token={Uri.EscapeDataString(rawToken)}";
        _logger.LogInformation("[DEV EMAIL] Подтверждение email для {Email}. Токен: {Token}. Ссылка: {Link}", email, rawToken, link);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_options.FrontendBaseUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        _logger.LogInformation("[DEV EMAIL] Сброс пароля для {Email}. Токен: {Token}. Ссылка: {Link}", email, rawToken, link);
        return Task.CompletedTask;
    }
}
