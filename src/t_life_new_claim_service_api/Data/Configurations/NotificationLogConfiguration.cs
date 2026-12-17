using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data.Configurations
{
    public class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
    {
        public void Configure(EntityTypeBuilder<NotificationLog> builder)
        {
            builder.ToTable("NotificationLogs");
            builder.HasKey(x => x.NotificationLogId);

            builder.Property(x => x.TraceId).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.SendType).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.Target).HasMaxLength(4096).IsUnicode(false).IsRequired();
            builder.Property(x => x.Title).HasMaxLength(200);
            builder.Property(x => x.Body).HasMaxLength(1000);
            builder.Property(x => x.Data).HasMaxLength(4000);
            builder.Property(x => x.ProviderMessageId).HasMaxLength(200).IsUnicode(false);
            builder.Property(x => x.ErrorCode).HasMaxLength(50).IsUnicode(false);
            builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

            builder.HasIndex(x => x.BatchId);
            builder.HasIndex(x => x.TraceId);
            builder.HasIndex(x => x.CreatedDate);
        }
    }
}
