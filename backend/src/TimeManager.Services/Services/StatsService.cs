using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface IStatsService
{
    Task<StatsResponse> GetStatsAsync(Guid userId, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default);
}

public sealed class StatsService : IStatsService
{
    private const int MaxRangeDays = 366;
    private readonly AppDbContext _db;
    private readonly ICalendarService _calendarService;
    private readonly TimeProvider _timeProvider;

    public StatsService(AppDbContext db, ICalendarService calendarService, TimeProvider timeProvider)
    {
        _db = db;
        _calendarService = calendarService;
        _timeProvider = timeProvider;
    }

    public async Task<StatsResponse> GetStatsAsync(
        Guid userId,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var timeZoneId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var tz = DomainRules.TryResolveTimeZone(timeZoneId, out var resolvedTz) ? resolvedTz : TimeZoneInfo.Utc;
        var todayLocal = DomainRules.ToLocalDate(_timeProvider.GetUtcNow(), tz);

        var resolvedTo = to ?? todayLocal;
        var resolvedFrom = from ?? resolvedTo.AddDays(-29);

        if (resolvedTo < resolvedFrom)
        {
            throw new ValidationAppException("'to' date must be greater than or equal to 'from' date.");
        }

        if (resolvedTo.DayNumber - resolvedFrom.DayNumber > MaxRangeDays)
        {
            throw new ValidationAppException($"Stats range cannot exceed {MaxRangeDays} days.");
        }

        var calendar = await _calendarService.GetRangeAsync(userId, resolvedFrom, resolvedTo, new CalendarFilterQuery(), cancellationToken);
        var items = calendar.Items;

        var totalPlanned = items.Count;
        var completed = items.Count(i => i.Status == TaskItemStatus.Completed);
        var cancelled = items.Count(i => i.Status == TaskItemStatus.Cancelled);
        var inProgress = items.Count(i => i.Status == TaskItemStatus.InProgress);
        var notStarted = items.Count(i => i.Status == TaskItemStatus.NotStarted);
        var postponed = items.Count(i => i.Status == TaskItemStatus.Postponed);
        var overdue = items.Count(i => i.OccurrenceDate < todayLocal && !i.Status.IsTerminal());

        var summary = new StatsSummary(
            totalPlanned,
            completed,
            cancelled,
            overdue,
            inProgress,
            notStarted,
            postponed,
            ComputeRate(completed, totalPlanned - cancelled));

        var byCategory = items
            .GroupBy(i => i.Category?.Id)
            .Select(g =>
            {
                var firstCat = g.First().Category;
                var total = g.Count(x => x.Status != TaskItemStatus.Cancelled);
                var done = g.Count(x => x.Status == TaskItemStatus.Completed);
                return new CategoryStatsItem(
                    firstCat?.Id,
                    firstCat?.Name ?? "Uncategorized",
                    firstCat?.ColorHex ?? "#6B7280",
                    total,
                    done,
                    ComputeRate(done, total));
            })
            .OrderByDescending(c => c.Total)
            .ThenBy(c => c.Name)
            .ToList();

        TaskPriority[] priorityOrder = [TaskPriority.High, TaskPriority.Medium, TaskPriority.Low];
        var byPriority = priorityOrder
            .Select(p =>
            {
                var group = items.Where(i => i.Priority == p && i.Status != TaskItemStatus.Cancelled).ToList();
                var done = group.Count(i => i.Status == TaskItemStatus.Completed);
                return new PriorityStatsItem(p, group.Count, done, ComputeRate(done, group.Count));
            })
            .ToList();

        var itemsByDate = items
            .GroupBy(i => i.OccurrenceDate)
            .ToDictionary(g => g.Key, g => g.ToList());

        var daily = new List<DailyStatsItem>(resolvedTo.DayNumber - resolvedFrom.DayNumber + 1);
        for (var date = resolvedFrom; date <= resolvedTo; date = date.AddDays(1))
        {
            if (itemsByDate.TryGetValue(date, out var dayItems))
            {
                daily.Add(new DailyStatsItem(
                    date,
                    dayItems.Count,
                    dayItems.Count(i => i.Status == TaskItemStatus.Completed),
                    dayItems.Count(i => date < todayLocal && !i.Status.IsTerminal())));
            }
            else
            {
                daily.Add(new DailyStatsItem(date, 0, 0, 0));
            }
        }

        return new StatsResponse(resolvedFrom, resolvedTo, timeZoneId, summary, byCategory, byPriority, daily);
    }

    private static double ComputeRate(int completed, int total) =>
        total <= 0 ? 0.0 : Math.Round(completed * 100.0 / total, 1);
}
