using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class RecurrenceRuleConfiguration : IEntityTypeConfiguration<RecurrenceRule>
{
    public void Configure(EntityTypeBuilder<RecurrenceRule> builder)
    {
        builder.ToTable("recurrence_rules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Frequency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.HasIndex(r => r.TaskItemId)
            .IsUnique();

        builder.HasQueryFilter(r => !r.TaskItem.IsDeleted);

        builder.HasOne(r => r.TaskItem)
            .WithOne(t => t.RecurrenceRule)
            .HasForeignKey<RecurrenceRule>(r => r.TaskItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
