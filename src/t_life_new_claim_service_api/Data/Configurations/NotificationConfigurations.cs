using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data.Configurations
{
    public class PersonalNotificationConfiguration : IEntityTypeConfiguration<PersonalNotification>
    {
        public void Configure(EntityTypeBuilder<PersonalNotification> builder)
        {
            builder.ToTable("PersonalNotifications");
            builder.HasKey(x => x.NotificationId);
            builder.ConfigureContent();

            builder.Property(x => x.UserId).HasMaxLength(100);
            builder.Property(x => x.Token).HasMaxLength(4096).IsUnicode(false).IsRequired();
            builder.Property(x => x.ProviderMessageId).HasMaxLength(200).IsUnicode(false);
            builder.Property(x => x.ErrorCode).HasMaxLength(50).IsUnicode(false);

            builder.HasIndex(x => new { x.UserId, x.CreatedDate });
            builder.HasIndex(x => x.CreatedDate);
        }
    }

    public class BroadcastNotificationConfiguration : IEntityTypeConfiguration<BroadcastNotification>
    {
        public void Configure(EntityTypeBuilder<BroadcastNotification> builder)
        {
            builder.ToTable("BroadcastNotifications");
            builder.HasKey(x => x.BroadcastId);
            builder.ConfigureContent();

            builder.Property(x => x.BroadcastType).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.Topic).HasMaxLength(900).IsUnicode(false);
            builder.Property(x => x.ProviderMessageId).HasMaxLength(200).IsUnicode(false);
            builder.Property(x => x.ErrorCode).HasMaxLength(50).IsUnicode(false);

            builder.HasIndex(x => new { x.BroadcastType, x.CreatedDate });
            builder.HasIndex(x => x.CreatedDate);
        }
    }

    internal static class NotificationContentConfiguration
    {
        public static void ConfigureContent<T>(this EntityTypeBuilder<T> builder) where T : NotificationContentBase
        {
            builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
            builder.Property(x => x.Body).HasMaxLength(1000).IsRequired();
            builder.Property(x => x.ImageUrl).HasMaxLength(1000);
            builder.Property(x => x.IconUrl).HasMaxLength(1000);
            builder.Property(x => x.ClickUrl).HasMaxLength(1000);
            builder.Property(x => x.ClickLabel).HasMaxLength(30);
            builder.Property(x => x.Reference).HasMaxLength(50);
            builder.Property(x => x.Category).HasMaxLength(30).IsUnicode(false);
            builder.Property(x => x.Data).HasMaxLength(4000);
            builder.Property(x => x.Priority).HasMaxLength(10).IsUnicode(false).IsRequired();
            builder.Property(x => x.Status).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.TraceId).HasMaxLength(64).IsUnicode(false);
        }
    }
}
