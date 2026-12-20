namespace TimeManager.Domain.Enums;

/// <summary>
/// Жизненный цикл задачи.
/// </summary>
public enum TaskItemStatus
{
    /// <summary>Не выполнена.</summary>
    NotStarted = 0,

    /// <summary>В работе.</summary>
    InProgress = 1,

    /// <summary>Отложена.</summary>
    Postponed = 2,

    /// <summary>Выполнена.</summary>
    Completed = 3,

    /// <summary>Отменена.</summary>
    Cancelled = 4
}

public static class TaskItemStatusExtensions
{
    /// <summary>
    /// Завершённые статусы не считаются просроченными и не переносятся автоматически на «Сегодня».
    /// </summary>
    public static bool IsTerminal(this TaskItemStatus status) =>
        status is TaskItemStatus.Completed or TaskItemStatus.Cancelled;
}
