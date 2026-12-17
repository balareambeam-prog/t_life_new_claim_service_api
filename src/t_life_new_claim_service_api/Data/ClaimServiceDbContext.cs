using Microsoft.EntityFrameworkCore;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Data
{
    public class ClaimServiceDbContext(DbContextOptions<ClaimServiceDbContext> options) : DbContext(options)
    {
        public DbSet<SendOtp> SendOtps => Set<SendOtp>();
        public DbSet<SmsLog> SmsLogs => Set<SmsLog>();
        public DbSet<ApiLog> ApiLogs => Set<ApiLog>();
        public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
        public DbSet<PersonalNotification> PersonalNotifications => Set<PersonalNotification>();
        public DbSet<BroadcastNotification> BroadcastNotifications => Set<BroadcastNotification>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClaimServiceDbContext).Assembly);
        }
    }
}
