using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class SubtaskOccurrenceOverrideConfiguration : IEntityTypeConfiguration<SubtaskOccurrenceOverride>
{
    public void Configure(EntityTypeBuilder<SubtaskOccurrenceOverride> builder)
    {
        builder.ToTable("subtask_occurrence_overrides");
        builder.HasKey(o => o.Id);

        builder.HasIndex(o => new { o.SubtaskItemId, o.OccurrenceDate })
            .IsUnique();

        builder.HasQueryFilter(o => !o.SubtaskItem.TaskItem.IsDeleted);

        builder.HasOne(o => o.SubtaskItem)
            .WithMany(s => s.OccurrenceOverrides)
            .HasForeignKey(o => o.SubtaskItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
