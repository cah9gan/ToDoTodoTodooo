using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using TimeManager.Services.Options;

namespace TimeManager.Services.Security;

/// <summary>
/// Абстракция отправки писем (подтверждение email, сброс пароля, смена email, напоминания).
/// </summary>
public interface IEmailSender
{
    Task SendEmailVerificationAsync(string email, string rawToken, CancellationToken cancellationToken = default);
    Task SendPasswordResetAsync(string email, string rawToken, CancellationToken cancellationToken = default);
    Task SendEmailChangeVerificationAsync(string newEmail, string rawToken, CancellationToken cancellationToken = default);
    Task SendEmailChangedNotificationAsync(string oldEmail, string newEmail, CancellationToken cancellationToken = default);
    Task SendReminderEmailAsync(string email, string subject, string bodyText, CancellationToken cancellationToken = default);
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

    public Task SendEmailChangeVerificationAsync(string newEmail, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_options.FrontendBaseUrl.TrimEnd('/')}/confirm-email-change?token={Uri.EscapeDataString(rawToken)}";
        _logger.LogInformation("[DEV EMAIL] Подтверждение смены email на {Email}. Токен: {Token}. Ссылка: {Link}", newEmail, rawToken, link);
        return Task.CompletedTask;
    }

    public Task SendEmailChangedNotificationAsync(string oldEmail, string newEmail, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[DEV EMAIL] Уведомление на {OldEmail}: email аккаунта изменён на {NewEmail}.", oldEmail, newEmail);
        return Task.CompletedTask;
    }

    public Task SendReminderEmailAsync(string email, string subject, string bodyText, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[DEV EMAIL] Напоминание для {Email}. Тема: {Subject}. Текст: {Body}", email, subject, bodyText);
        return Task.CompletedTask;
    }
}

public sealed class MailKitEmailSender : IEmailSender
{
    private readonly EmailOptions _emailOptions;
    private readonly SecurityOptions _securityOptions;

    public MailKitEmailSender(IOptions<EmailOptions> emailOptions, IOptions<SecurityOptions> securityOptions)
    {
        _emailOptions = emailOptions.Value;
        _securityOptions = securityOptions.Value;
    }

    public Task SendEmailVerificationAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_securityOptions.FrontendBaseUrl.TrimEnd('/')}/verify-email?token={Uri.EscapeDataString(rawToken)}";
        return SendAsync(
            email,
            "TimeManager — подтверждение email",
            $"Чтобы подтвердить ваш адрес электронной почты, перейдите по ссылке:\n{link}\n\nТокен: {rawToken}",
            cancellationToken);
    }

    public Task SendPasswordResetAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_securityOptions.FrontendBaseUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        return SendAsync(
            email,
            "TimeManager — сброс пароля",
            $"Для установки нового пароля перейдите по ссылке:\n{link}\n\nТокен: {rawToken}",
            cancellationToken);
    }

    public Task SendEmailChangeVerificationAsync(string newEmail, string rawToken, CancellationToken cancellationToken = default)
    {
        var link = $"{_securityOptions.FrontendBaseUrl.TrimEnd('/')}/confirm-email-change?token={Uri.EscapeDataString(rawToken)}";
        return SendAsync(
            newEmail,
            "TimeManager — подтверждение нового email",
            $"Вы запросили смену email аккаунта. Для подтверждения перейдите по ссылке:\n{link}\n\nТокен: {rawToken}",
            cancellationToken);
    }

    public Task SendEmailChangedNotificationAsync(string oldEmail, string newEmail, CancellationToken cancellationToken = default)
    {
        return SendAsync(
            oldEmail,
            "TimeManager — email аккаунта изменён",
            $"Email вашего аккаунта TimeManager был успешно изменён на {newEmail}. Если это были не вы, немедленно свяжитесь с поддержкой.",
            cancellationToken);
    }

    public Task SendReminderEmailAsync(string email, string subject, string bodyText, CancellationToken cancellationToken = default)
    {
        return SendAsync(email, subject, bodyText, cancellationToken);
    }

    private async Task SendAsync(string toEmail, string subject, string bodyText, CancellationToken cancellationToken)
    {
        var smtp = _emailOptions.Smtp;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(smtp.FromName, smtp.FromAddress));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = bodyText };

        var secureSocket = smtp.UseSsl
            ? SecureSocketOptions.SslOnConnect
            : smtp.UseStartTls
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.None;

        using var client = new SmtpClient();
        await client.ConnectAsync(smtp.Host, smtp.Port, secureSocket, cancellationToken);

        if (!string.IsNullOrWhiteSpace(smtp.Username))
        {
            await client.AuthenticateAsync(smtp.Username, smtp.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
