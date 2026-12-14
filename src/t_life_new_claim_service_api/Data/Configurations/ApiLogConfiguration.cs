using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data.Configurations
{
    public class ApiLogConfiguration : IEntityTypeConfiguration<ApiLog>
    {
        public void Configure(EntityTypeBuilder<ApiLog> builder)
        {
            builder.ToTable("ApiLogs");
            builder.HasKey(x => x.ApiLogId);
            builder.Property(x => x.ApiLogId).ValueGeneratedOnAdd();

            builder.Property(x => x.TraceId).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.HttpMethod).HasMaxLength(10).IsUnicode(false);
            builder.Property(x => x.RequestPath).HasMaxLength(500);
            builder.Property(x => x.QueryString).HasMaxLength(2000);
            builder.Property(x => x.ClientIp).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.UserAgent).HasMaxLength(500);
            builder.Property(x => x.UserName).HasMaxLength(256);
            // RequestBody, ResponseBody, RequestHeaders, ResponseHeaders => nvarchar(max)

            builder.HasIndex(x => x.CreatedAt);
            builder.HasIndex(x => x.TraceId);
        }
    }
}
