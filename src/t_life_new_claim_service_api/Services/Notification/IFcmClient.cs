using t_life_new_claim_service_api.Models.Notification;

namespace t_life_new_claim_service_api.Services.Notification
{
    /// <summary>
    /// Thin wrapper over the Firebase Admin SDK. Provider errors come back as failed results, never as exceptions
    /// (only cancellation is thrown).
    /// </summary>
    public interface IFcmClient
    {
        /// <summary>Most tokens FCM accepts in one multicast call.</summary>
        const int MaxMulticastTokens = 500;

        /// <summary>Most tokens FCM accepts in one topic (un)subscribe call.</summary>
        const int MaxTopicTokens = 1000;

        Task<FcmSendResult> SendToTokenAsync(string token, FcmContent content, CancellationToken cancellationToken = default);

        Task<FcmSendResult> SendToTopicAsync(string topic, FcmContent content, CancellationToken cancellationToken = default);

        /// <summary>One result per token, in the same order. At most <see cref="MaxMulticastTokens"/> tokens.</summary>
        Task<IReadOnlyList<FcmSendResult>> SendMulticastAsync(IReadOnlyList<string> tokens, FcmContent content, CancellationToken cancellationToken = default);

        /// <summary>At most <see cref="MaxTopicTokens"/> tokens.</summary>
        Task<FcmTopicResult> SubscribeToTopicAsync(IReadOnlyList<string> tokens, string topic, CancellationToken cancellationToken = default);

        /// <summary>At most <see cref="MaxTopicTokens"/> tokens.</summary>
        Task<FcmTopicResult> UnsubscribeFromTopicAsync(IReadOnlyList<string> tokens, string topic, CancellationToken cancellationToken = default);
    }
}
