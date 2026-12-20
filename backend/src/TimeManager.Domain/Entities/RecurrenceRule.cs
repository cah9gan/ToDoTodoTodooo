using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

/// <summary>
/// Правило повторения задачи. Редактируется для всей серии целиком.
/// </summary>
public class RecurrenceRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskItemId { get; set; }
    public RecurrenceFrequency Frequency { get; set; }
    public int Interval { get; set; } = 1;

    /// <summary>
    /// Битовая маска дней недели для Weekly: bit 0 = Sunday, ..., bit 6 = Saturday (соответствует DayOfWeek).
    /// </summary>
    public int DaysOfWeekMask { get; set; }

    public DateOnly? EndDate { get; set; }
    public int? MaxOccurrences { get; set; }

    public TaskItem TaskItem { get; set; } = null!;
}
