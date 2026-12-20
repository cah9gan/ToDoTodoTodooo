using TimeManager.Domain.Enums;

namespace TimeManager.Services.Contracts;

public sealed record RecurrenceRuleRequest(
    RecurrenceFrequency Frequency,
    int Interval = 1,
    IReadOnlyList<DayOfWeek>? DaysOfWeek = null,
    DateOnly? EndDate = null,
    int? MaxOccurrences = null);

public sealed record RecurrenceRuleResponse(
    RecurrenceFrequency Frequency,
    int Interval,
    IReadOnlyList<DayOfWeek> DaysOfWeek,
    DateOnly? EndDate,
    int? MaxOccurrences);

public sealed record CreateSubtaskRequest(string Title, int? SortOrder = null);

public sealed record UpdateSubtaskRequest(string Title, bool IsCompleted, int SortOrder, DateOnly? OccurrenceDate = null);

public sealed record SubtaskSortOrderItem(Guid SubtaskId, int SortOrder);

public sealed record ReorderSubtasksRequest(IReadOnlyList<SubtaskSortOrderItem> Items);

public sealed record SubtaskResponse(
    Guid Id,
    string Title,
    bool IsCompleted,
    int SortOrder,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record CreateTaskRequest(
    string Title,
    string? Description,
    bool IsAllDay,
    DateOnly? StartDate,
    DateTimeOffset? StartAtUtc,
    DateTimeOffset? EndAtUtc,
    TaskItemStatus Status,
    TaskPriority Priority,
    Guid? CategoryId,
    string? ColorHex,
    RecurrenceRuleRequest? Recurrence,
    IReadOnlyList<CreateSubtaskRequest>? Subtasks);

public sealed record UpdateTaskRequest(
    string Title,
    string? Description,
    bool IsAllDay,
    DateOnly? StartDate,
    DateTimeOffset? StartAtUtc,
    DateTimeOffset? EndAtUtc,
    TaskItemStatus Status,
    TaskPriority Priority,
    Guid? CategoryId,
    string? ColorHex,
    RecurrenceRuleRequest? Recurrence);

public sealed record UpdateTaskStatusRequest(
    TaskItemStatus Status,
    DateOnly? OccurrenceDate = null);

public sealed record UpsertOccurrenceOverrideRequest(
    TaskItemStatus? Status = null,
    bool IsSkipped = false,
    DateOnly? RescheduledStartDate = null,
    DateTimeOffset? RescheduledStartAtUtc = null,
    DateTimeOffset? RescheduledEndAtUtc = null);

public sealed record OccurrenceOverrideResponse(
    Guid Id,
    Guid TaskItemId,
    DateOnly OccurrenceDate,
    TaskItemStatus? Status,
    bool IsSkipped,
    DateOnly? RescheduledStartDate,
    DateTimeOffset? RescheduledStartAtUtc,
    DateTimeOffset? RescheduledEndAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record TaskFilterQuery(
    TaskItemStatus? Status = null,
    TaskPriority? Priority = null,
    Guid? CategoryId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20,
    DateOnly? From = null,
    DateOnly? To = null,
    bool? OverdueOnly = null,
    string? SortBy = null,
    string? SortDir = null);

public sealed record BulkTaskStatusRequest(
    IReadOnlyList<Guid> TaskIds,
    TaskItemStatus Status);

public sealed record BulkTaskRescheduleRequest(
    IReadOnlyList<Guid> TaskIds,
    DateOnly? NewStartDate = null,
    int? DayOffset = null);

public sealed record BulkTaskDeleteRequest(
    IReadOnlyList<Guid> TaskIds);

public sealed record BulkOperationResponse(int AffectedCount);

public sealed record TrashPurgeResponse(int DeletedCount);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record TaskCategorySummary(Guid Id, string Name, string ColorHex);

public sealed record TaskItemResponse(
    Guid Id,
    string Title,
    string? Description,
    bool IsAllDay,
    DateOnly StartDate,
    DateTimeOffset? StartAtUtc,
    DateTimeOffset? EndAtUtc,
    TaskItemStatus Status,
    TaskPriority Priority,
    TaskCategorySummary? Category,
    string? ColorHex,
    string? EffectiveColorHex,
    RecurrenceRuleResponse? Recurrence,
    IReadOnlyList<SubtaskResponse> Subtasks,
    bool IsDeleted,
    DateTimeOffset? DeletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
