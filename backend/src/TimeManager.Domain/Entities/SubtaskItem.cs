namespace TimeManager.Domain.Entities;

public class SubtaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public TaskItem TaskItem { get; set; } = null!;
    public ICollection<SubtaskOccurrenceOverride> OccurrenceOverrides { get; set; } = new List<SubtaskOccurrenceOverride>();
}
