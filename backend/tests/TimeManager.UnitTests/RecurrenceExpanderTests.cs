using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Validation;
using TimeManager.Services.Services;

namespace TimeManager.UnitTests;

public sealed class RecurrenceExpanderTests
{
    [Fact]
    public void NonRecurring_ReturnsOnlyWhenInsideRange()
    {
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 12, 20)
        };

        Assert.Single(RecurrenceExpander.Expand(task, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 21), TimeZoneInfo.Utc));
        Assert.Empty(RecurrenceExpander.Expand(task, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 25), TimeZoneInfo.Utc));
    }

    [Fact]
    public void Daily_RespectsIntervalAndEndDate()
    {
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 1, 1),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Daily,
                Interval = 2,
                EndDate = new DateOnly(2026, 1, 6)
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10), TimeZoneInfo.Utc);

        Assert.Equal(
            [new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 3), new DateOnly(2026, 1, 5)],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void Weekdays_SkipsSaturdayAndSunday()
    {
        // 2026-12-18 is Friday
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 12, 18),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Weekdays,
                Interval = 1,
                MaxOccurrences = 3
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 31), TimeZoneInfo.Utc);

        Assert.Equal(
            [new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22)],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void Weekdays_RespectsIntervalTwo()
    {
        // 2026-12-18 is Friday -> Mon (21, skipped) -> Tue (22) -> Wed (23, skipped) -> Thu (24)
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 12, 18),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Weekdays,
                Interval = 2,
                MaxOccurrences = 3
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 31), TimeZoneInfo.Utc);

        Assert.Equal(
            [new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 24)],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void Weekly_MultipleDaysAndIntervalTwo()
    {
        // 2026-12-14 is Monday
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 12, 14),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Weekly,
                Interval = 2,
                DaysOfWeekMask = DomainRules.DaysOfWeekToMask([DayOfWeek.Monday, DayOfWeek.Wednesday])
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 31), TimeZoneInfo.Utc);

        Assert.Equal(
            [
                new DateOnly(2026, 12, 14),
                new DateOnly(2026, 12, 16),
                new DateOnly(2026, 12, 28),
                new DateOnly(2026, 12, 30)
            ],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void Monthly_ClampsEndOfMonthDates()
    {
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2024, 1, 31),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Monthly,
                Interval = 1,
                MaxOccurrences = 4
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2024, 1, 1), new DateOnly(2024, 6, 30), TimeZoneInfo.Utc);

        Assert.Equal(
            [
                new DateOnly(2024, 1, 31),
                new DateOnly(2024, 2, 29), // leap year
                new DateOnly(2024, 3, 31),
                new DateOnly(2024, 4, 30)
            ],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void Yearly_ClampsLeapDay()
    {
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2024, 2, 29),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Yearly,
                Interval = 1,
                MaxOccurrences = 2
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31), TimeZoneInfo.Utc);

        Assert.Equal(
            [new DateOnly(2024, 2, 29), new DateOnly(2025, 2, 28)],
            result.Select(r => r.LocalDate).ToArray());
    }

    [Fact]
    public void TimedRecurring_PreservesLocalWallClockTimeAcrossDst()
    {
        Assert.True(DomainRules.TryResolveTimeZone("Europe/Berlin", out var berlin));

        // 2026-03-28 is CET (+01:00); 2026-03-30 is CEST (+02:00)
        var startUtc = new DateTimeOffset(2026, 3, 28, 8, 0, 0, TimeSpan.Zero); // 09:00 local
        var task = new TaskItem
        {
            IsAllDay = false,
            StartDate = new DateOnly(2026, 3, 28),
            StartAtUtc = startUtc,
            EndAtUtc = startUtc.AddHours(1),
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Daily,
                Interval = 1
            }
        };

        var result = RecurrenceExpander.Expand(task, new DateOnly(2026, 3, 28), new DateOnly(2026, 3, 30), berlin);
        Assert.Equal(3, result.Count);

        foreach (var occ in result)
        {
            var localStart = TimeZoneInfo.ConvertTime(occ.StartAtUtc!.Value, berlin);
            Assert.Equal(new TimeOnly(9, 0), TimeOnly.FromDateTime(localStart.DateTime));
            Assert.Equal(TimeSpan.FromHours(1), occ.EndAtUtc!.Value - occ.StartAtUtc.Value);
        }
    }

    [Fact]
    public void OccursOnDate_MatchesScheduleAccurately()
    {
        var task = new TaskItem
        {
            IsAllDay = true,
            StartDate = new DateOnly(2026, 12, 14), // Monday
            RecurrenceRule = new RecurrenceRule
            {
                Frequency = RecurrenceFrequency.Weekly,
                Interval = 1,
                DaysOfWeekMask = DomainRules.DaysOfWeekToMask([DayOfWeek.Monday, DayOfWeek.Wednesday])
            }
        };

        Assert.True(RecurrenceExpander.OccursOnDate(task, new DateOnly(2026, 12, 14), TimeZoneInfo.Utc));
        Assert.False(RecurrenceExpander.OccursOnDate(task, new DateOnly(2026, 12, 15), TimeZoneInfo.Utc));
        Assert.True(RecurrenceExpander.OccursOnDate(task, new DateOnly(2026, 12, 23), TimeZoneInfo.Utc));
    }

    [Fact]
    public void ReminderSchedule_ComputesDstSafeAllDayAndTimedUtcTimes()
    {
        Assert.True(DomainRules.TryResolveTimeZone("Europe/Berlin", out var berlin));

        var allDayReminder = new TaskReminder { LocalTimeOfDay = null };
        // Summer CEST (+02:00): 09:00 local == 07:00 UTC
        var summerUtc = ReminderDispatcher.ComputeScheduledForUtc(allDayReminder, true, new DateOnly(2026, 7, 1), null, berlin);
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 7, 0, 0, TimeSpan.Zero), summerUtc);

        // Winter CET (+01:00): 09:00 local == 08:00 UTC
        var winterUtc = ReminderDispatcher.ComputeScheduledForUtc(allDayReminder, true, new DateOnly(2026, 12, 20), null, berlin);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero), winterUtc);

        var timedReminder = new TaskReminder { OffsetMinutesBefore = 30 };
        var startUtc = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(startUtc.AddMinutes(-30), ReminderDispatcher.ComputeScheduledForUtc(timedReminder, false, new DateOnly(2026, 12, 20), startUtc, berlin));
    }
}
