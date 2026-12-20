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

        var tasks = await LoadActiveTasksForCalendarAsync(
            userId,
            filter,
            todayLocal: todayLocal,
            rangeFrom: null,
            rangeTo: null,
            cancellationToken);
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
                AppendRecurringEntries(entries, task, todayLocal, todayLocal, timeZone);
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
        var tasks = await LoadActiveTasksForCalendarAsync(
            userId,
            filter,
            todayLocal: null,
            rangeFrom: from,
            rangeTo: to,
            cancellationToken);
        var entries = new List<WorkingEntry>();

        foreach (var task in tasks)
        {
            if (task.RecurrenceRule is null)
            {
                var occurrences = RecurrenceExpander.Expand(task, from, to, timeZone);
                foreach (var occ in occurrences)
                {
                    entries.Add(CreateEntry(task, occ.LocalDate, occ.StartAtUtc, occ.EndAtUtc, task.Status, isOverdue: false, originalDate: null));
                }
            }
            else
            {
                AppendRecurringEntries(entries, task, from, to, timeZone);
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
        DateOnly? todayLocal,
        DateOnly? rangeFrom,
        DateOnly? rangeTo,
        CancellationToken cancellationToken)
    {
        var query = _db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.OccurrenceOverrides)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
                .ThenInclude(s => s.OccurrenceOverrides)
            .Where(t => t.UserId == userId);

        // Сужаем выборку на уровне SQL, чтобы не загружать в память неактуальные разовые задачи.
        if (todayLocal.HasValue)
        {
            var today = todayLocal.Value;
            query = query.Where(t =>
                t.RecurrenceRule != null ||
                t.StartDate == today ||
                (t.StartDate < today &&
                 t.Status != TaskItemStatus.Completed &&
                 t.Status != TaskItemStatus.Cancelled));
        }
        else if (rangeFrom.HasValue && rangeTo.HasValue)
        {
            var from = rangeFrom.Value;
            var to = rangeTo.Value;
            query = query.Where(t =>
                t.RecurrenceRule != null ||
                (t.StartDate >= from && t.StartDate <= to));
        }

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

    private static void AppendRecurringEntries(
        List<WorkingEntry> entries,
        TaskItem task,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        TimeZoneInfo timeZone)
    {
        var overridesByOriginalDate = task.OccurrenceOverrides
            .ToDictionary(o => o.OccurrenceDate);

        var occurrences = RecurrenceExpander.Expand(task, rangeStart, rangeEnd, timeZone);
        foreach (var occ in occurrences)
        {
            if (overridesByOriginalDate.TryGetValue(occ.LocalDate, out var ov))
            {
                if (ov.IsSkipped)
                {
                    continue;
                }

                if (ov.RescheduledStartDate.HasValue && ov.RescheduledStartDate.Value != occ.LocalDate)
                {
                    // Перенесён на другую дату — будет добавлен в проходе по перенесённым overrides, если целевая дата в диапазоне.
                    continue;
                }

                var isTimeRescheduled = ov.RescheduledStartAtUtc.HasValue && ov.RescheduledEndAtUtc.HasValue;
                var startUtc = isTimeRescheduled ? ov.RescheduledStartAtUtc : occ.StartAtUtc;
                var endUtc = isTimeRescheduled ? ov.RescheduledEndAtUtc : occ.EndAtUtc;
                var effectiveStatus = ov.Status ?? task.Status;
                entries.Add(CreateEntry(
                    task,
                    occ.LocalDate,
                    startUtc,
                    endUtc,
                    effectiveStatus,
                    isOverdue: false,
                    originalDate: isTimeRescheduled ? occ.LocalDate : null,
                    isRescheduled: isTimeRescheduled));
            }
            else
            {
                entries.Add(CreateEntry(task, occ.LocalDate, occ.StartAtUtc, occ.EndAtUtc, task.Status, isOverdue: false, originalDate: null));
            }
        }

        // Добавляем экземпляры, перенесённые с других дат серии в текущий диапазон [rangeStart, rangeEnd].
        foreach (var ov in task.OccurrenceOverrides)
        {
            if (ov.IsSkipped || !ov.RescheduledStartDate.HasValue)
            {
                continue;
            }

            var targetDate = ov.RescheduledStartDate.Value;
            if (targetDate == ov.OccurrenceDate || targetDate < rangeStart || targetDate > rangeEnd)
            {
                continue;
            }

            var effectiveStatus = ov.Status ?? task.Status;
            entries.Add(CreateEntry(
                task,
                targetDate,
                task.IsAllDay ? null : ov.RescheduledStartAtUtc,
                task.IsAllDay ? null : ov.RescheduledEndAtUtc,
                effectiveStatus,
                isOverdue: false,
                originalDate: ov.OccurrenceDate,
                isRescheduled: true));
        }
    }

    private static WorkingEntry CreateEntry(
        TaskItem task,
        DateOnly occurrenceDate,
        DateTimeOffset? startAtUtc,
        DateTimeOffset? endAtUtc,
        TaskItemStatus status,
        bool isOverdue,
        DateOnly? originalDate,
        bool isRescheduled = false)
    {
        var category = task.Category is null
            ? null
            : new TaskCategorySummary(task.Category.Id, task.Category.Name, task.Category.ColorHex);

        var seriesDate = task.RecurrenceRule is not null
            ? (originalDate ?? occurrenceDate)
            : (DateOnly?)null;

        var subtasks = task.Subtasks
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.CreatedAtUtc)
            .Select(s =>
            {
                var isCompleted = seriesDate.HasValue
                    ? (s.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == seriesDate.Value)?.IsCompleted ?? s.IsCompleted)
                    : s.IsCompleted;
                return new SubtaskResponse(s.Id, s.Title, isCompleted, s.SortOrder, s.CreatedAtUtc, s.UpdatedAtUtc);
            })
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
            isRescheduled,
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
                e.Subtasks,
                e.IsRescheduled));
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
        bool IsRescheduled,
        IReadOnlyList<SubtaskResponse> Subtasks) : IConflictCandidate;
}
