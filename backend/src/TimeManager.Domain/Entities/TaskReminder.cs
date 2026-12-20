using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

public class TaskReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskItemId { get; set; }
    public ReminderChannel Channel { get; set; } = ReminderChannel.Email;

    /// <summary>
    /// За сколько минут до начала задачи со временем отправить напоминание (например, 15 или 60).
    /// </summary>
    public int? OffsetMinutesBefore { get; set; }

    /// <summary>
    /// Локальное время дня для задач «на весь день» (по умолчанию 09:00).
    /// </summary>
    public TimeOnly? LocalTimeOfDay { get; set; }

    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public TaskItem TaskItem { get; set; } = null!;
    public ICollection<ReminderDeliveryLog> DeliveryLogs { get; set; } = new List<ReminderDeliveryLog>();
}
