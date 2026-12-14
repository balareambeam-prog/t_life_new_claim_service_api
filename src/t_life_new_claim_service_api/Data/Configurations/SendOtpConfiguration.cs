using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data.Configurations
{
    public class SendOtpConfiguration : IEntityTypeConfiguration<SendOtp>
    {
        public void Configure(EntityTypeBuilder<SendOtp> builder)
        {
            builder.ToTable("SendOtp");
            builder.HasKey(x => x.OtpId);
            builder.Property(x => x.OtpId).ValueGeneratedNever();

            builder.Property(x => x.OtpTo).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(x => x.OtpCodeHash).HasMaxLength(64).IsUnicode(false).IsRequired();
            builder.Property(x => x.RefCode).HasMaxLength(10).IsUnicode(false);
            builder.Property(x => x.Channel).HasMaxLength(10).IsUnicode(false).IsRequired();
            builder.Property(x => x.CreateBy).HasMaxLength(50).IsRequired();
            builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

            builder.HasIndex(x => new { x.OtpTo, x.CreatedDate });
            builder.HasIndex(x => new { x.OtpTo, x.LockedUntil });
        }
    }
}
