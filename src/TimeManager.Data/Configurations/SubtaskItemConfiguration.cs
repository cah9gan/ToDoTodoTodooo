using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class SubtaskItemConfiguration : IEntityTypeConfiguration<SubtaskItem>
{
    public void Configure(EntityTypeBuilder<SubtaskItem> builder)
    {
        builder.ToTable("subtasks");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(s => new { s.TaskItemId, s.SortOrder });

        builder.HasQueryFilter(s => !s.TaskItem.IsDeleted);

        builder.HasOne(s => s.TaskItem)
            .WithMany(t => t.Subtasks)
            .HasForeignKey(s => s.TaskItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
