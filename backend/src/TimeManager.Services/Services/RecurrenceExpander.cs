using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Validation;

namespace TimeManager.Services.Services;

public sealed record ExpandedOccurrence(
    DateOnly LocalDate,
    DateTimeOffset? StartAtUtc,
    DateTimeOffset? EndAtUtc);

/// <summary>
/// Чистая логика разворачивания правил повторения без привязки к БД.
/// Для задач со временем сохраняется локальное время суток пользователя с учётом DST.
/// </summary>
public static class RecurrenceExpander
{
    public static bool OccursOnDate(TaskItem task, DateOnly date, TimeZoneInfo userTimeZone)
    {
        return Expand(task, date, date, userTimeZone).Any(o => o.LocalDate == date);
    }

    public static IReadOnlyList<ExpandedOccurrence> Expand(
        TaskItem task,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        TimeZoneInfo userTimeZone)
    {
        if (rangeEnd < rangeStart)
        {
            return Array.Empty<ExpandedOccurrence>();
        }

        if (task.RecurrenceRule is null)
        {
            if (task.StartDate < rangeStart || task.StartDate > rangeEnd)
            {
                return Array.Empty<ExpandedOccurrence>();
            }

            return [new ExpandedOccurrence(task.StartDate, task.StartAtUtc, task.EndAtUtc)];
        }

        var rule = task.RecurrenceRule;
        var interval = Math.Max(1, rule.Interval);
        var effectiveEnd = rule.EndDate.HasValue && rule.EndDate.Value < rangeEnd
            ? rule.EndDate.Value
            : rangeEnd;

        if (effectiveEnd < task.StartDate || effectiveEnd < rangeStart)
        {
            return Array.Empty<ExpandedOccurrence>();
        }

        var (localStartTime, duration) = ExtractLocalTimeAndDuration(task, userTimeZone);
        var results = new List<ExpandedOccurrence>();
        var totalGenerated = 0;

        foreach (var date in EnumerateCandidateDates(task.StartDate, rule, interval, effectiveEnd))
        {
            if (rule.MaxOccurrences.HasValue && totalGenerated >= rule.MaxOccurrences.Value)
            {
                break;
            }

            totalGenerated++;

            if (date < rangeStart)
            {
                continue;
            }

            if (date > effectiveEnd)
            {
                break;
            }

            if (task.IsAllDay || localStartTime is null || duration is null)
            {
                results.Add(new ExpandedOccurrence(date, null, null));
            }
            else
            {
                var startLocal = date.ToDateTime(localStartTime.Value, DateTimeKind.Unspecified);
                var startUtc = DomainRules.ConvertUnspecifiedLocalToUtc(startLocal, userTimeZone);
                var endUtc = startUtc.Add(duration.Value);
                results.Add(new ExpandedOccurrence(date, startUtc, endUtc));
            }
        }

        return results;
    }

    private static (TimeOnly? LocalStartTime, TimeSpan? Duration) ExtractLocalTimeAndDuration(
        TaskItem task,
        TimeZoneInfo userTimeZone)
    {
        if (task.IsAllDay || !task.StartAtUtc.HasValue || !task.EndAtUtc.HasValue)
        {
            return (null, null);
        }

        var localStart = TimeZoneInfo.ConvertTime(task.StartAtUtc.Value, userTimeZone);
        return (TimeOnly.FromDateTime(localStart.DateTime), task.EndAtUtc.Value - task.StartAtUtc.Value);
    }

    private static IEnumerable<DateOnly> EnumerateCandidateDates(
        DateOnly startDate,
        RecurrenceRule rule,
        int interval,
        DateOnly maxDate)
    {
        switch (rule.Frequency)
        {
            case RecurrenceFrequency.Daily:
                for (var date = startDate; date <= maxDate; date = date.AddDays(interval))
                {
                    yield return date;
                }

                break;

            case RecurrenceFrequency.Weekdays:
                var weekdayIndex = 0;
                for (var date = startDate; date <= maxDate; date = date.AddDays(1))
                {
                    if (date.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday)
                    {
                        if (weekdayIndex % interval == 0)
                        {
                            yield return date;
                        }

                        weekdayIndex++;
                    }
                }

                break;

            case RecurrenceFrequency.Weekly:
                var mask = rule.DaysOfWeekMask != 0
                    ? rule.DaysOfWeekMask
                    : 1 << (int)startDate.DayOfWeek;

                // Выравниваем начало недели на понедельник для предсказуемой работы интервала «каждые N недель».
                var weekStart = GetMonday(startDate);
                for (; weekStart <= maxDate; weekStart = weekStart.AddDays(7 * interval))
                {
                    for (var offset = 0; offset < 7; offset++)
                    {
                        var candidate = weekStart.AddDays(offset);
                        if (candidate < startDate)
                        {
                            continue;
                        }

                        if (candidate > maxDate)
                        {
                            yield break;
                        }

                        if ((mask & (1 << (int)candidate.DayOfWeek)) != 0)
                        {
                            yield return candidate;
                        }
                    }
                }

                break;

            case RecurrenceFrequency.Monthly:
                var targetDay = startDate.Day;
                var monthOffset = 0;
                while (true)
                {
                    var monthAnchor = new DateOnly(startDate.Year, startDate.Month, 1).AddMonths(monthOffset * interval);
                    var clampedDay = Math.Min(targetDay, DateTime.DaysInMonth(monthAnchor.Year, monthAnchor.Month));
                    var candidate = new DateOnly(monthAnchor.Year, monthAnchor.Month, clampedDay);
                    if (candidate > maxDate)
                    {
                        yield break;
                    }

                    yield return candidate;
                    monthOffset++;
                }

            case RecurrenceFrequency.Yearly:
                var yearOffset = 0;
                while (true)
                {
                    var year = startDate.Year + (yearOffset * interval);
                    if (year > DateOnly.MaxValue.Year)
                    {
                        yield break;
                    }

                    var clampedDay = Math.Min(startDate.Day, DateTime.DaysInMonth(year, startDate.Month));
                    var candidate = new DateOnly(year, startDate.Month, clampedDay);
                    if (candidate > maxDate)
                    {
                        yield break;
                    }

                    yield return candidate;
                    yearOffset++;
                }
        }
    }

    private static DateOnly GetMonday(DateOnly date)
    {
        var diff = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-diff);
    }
}
