using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Notification;

namespace t_life_new_claim_service_api.Services.Notification
{
    public interface INotificationService
    {
        /// <summary>Send to one device token.</summary>
        Task<Response<NotificationSendResponse>> SendToDeviceAsync(SendToDeviceRequest request, CancellationToken cancellationToken = default);

        /// <summary>Send the same notification to many device tokens.</summary>
        Task<Response<BroadcastResponse>> BroadcastToDevicesAsync(BroadcastToDevicesRequest request, CancellationToken cancellationToken = default);

        /// <summary>Send to every device subscribed to a topic (group).</summary>
        Task<Response<NotificationSendResponse>> SendToTopicAsync(SendToTopicRequest request, CancellationToken cancellationToken = default);

        Task<Response<TopicSubscriptionResponse>> SubscribeToTopicAsync(TopicSubscriptionRequest request, CancellationToken cancellationToken = default);

        Task<Response<TopicSubscriptionResponse>> UnsubscribeFromTopicAsync(TopicSubscriptionRequest request, CancellationToken cancellationToken = default);
    }
}
