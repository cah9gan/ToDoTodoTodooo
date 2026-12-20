using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeManager.Domain.Entities;
using TimeManager.Services.Options;
using WebPush;

namespace TimeManager.Services.Security;

public sealed record WebPushSendResult(bool Success, bool SubscriptionExpired, string? ErrorMessage = null);

public interface IWebPushSender
{
    Task<WebPushSendResult> SendAsync(TimeManager.Domain.Entities.PushSubscription subscription, string payloadJson, CancellationToken cancellationToken = default);
}

public sealed class WebPushSender : IWebPushSender
{
    private readonly WebPushOptions _options;
    private readonly ILogger<WebPushSender> _logger;

    public WebPushSender(IOptions<WebPushOptions> options, ILogger<WebPushSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<WebPushSendResult> SendAsync(
        TimeManager.Domain.Entities.PushSubscription subscription,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.PublicKey) || string.IsNullOrWhiteSpace(_options.PrivateKey))
        {
            _logger.LogInformation("[DEV PUSH] WebPush VAPID keys are not configured. Skipping endpoint {Endpoint}.", subscription.Endpoint);
            return new WebPushSendResult(false, false, "VAPID keys are not configured.");
        }

        try
        {
            var client = new WebPushClient();
            var pushSub = new WebPush.PushSubscription(subscription.Endpoint, subscription.P256dh, subscription.Auth);
            var vapid = new VapidDetails(_options.Subject, _options.PublicKey, _options.PrivateKey);

            await client.SendNotificationAsync(pushSub, payloadJson, vapid, cancellationToken: cancellationToken);
            return new WebPushSendResult(true, false);
        }
        catch (WebPushException ex) when (ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
        {
            return new WebPushSendResult(false, true, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to deliver Web Push notification to {Endpoint}.", subscription.Endpoint);
            return new WebPushSendResult(false, false, ex.Message);
        }
    }
}
