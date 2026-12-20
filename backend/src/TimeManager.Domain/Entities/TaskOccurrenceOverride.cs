using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

/// <summary>
/// Переопределение конкретного экземпляра повторяющейся задачи на исходную дату серии:
/// статус, пропуск или разовый перенос даты/времени без изменения всей серии.
/// </summary>
public class TaskOccurrenceOverride
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskItemId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public TaskItemStatus? Status { get; set; }
    public bool IsSkipped { get; set; }
    public DateOnly? RescheduledStartDate { get; set; }
    public DateTimeOffset? RescheduledStartAtUtc { get; set; }
    public DateTimeOffset? RescheduledEndAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public TaskItem TaskItem { get; set; } = null!;
}
