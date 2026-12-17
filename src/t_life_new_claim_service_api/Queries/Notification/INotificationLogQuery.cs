using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Notification
{
    public interface INotificationLogQuery
    {
        /// <summary>Saves the personal notification and its delivery log in one transaction.</summary>
        Task AddPersonalAsync(PersonalNotification notification, NotificationLog log, CancellationToken cancellationToken = default);

        /// <summary>Saves the broadcast and its delivery logs (one per token, none for GROUP) in one transaction.</summary>
        Task AddBroadcastAsync(BroadcastNotification broadcast, IEnumerable<NotificationLog> logs, CancellationToken cancellationToken = default);
    }
}
