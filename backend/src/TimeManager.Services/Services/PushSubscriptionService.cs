using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Exceptions;
using TimeManager.Services.Contracts;
using TimeManager.Services.Options;

namespace TimeManager.Services.Services;

public interface IPushSubscriptionService
{
    VapidPublicKeyResponse GetPublicKey();
    Task<IReadOnlyList<PushSubscriptionResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PushSubscriptionResponse> SubscribeAsync(Guid userId, CreatePushSubscriptionRequest request, string? fallbackUserAgent = null, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid subscriptionId, CancellationToken cancellationToken = default);
}

public sealed class PushSubscriptionService : IPushSubscriptionService
{
    private readonly AppDbContext _db;
    private readonly WebPushOptions _options;
    private readonly TimeProvider _timeProvider;

    public PushSubscriptionService(
        AppDbContext db,
        IOptions<WebPushOptions> options,
        TimeProvider timeProvider)
    {
        _db = db;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public VapidPublicKeyResponse GetPublicKey() =>
        new(_options.PublicKey, !string.IsNullOrWhiteSpace(_options.PublicKey) && !string.IsNullOrWhiteSpace(_options.PrivateKey));

    public async Task<IReadOnlyList<PushSubscriptionResponse>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var items = await _db.PushSubscriptions
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return items.Select(Map).ToList();
    }

    public async Task<PushSubscriptionResponse> SubscribeAsync(
        Guid userId,
        CreatePushSubscriptionRequest request,
        string? fallbackUserAgent = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Endpoint) || !Uri.TryCreate(request.Endpoint.Trim(), UriKind.Absolute, out _))
        {
            throw new ValidationAppException("A valid push subscription endpoint URL is required.");
        }

        if (string.IsNullOrWhiteSpace(request.P256dh) || string.IsNullOrWhiteSpace(request.Auth))
        {
            throw new ValidationAppException("Push subscription keys 'p256dh' and 'auth' are required.");
        }

        var endpoint = request.Endpoint.Trim();
        var userAgent = string.IsNullOrWhiteSpace(request.UserAgent) ? fallbackUserAgent : request.UserAgent.Trim();
        if (userAgent is { Length: > 512 })
        {
            userAgent = userAgent[..512];
        }

        var existing = await _db.PushSubscriptions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.Endpoint == endpoint, cancellationToken);

        if (existing is not null)
        {
            existing.P256dh = request.P256dh.Trim();
            existing.Auth = request.Auth.Trim();
            existing.UserAgent = userAgent;
            await _db.SaveChangesAsync(cancellationToken);
            return Map(existing);
        }

        var subscription = new PushSubscription
        {
            UserId = userId,
            Endpoint = endpoint,
            P256dh = request.P256dh.Trim(),
            Auth = request.Auth.Trim(),
            UserAgent = userAgent,
            CreatedAtUtc = _timeProvider.GetUtcNow()
        };

        _db.PushSubscriptions.Add(subscription);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(subscription);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default)
    {
        var subscription = await _db.PushSubscriptions
            .FirstOrDefaultAsync(p => p.Id == subscriptionId && p.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Push subscription was not found.");

        _db.PushSubscriptions.Remove(subscription);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static PushSubscriptionResponse Map(PushSubscription p) => new(
        p.Id,
        p.Endpoint,
        p.UserAgent,
        p.CreatedAtUtc,
        p.LastSuccessAtUtc);
}
