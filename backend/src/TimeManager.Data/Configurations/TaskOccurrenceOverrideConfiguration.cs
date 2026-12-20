using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class TaskOccurrenceOverrideConfiguration : IEntityTypeConfiguration<TaskOccurrenceOverride>
{
    public void Configure(EntityTypeBuilder<TaskOccurrenceOverride> builder)
    {
        builder.ToTable("task_occurrence_overrides");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(o => o.IsSkipped)
            .HasDefaultValue(false);

        builder.HasIndex(o => new { o.TaskItemId, o.OccurrenceDate })
            .IsUnique();

        builder.HasIndex(o => new { o.TaskItemId, o.RescheduledStartDate });

        builder.HasQueryFilter(o => !o.TaskItem.IsDeleted);

        builder.HasOne(o => o.TaskItem)
            .WithMany(t => t.OccurrenceOverrides)
            .HasForeignKey(o => o.TaskItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
