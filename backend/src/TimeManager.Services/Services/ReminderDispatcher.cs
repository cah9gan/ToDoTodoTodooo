using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Validation;
using TimeManager.Services.Options;
using TimeManager.Services.Security;

namespace TimeManager.Services.Services;

public interface IReminderDispatcher
{
    Task<int> DispatchDueRemindersAsync(CancellationToken cancellationToken = default);
}

public sealed class ReminderDispatcher : IReminderDispatcher
{
    private readonly AppDbContext _db;
    private readonly IEmailSender _emailSender;
    private readonly IWebPushSender _webPushSender;
    private readonly ReminderOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReminderDispatcher> _logger;

    public ReminderDispatcher(
        AppDbContext db,
        IEmailSender emailSender,
        IWebPushSender webPushSender,
        IOptions<ReminderOptions> options,
        TimeProvider timeProvider,
        ILogger<ReminderDispatcher> logger)
    {
        _db = db;
        _emailSender = emailSender;
        _webPushSender = webPushSender;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public static DateTimeOffset? ComputeScheduledForUtc(
        TaskReminder reminder,
        bool isAllDay,
        DateOnly effectiveDate,
        DateTimeOffset? effectiveStartAtUtc,
        TimeZoneInfo userTimeZone)
    {
        if (isAllDay)
        {
            var localTime = reminder.LocalTimeOfDay ?? ReminderService.DefaultAllDayTime;
            var localDateTime = effectiveDate.ToDateTime(localTime, DateTimeKind.Unspecified);
            return DomainRules.ConvertUnspecifiedLocalToUtc(localDateTime, userTimeZone);
        }

        if (!effectiveStartAtUtc.HasValue)
        {
            return null;
        }

        var offsetMinutes = Math.Max(0, reminder.OffsetMinutesBefore ?? 0);
        return effectiveStartAtUtc.Value.ToUniversalTime().AddMinutes(-offsetMinutes);
    }

    public async Task<int> DispatchDueRemindersAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lookback = TimeSpan.FromMinutes(Math.Max(1, _options.LookbackMinutes));
        var windowStartUtc = nowUtc - lookback;

        var reminders = await _db.TaskReminders
            .Include(r => r.TaskItem)
                .ThenInclude(t => t.User)
            .Include(r => r.TaskItem)
                .ThenInclude(t => t.RecurrenceRule)
            .Include(r => r.TaskItem)
                .ThenInclude(t => t.OccurrenceOverrides)
            .Include(r => r.DeliveryLogs)
            .Where(r => r.IsEnabled)
            .ToListAsync(cancellationToken);

        var dispatchedCount = 0;

        foreach (var reminder in reminders)
        {
            var task = reminder.TaskItem;
            var user = task.User;
            var userTimeZone = DomainRules.TryResolveTimeZone(user.TimeZoneId, out var tz) ? tz : TimeZoneInfo.Utc;
            var todayLocal = DomainRules.ToLocalDate(nowUtc, userTimeZone);

            // Диапазон кандидатов покрывает смещение до 7 дней + разницу часовых поясов.
            var candidates = BuildCandidateOccurrences(task, todayLocal.AddDays(-1), todayLocal.AddDays(8), userTimeZone);

            foreach (var (seriesDate, effectiveDate, effectiveStartUtc, effectiveStatus) in candidates)
            {
                if (effectiveStatus.IsTerminal())
                {
                    continue;
                }

                var scheduledForUtc = ComputeScheduledForUtc(reminder, task.IsAllDay, effectiveDate, effectiveStartUtc, userTimeZone);
                if (!scheduledForUtc.HasValue || scheduledForUtc.Value < windowStartUtc || scheduledForUtc.Value > nowUtc)
                {
                    continue;
                }

                var alreadyLogged = reminder.DeliveryLogs.Any(l =>
                    l.OccurrenceDate == seriesDate && l.Channel == reminder.Channel);
                if (alreadyLogged)
                {
                    continue;
                }

                var (status, errorMessage) = await DeliverAsync(
                    reminder,
                    task,
                    user,
                    effectiveDate,
                    effectiveStartUtc,
                    userTimeZone,
                    nowUtc,
                    cancellationToken);

                _db.ReminderDeliveryLogs.Add(new ReminderDeliveryLog
                {
                    TaskReminderId = reminder.Id,
                    OccurrenceDate = seriesDate,
                    Channel = reminder.Channel,
                    ScheduledForUtc = scheduledForUtc.Value,
                    SentAtUtc = nowUtc,
                    Status = status,
                    ErrorMessage = errorMessage is { Length: > 1000 } ? errorMessage[..1000] : errorMessage
                });

                dispatchedCount++;
            }
        }

        if (dispatchedCount > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return dispatchedCount;
    }

    private static List<(DateOnly SeriesDate, DateOnly EffectiveDate, DateTimeOffset? EffectiveStartUtc, TaskItemStatus EffectiveStatus)>
        BuildCandidateOccurrences(TaskItem task, DateOnly rangeStart, DateOnly rangeEnd, TimeZoneInfo userTimeZone)
    {
        var results = new List<(DateOnly, DateOnly, DateTimeOffset?, TaskItemStatus)>();

        if (task.RecurrenceRule is null)
        {
            if (task.StartDate >= rangeStart && task.StartDate <= rangeEnd)
            {
                results.Add((task.StartDate, task.StartDate, task.StartAtUtc, task.Status));
            }

            return results;
        }

        var overridesByDate = task.OccurrenceOverrides.ToDictionary(o => o.OccurrenceDate);
        var expanded = RecurrenceExpander.Expand(task, rangeStart, rangeEnd, userTimeZone);

        foreach (var occ in expanded)
        {
            if (overridesByDate.TryGetValue(occ.LocalDate, out var ov))
            {
                if (ov.IsSkipped)
                {
                    continue;
                }

                var effDate = ov.RescheduledStartDate ?? occ.LocalDate;
                var effStart = task.IsAllDay ? null : (ov.RescheduledStartAtUtc ?? occ.StartAtUtc);
                var effStatus = ov.Status ?? task.Status;
                results.Add((occ.LocalDate, effDate, effStart, effStatus));
            }
            else
            {
                results.Add((occ.LocalDate, occ.LocalDate, occ.StartAtUtc, task.Status));
            }
        }

        // Также проверяем перенесённые с более ранних/поздних дат экземпляры, попавшие в текущее окно.
        foreach (var ov in task.OccurrenceOverrides)
        {
            if (ov.IsSkipped || !ov.RescheduledStartDate.HasValue)
            {
                continue;
            }

            var targetDate = ov.RescheduledStartDate.Value;
            if (targetDate < rangeStart || targetDate > rangeEnd)
            {
                continue;
            }

            if (results.Any(r => r.Item1 == ov.OccurrenceDate))
            {
                continue;
            }

            results.Add((
                ov.OccurrenceDate,
                targetDate,
                task.IsAllDay ? null : ov.RescheduledStartAtUtc,
                ov.Status ?? task.Status));
        }

        return results;
    }

    private async Task<(ReminderDeliveryStatus Status, string? ErrorMessage)> DeliverAsync(
        TaskReminder reminder,
        TaskItem task,
        User user,
        DateOnly effectiveDate,
        DateTimeOffset? effectiveStartUtc,
        TimeZoneInfo userTimeZone,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var timeLabel = task.IsAllDay || !effectiveStartUtc.HasValue
            ? $"{effectiveDate:yyyy-MM-dd} (весь день)"
            : $"{TimeZoneInfo.ConvertTime(effectiveStartUtc.Value, userTimeZone):yyyy-MM-dd HH:mm} ({user.TimeZoneId})";

        try
        {
            if (reminder.Channel == ReminderChannel.Email)
            {
                var subject = $"TimeManager: напоминание — {task.Title}";
                var body = $"Задача: {task.Title}\nКогда: {timeLabel}";
                if (!string.IsNullOrWhiteSpace(task.Description))
                {
                    body += $"\n\n{task.Description}";
                }

                await _emailSender.SendReminderEmailAsync(user.Email, subject, body, cancellationToken);
                return (ReminderDeliveryStatus.Sent, null);
            }

            var subscriptions = await _db.PushSubscriptions
                .Where(p => p.UserId == user.Id)
                .ToListAsync(cancellationToken);

            if (subscriptions.Count == 0)
            {
                return (ReminderDeliveryStatus.Failed, "No active Web Push subscriptions.");
            }

            var payload = JsonSerializer.Serialize(new
            {
                title = task.Title,
                body = timeLabel,
                taskId = task.Id,
                url = "/today"
            });

            var anySuccess = false;
            string? lastError = null;
            foreach (var sub in subscriptions)
            {
                var res = await _webPushSender.SendAsync(sub, payload, cancellationToken);
                if (res.Success)
                {
                    anySuccess = true;
                    sub.LastSuccessAtUtc = nowUtc;
                }
                else if (res.SubscriptionExpired)
                {
                    _db.PushSubscriptions.Remove(sub);
                    lastError = "Subscription expired and removed.";
                }
                else
                {
                    lastError = res.ErrorMessage;
                }
            }

            return anySuccess
                ? (ReminderDeliveryStatus.Sent, null)
                : (ReminderDeliveryStatus.Failed, lastError ?? "Push delivery failed.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error delivering reminder {ReminderId} for task {TaskId}.", reminder.Id, task.Id);
            return (ReminderDeliveryStatus.Failed, ex.Message);
        }
    }
}
