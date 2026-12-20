using TimeManager.Domain.Enums;

namespace TimeManager.Services.Contracts;

public sealed record CreateReminderRequest(
    ReminderChannel Channel,
    int? OffsetMinutesBefore = null,
    TimeOnly? LocalTimeOfDay = null,
    bool IsEnabled = true);

public sealed record UpdateReminderRequest(
    ReminderChannel Channel,
    int? OffsetMinutesBefore = null,
    TimeOnly? LocalTimeOfDay = null,
    bool IsEnabled = true);

public sealed record ReminderResponse(
    Guid Id,
    Guid TaskItemId,
    ReminderChannel Channel,
    int? OffsetMinutesBefore,
    TimeOnly? LocalTimeOfDay,
    bool IsEnabled,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record CreatePushSubscriptionRequest(
    string Endpoint,
    string P256dh,
    string Auth,
    string? UserAgent = null);

public sealed record PushSubscriptionResponse(
    Guid Id,
    string Endpoint,
    string? UserAgent,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastSuccessAtUtc);

public sealed record VapidPublicKeyResponse(
    string PublicKey,
    bool IsConfigured);
