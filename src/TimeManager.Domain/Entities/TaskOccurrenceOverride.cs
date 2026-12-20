using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

/// <summary>
/// Переопределение статуса конкретного экземпляра повторяющейся задачи на определённую дату.
/// </summary>
public class TaskOccurrenceOverride
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskItemId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public TaskItemStatus Status { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public TaskItem TaskItem { get; set; } = null!;
}
