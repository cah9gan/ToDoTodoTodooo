using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

public class ReminderDeliveryLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskReminderId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public ReminderChannel Channel { get; set; }
    public DateTimeOffset ScheduledForUtc { get; set; }
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public ReminderDeliveryStatus Status { get; set; }
    public string? ErrorMessage { get; set; }

    public TaskReminder TaskReminder { get; set; } = null!;
}
