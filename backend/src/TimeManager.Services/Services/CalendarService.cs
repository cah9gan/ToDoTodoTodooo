using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface ICalendarService
{
    Task<TodayResponse> GetTodayAsync(Guid userId, CalendarFilterQuery filter, CancellationToken cancellationToken = default);
    Task<CalendarRangeResponse> GetRangeAsync(Guid userId, DateOnly from, DateOnly to, CalendarFilterQuery filter, CancellationToken cancellationToken = default);
}

public sealed class CalendarService : ICalendarService
{
    private const int MaxCalendarRangeDays = 366;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public CalendarService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<TodayResponse> GetTodayAsync(
        Guid userId,
        CalendarFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.TimeZoneId })
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var timeZone = DomainRules.TryResolveTimeZone(user.TimeZoneId, out var tz) ? tz : TimeZoneInfo.Utc;
        var todayLocal = DomainRules.ToLocalDate(_timeProvider.GetUtcNow(), timeZone);

        var tasks = await LoadActiveTasksForCalendarAsync(userId, filter, cancellationToken);
        var entries = new List<WorkingEntry>();

        foreach (var task in tasks)
        {
            if (task.RecurrenceRule is null)
            {
                if (task.StartDate == todayLocal)
                {
                    entries.Add(CreateEntry(task, todayLocal, task.StartAtUtc, task.EndAtUtc, task.Status, isOverdue: false, originalDate: null));
                }
                else if (task.StartDate < todayLocal && !task.Status.IsTerminal())
                {
                    // Виртуальный автоперенос просроченной незавершённой задачи на «Сегодня» без изменения StartDate в БД.
                    entries.Add(CreateEntry(task, todayLocal, task.StartAtUtc, task.EndAtUtc, task.Status, isOverdue: true, originalDate: task.StartDate));
                }
            }
            else
            {
                // Пропущенные прошлые повторения не дублируются рядом с сегодняшним экземпляром.
                var todayOccurrences = RecurrenceExpander.Expand(task, todayLocal, todayLocal, timeZone);
                foreach (var occ in todayOccurrences)
                {
                    var effectiveStatus = ResolveOccurrenceStatus(task, occ.LocalDate);
                    entries.Add(CreateEntry(task, occ.LocalDate, occ.StartAtUtc, occ.EndAtUtc, effectiveStatus, isOverdue: false, originalDate: null));
                }
            }
        }

        // Фильтр по статусу применяем после наложения TaskOccurrenceOverride.
        if (filter.Status.HasValue)
        {
            entries = entries.Where(e => e.Status == filter.Status.Value).ToList();
        }

        var items = FinalizeEntries(entries);
        return new TodayResponse(
            todayLocal,
            user.TimeZoneId,
            items.Count,
            items.Count(i => i.IsOverdue),
            items.Count(i => i.HasConflict),
            items);
    }

    public async Task<CalendarRangeResponse> GetRangeAsync(
        Guid userId,
        DateOnly from,
        DateOnly to,
        CalendarFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        if (to < from)
        {
            throw new ValidationAppException("'to' date must be greater than or equal to 'from' date.");
        }

        if (to.DayNumber - from.DayNumber > MaxCalendarRangeDays)
        {
            throw new ValidationAppException($"Calendar range cannot exceed {MaxCalendarRangeDays} days.");
        }

        var user = await _db.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.TimeZoneId })
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var timeZone = DomainRules.TryResolveTimeZone(user.TimeZoneId, out var tz) ? tz : TimeZoneInfo.Utc;
        var tasks = await LoadActiveTasksForCalendarAsync(userId, filter, cancellationToken);
        var entries = new List<WorkingEntry>();

        foreach (var task in tasks)
        {
            var occurrences = RecurrenceExpander.Expand(task, from, to, timeZone);
            foreach (var occ in occurrences)
            {
                var effectiveStatus = ResolveOccurrenceStatus(task, occ.LocalDate);
                entries.Add(CreateEntry(task, occ.LocalDate, occ.StartAtUtc, occ.EndAtUtc, effectiveStatus, isOverdue: false, originalDate: null));
            }
        }

        if (filter.Status.HasValue)
        {
            entries = entries.Where(e => e.Status == filter.Status.Value).ToList();
        }

        var items = FinalizeEntries(entries);
        return new CalendarRangeResponse(
            from,
            to,
            user.TimeZoneId,
            items.Count,
            items.Count(i => i.HasConflict),
            items);
    }

    private async Task<List<TaskItem>> LoadActiveTasksForCalendarAsync(
        Guid userId,
        CalendarFilterQuery filter,
        CancellationToken cancellationToken)
    {
        var query = _db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.OccurrenceOverrides)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .Where(t => t.UserId == userId);

        if (filter.Priority.HasValue)
        {
            query = query.Where(t => t.Priority == filter.Priority.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(t => t.CategoryId == filter.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        return await query.ToListAsync(cancellationToken);
    }

    private static TaskItemStatus ResolveOccurrenceStatus(TaskItem task, DateOnly occurrenceDate)
    {
        var ov = task.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == occurrenceDate);
        return ov?.Status ?? task.Status;
    }

    private static WorkingEntry CreateEntry(
        TaskItem task,
        DateOnly occurrenceDate,
        DateTimeOffset? startAtUtc,
        DateTimeOffset? endAtUtc,
        TaskItemStatus status,
        bool isOverdue,
        DateOnly? originalDate)
    {
        var category = task.Category is null
            ? null
            : new TaskCategorySummary(task.Category.Id, task.Category.Name, task.Category.ColorHex);

        var subtasks = task.Subtasks
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.CreatedAtUtc)
            .Select(s => new SubtaskResponse(s.Id, s.Title, s.IsCompleted, s.SortOrder, s.CreatedAtUtc, s.UpdatedAtUtc))
            .ToList();

        return new WorkingEntry(
            task.Id,
            task.Title,
            task.Description,
            task.IsAllDay,
            occurrenceDate,
            startAtUtc,
            endAtUtc,
            status,
            task.Priority,
            category,
            task.ColorHex,
            task.ColorHex ?? task.Category?.ColorHex,
            task.RecurrenceRule is not null,
            isOverdue,
            originalDate,
            subtasks);
    }

    private static IReadOnlyList<CalendarTaskItemResponse> FinalizeEntries(List<WorkingEntry> entries)
    {
        var sorted = entries
            .OrderBy(e => e.OccurrenceDate)
            .ThenByDescending(e => e.IsOverdue)
            .ThenByDescending(e => e.IsAllDay)
            .ThenBy(e => e.StartAtUtc)
            .ThenByDescending(e => e.Priority)
            .ThenBy(e => e.Title)
            .ToList();

        var conflicts = ConflictDetector.DetectConflicts(sorted);

        var result = new List<CalendarTaskItemResponse>(sorted.Count);
        for (var i = 0; i < sorted.Count; i++)
        {
            var e = sorted[i];
            result.Add(new CalendarTaskItemResponse(
                e.TaskId,
                e.Title,
                e.Description,
                e.IsAllDay,
                e.OccurrenceDate,
                e.StartAtUtc,
                e.EndAtUtc,
                e.Status,
                e.Priority,
                e.Category,
                e.ColorHex,
                e.EffectiveColorHex,
                e.IsRecurring,
                e.IsOverdue,
                e.OriginalDate,
                conflicts[i],
                e.Subtasks));
        }

        return result;
    }

    private sealed record WorkingEntry(
        Guid TaskId,
        string Title,
        string? Description,
        bool IsAllDay,
        DateOnly OccurrenceDate,
        DateTimeOffset? StartAtUtc,
        DateTimeOffset? EndAtUtc,
        TaskItemStatus Status,
        TaskPriority Priority,
        TaskCategorySummary? Category,
        string? ColorHex,
        string? EffectiveColorHex,
        bool IsRecurring,
        bool IsOverdue,
        DateOnly? OriginalDate,
        IReadOnlyList<SubtaskResponse> Subtasks) : IConflictCandidate;
}
