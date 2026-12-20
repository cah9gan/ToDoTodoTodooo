using TimeManager.Domain.Enums;

namespace TimeManager.Services.Contracts;

public sealed record StatsSummary(
    int TotalPlanned,
    int Completed,
    int Cancelled,
    int Overdue,
    int InProgress,
    int NotStarted,
    int Postponed,
    double CompletionRate);

public sealed record CategoryStatsItem(
    Guid? CategoryId,
    string Name,
    string ColorHex,
    int Total,
    int Completed,
    double CompletionRate);

public sealed record PriorityStatsItem(
    TaskPriority Priority,
    int Total,
    int Completed,
    double CompletionRate);

public sealed record DailyStatsItem(
    DateOnly Date,
    int Total,
    int Completed,
    int Overdue);

public sealed record StatsResponse(
    DateOnly From,
    DateOnly To,
    string TimeZoneId,
    StatsSummary Summary,
    IReadOnlyList<CategoryStatsItem> ByCategory,
    IReadOnlyList<PriorityStatsItem> ByPriority,
    IReadOnlyList<DailyStatsItem> Daily);

public sealed record CalendarFeedTokenResponse(
    string Token,
    string FeedUrl,
    string WebcalUrl,
    DateTimeOffset CreatedAtUtc);

public sealed record BackupProfile(
    Guid Id,
    string Email,
    string DisplayName,
    string TimeZoneId,
    bool IsEmailConfirmed,
    DateTimeOffset CreatedAtUtc);

public sealed record BackupCategory(
    Guid Id,
    string Name,
    string ColorHex,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record BackupSubtaskOverride(
    DateOnly OccurrenceDate,
    bool IsCompleted,
    DateTimeOffset UpdatedAtUtc);

public sealed record BackupSubtask(
    Guid Id,
    string Title,
    bool IsCompleted,
    int SortOrder,
    IReadOnlyList<BackupSubtaskOverride> OccurrenceOverrides);

public sealed record BackupOccurrenceOverride(
    DateOnly OccurrenceDate,
    TaskItemStatus? Status,
    bool IsSkipped,
    DateOnly? RescheduledStartDate,
    DateTimeOffset? RescheduledStartAtUtc,
    DateTimeOffset? RescheduledEndAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record BackupReminder(
    Guid Id,
    ReminderChannel Channel,
    int? OffsetMinutesBefore,
    TimeOnly? LocalTimeOfDay,
    bool IsEnabled);

public sealed record BackupTask(
    Guid Id,
    string Title,
    string? Description,
    bool IsAllDay,
    DateOnly StartDate,
    DateTimeOffset? StartAtUtc,
    DateTimeOffset? EndAtUtc,
    TaskItemStatus Status,
    TaskPriority Priority,
    Guid? CategoryId,
    string? ColorHex,
    bool IsDeleted,
    DateTimeOffset? DeletedAtUtc,
    RecurrenceRuleResponse? Recurrence,
    IReadOnlyList<BackupSubtask> Subtasks,
    IReadOnlyList<BackupOccurrenceOverride> OccurrenceOverrides,
    IReadOnlyList<BackupReminder> Reminders,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record JsonBackupResponse(
    int SchemaVersion,
    DateTimeOffset ExportedAtUtc,
    BackupProfile Profile,
    IReadOnlyList<BackupCategory> Categories,
    IReadOnlyList<BackupTask> Tasks);
