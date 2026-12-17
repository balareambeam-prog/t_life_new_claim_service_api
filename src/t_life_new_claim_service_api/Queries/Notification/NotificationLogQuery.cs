using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Notification
{
    public class NotificationLogQuery(ClaimServiceDbContext db) : INotificationLogQuery
    {
        public async Task AddPersonalAsync(PersonalNotification notification, NotificationLog log, CancellationToken cancellationToken = default)
        {
            db.PersonalNotifications.Add(notification);
            db.NotificationLogs.Add(log);
            await db.SaveChangesAsync(cancellationToken);
        }

        public async Task AddBroadcastAsync(BroadcastNotification broadcast, IEnumerable<NotificationLog> logs, CancellationToken cancellationToken = default)
        {
            db.BroadcastNotifications.Add(broadcast);
            db.NotificationLogs.AddRange(logs);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
