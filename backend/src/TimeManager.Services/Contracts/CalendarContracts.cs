using TimeManager.Domain.Enums;

namespace TimeManager.Services.Contracts;

public sealed record CalendarFilterQuery(
    TaskItemStatus? Status = null,
    TaskPriority? Priority = null,
    Guid? CategoryId = null,
    string? Search = null);

public sealed record CalendarTaskItemResponse(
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
    bool HasConflict,
    IReadOnlyList<SubtaskResponse> Subtasks,
    bool IsRescheduled = false);

public sealed record TodayResponse(
    DateOnly LocalDate,
    string TimeZoneId,
    int TotalCount,
    int OverdueCount,
    int ConflictCount,
    IReadOnlyList<CalendarTaskItemResponse> Items);

public sealed record CalendarRangeResponse(
    DateOnly From,
    DateOnly To,
    string TimeZoneId,
    int TotalCount,
    int ConflictCount,
    IReadOnlyList<CalendarTaskItemResponse> Items);
