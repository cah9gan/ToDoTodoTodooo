using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Если true — задача на весь день без конкретного времени (используется StartDate).
    /// Если false — задача с конкретным интервалом StartAtUtc–EndAtUtc.
    /// </summary>
    public bool IsAllDay { get; set; }

    /// <summary>
    /// Дата планирования в часовом поясе пользователя.
    /// Для задач на весь день — основная дата; для задач со временем — локальная дата старта (ускоряет выборки и повторения).
    /// </summary>
    public DateOnly StartDate { get; set; }

    public DateTimeOffset? StartAtUtc { get; set; }
    public DateTimeOffset? EndAtUtc { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.NotStarted;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public Guid? CategoryId { get; set; }

    /// <summary>
    /// Необязательный цвет задачи (#RRGGBB). Перекрывает цвет категории.
    /// </summary>
    public string? ColorHex { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public Category? Category { get; set; }
    public RecurrenceRule? RecurrenceRule { get; set; }
    public ICollection<SubtaskItem> Subtasks { get; set; } = new List<SubtaskItem>();
    public ICollection<TaskOccurrenceOverride> OccurrenceOverrides { get; set; } = new List<TaskOccurrenceOverride>();
    public ICollection<TaskReminder> Reminders { get; set; } = new List<TaskReminder>();
}
