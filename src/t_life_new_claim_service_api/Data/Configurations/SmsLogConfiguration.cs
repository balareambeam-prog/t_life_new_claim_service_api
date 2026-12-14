using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data.Configurations
{
    public class SmsLogConfiguration : IEntityTypeConfiguration<SmsLog>
    {
        public void Configure(EntityTypeBuilder<SmsLog> builder)
        {
            builder.ToTable("SmsLogs");
            builder.HasKey(x => x.SmsLogId);

            builder.Property(x => x.TraceId).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.MessageType).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.MobileNo).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.Message).HasMaxLength(1000);
            builder.Property(x => x.ProviderStatus).HasMaxLength(20).IsUnicode(false);
            builder.Property(x => x.ProviderMessageId).HasMaxLength(100).IsUnicode(false);
            builder.Property(x => x.ProviderTaskId).HasMaxLength(100).IsUnicode(false);
            builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

            builder.HasIndex(x => new { x.MobileNo, x.CreatedDate });
            builder.HasIndex(x => x.OtpId);
            builder.HasIndex(x => x.TraceId);
        }
    }
}
