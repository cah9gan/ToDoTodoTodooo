namespace TimeManager.Domain.Entities;

/// <summary>
/// Независимый статус выполнения подзадачи для конкретной даты повторяющейся задачи.
/// </summary>
public class SubtaskOccurrenceOverride
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubtaskItemId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public SubtaskItem SubtaskItem { get; set; } = null!;
}
