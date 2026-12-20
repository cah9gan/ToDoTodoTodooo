using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeManager.Domain.Entities;

namespace TimeManager.Data.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("push_subscriptions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Endpoint)
            .IsRequired()
            .HasMaxLength(2048);

        builder.Property(p => p.P256dh)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(p => p.Auth)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(p => p.UserAgent)
            .HasMaxLength(512);

        builder.HasIndex(p => new { p.UserId, p.Endpoint })
            .IsUnique();

        builder.HasOne(p => p.User)
            .WithMany(u => u.PushSubscriptions)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
