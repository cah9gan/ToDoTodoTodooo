using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class TaskReminderConfiguration : IEntityTypeConfiguration<TaskReminder>
{
    public void Configure(EntityTypeBuilder<TaskReminder> builder)
    {
        builder.ToTable("task_reminders");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Channel)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(24);

        builder.Property(r => r.IsEnabled)
            .HasDefaultValue(true);

        builder.HasIndex(r => new { r.TaskItemId, r.IsEnabled });

        builder.HasQueryFilter(r => !r.TaskItem.IsDeleted);

        builder.HasOne(r => r.TaskItem)
            .WithMany(t => t.Reminders)
            .HasForeignKey(r => r.TaskItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
