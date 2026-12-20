using TimeManager.Domain.Enums;
using TimeManager.Services.Services;

namespace TimeManager.UnitTests;

public sealed class ConflictDetectorTests
{
    private sealed record Candidate(
        bool IsAllDay,
        DateTimeOffset? StartAtUtc,
        DateTimeOffset? EndAtUtc,
        TaskItemStatus Status) : IConflictCandidate;

    [Fact]
    public void DetectsOverlappingTimedActiveTasks()
    {
        var baseTime = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var items = new[]
        {
            new Candidate(false, baseTime, baseTime.AddHours(2), TaskItemStatus.NotStarted),
            new Candidate(false, baseTime.AddHours(1), baseTime.AddHours(3), TaskItemStatus.InProgress),
            new Candidate(false, baseTime.AddHours(3), baseTime.AddHours(4), TaskItemStatus.NotStarted) // adjacent
        };

        var conflicts = ConflictDetector.DetectConflicts(items);

        Assert.Equal([true, true, false], conflicts);
    }

    [Fact]
    public void IgnoresAllDayAndTerminalStatuses()
    {
        var baseTime = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var items = new[]
        {
            new Candidate(true, null, null, TaskItemStatus.NotStarted),
            new Candidate(false, baseTime, baseTime.AddHours(2), TaskItemStatus.NotStarted),
            new Candidate(false, baseTime.AddMinutes(30), baseTime.AddHours(1), TaskItemStatus.Completed),
            new Candidate(false, baseTime.AddMinutes(30), baseTime.AddHours(1), TaskItemStatus.Cancelled)
        };

        var conflicts = ConflictDetector.DetectConflicts(items);

        Assert.Equal([false, false, false, false], conflicts);
    }
}
