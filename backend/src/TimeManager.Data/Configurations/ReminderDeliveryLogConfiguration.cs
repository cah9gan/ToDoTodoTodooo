using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class ReminderDeliveryLogConfiguration : IEntityTypeConfiguration<ReminderDeliveryLog>
{
    public void Configure(EntityTypeBuilder<ReminderDeliveryLog> builder)
    {
        builder.ToTable("reminder_delivery_logs");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Channel)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(24);

        builder.Property(l => l.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(24);

        builder.Property(l => l.ErrorMessage)
            .HasMaxLength(1000);

        builder.HasIndex(l => new { l.TaskReminderId, l.OccurrenceDate, l.Channel })
            .IsUnique();

        builder.HasQueryFilter(l => !l.TaskReminder.TaskItem.IsDeleted);

        builder.HasOne(l => l.TaskReminder)
            .WithMany(r => r.DeliveryLogs)
            .HasForeignKey(l => l.TaskReminderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
