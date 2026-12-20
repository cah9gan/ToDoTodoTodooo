using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface IReminderService
{
    Task<IReadOnlyList<ReminderResponse>> GetByTaskAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
    Task<ReminderResponse> CreateAsync(Guid userId, Guid taskId, CreateReminderRequest request, CancellationToken cancellationToken = default);
    Task<ReminderResponse> UpdateAsync(Guid userId, Guid taskId, Guid reminderId, UpdateReminderRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid taskId, Guid reminderId, CancellationToken cancellationToken = default);
}

public sealed class ReminderService : IReminderService
{
    public static readonly TimeOnly DefaultAllDayTime = new(9, 0);
    private const int MaxOffsetMinutesBefore = 7 * 24 * 60; // 7 дней

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public ReminderService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<ReminderResponse>> GetByTaskAsync(
        Guid userId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken);
        if (!taskExists)
        {
            throw new NotFoundAppException("Task was not found.");
        }

        var reminders = await _db.TaskReminders
            .AsNoTracking()
            .Where(r => r.TaskItemId == taskId)
            .OrderBy(r => r.Channel)
            .ThenBy(r => r.OffsetMinutesBefore)
            .ThenBy(r => r.LocalTimeOfDay)
            .ToListAsync(cancellationToken);

        return reminders.Select(Map).ToList();
    }

    public async Task<ReminderResponse> CreateAsync(
        Guid userId,
        Guid taskId,
        CreateReminderRequest request,
        CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .AsNoTracking()
            .Select(t => new { t.Id, t.UserId, t.IsAllDay })
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        var (offsetMinutes, localTime) = ValidateAndNormalize(task.IsAllDay, request.Channel, request.OffsetMinutesBefore, request.LocalTimeOfDay);
        var nowUtc = _timeProvider.GetUtcNow();

        var reminder = new TaskReminder
        {
            TaskItemId = task.Id,
            Channel = request.Channel,
            OffsetMinutesBefore = offsetMinutes,
            LocalTimeOfDay = localTime,
            IsEnabled = request.IsEnabled,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        _db.TaskReminders.Add(reminder);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(reminder);
    }

    public async Task<ReminderResponse> UpdateAsync(
        Guid userId,
        Guid taskId,
        Guid reminderId,
        UpdateReminderRequest request,
        CancellationToken cancellationToken = default)
    {
        var reminder = await _db.TaskReminders
            .Include(r => r.TaskItem)
            .FirstOrDefaultAsync(
                r => r.Id == reminderId && r.TaskItemId == taskId && r.TaskItem.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundAppException("Reminder was not found.");

        var (offsetMinutes, localTime) = ValidateAndNormalize(reminder.TaskItem.IsAllDay, request.Channel, request.OffsetMinutesBefore, request.LocalTimeOfDay);

        reminder.Channel = request.Channel;
        reminder.OffsetMinutesBefore = offsetMinutes;
        reminder.LocalTimeOfDay = localTime;
        reminder.IsEnabled = request.IsEnabled;
        reminder.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
        return Map(reminder);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid taskId,
        Guid reminderId,
        CancellationToken cancellationToken = default)
    {
        var reminder = await _db.TaskReminders
            .FirstOrDefaultAsync(
                r => r.Id == reminderId && r.TaskItemId == taskId && r.TaskItem.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundAppException("Reminder was not found.");

        _db.TaskReminders.Remove(reminder);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static (int? OffsetMinutesBefore, TimeOnly? LocalTimeOfDay) ValidateAndNormalize(
        bool isAllDay,
        ReminderChannel channel,
        int? offsetMinutesBefore,
        TimeOnly? localTimeOfDay)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ValidationAppException("Invalid reminder channel.");
        }

        if (isAllDay)
        {
            if (offsetMinutesBefore.HasValue)
            {
                throw new ValidationAppException("All-day tasks use localTimeOfDay instead of offsetMinutesBefore.");
            }

            return (null, localTimeOfDay ?? DefaultAllDayTime);
        }

        if (!offsetMinutesBefore.HasValue || offsetMinutesBefore.Value < 0 || offsetMinutesBefore.Value > MaxOffsetMinutesBefore)
        {
            throw new ValidationAppException($"offsetMinutesBefore must be between 0 and {MaxOffsetMinutesBefore} minutes for timed tasks.");
        }

        return (offsetMinutesBefore.Value, null);
    }

    private static ReminderResponse Map(TaskReminder r) => new(
        r.Id,
        r.TaskItemId,
        r.Channel,
        r.OffsetMinutesBefore,
        r.LocalTimeOfDay,
        r.IsEnabled,
        r.CreatedAtUtc,
        r.UpdatedAtUtc);
}
