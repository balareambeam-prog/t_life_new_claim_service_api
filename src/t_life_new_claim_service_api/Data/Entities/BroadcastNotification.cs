namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>
    /// A notification broadcast to many people. Dates are UTC.
    /// INDIVIDUAL = a list of device tokens (per-token results in NotificationLogs, BatchId = BroadcastId);
    /// GROUP = an FCM topic.
    /// </summary>
    public class BroadcastNotification : NotificationContentBase
    {
        /// <summary>Same value as data.notification_id received by the apps, and NotificationLogs.BatchId.</summary>
        public Guid BroadcastId { get; set; }

        /// <summary>INDIVIDUAL or GROUP. See <c>BroadcastTypes</c>.</summary>
        public string BroadcastType { get; set; } = string.Empty;

        /// <summary>Topic name for GROUP.</summary>
        public string? Topic { get; set; }

        /// <summary>Tokens sent to (INDIVIDUAL). 0 for GROUP: FCM does not say how many devices a topic reaches.</summary>
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailureCount { get; set; }

        /// <summary>FCM message id for GROUP.</summary>
        public string? ProviderMessageId { get; set; }

        /// <summary>FCM error code when a GROUP send failed.</summary>
        public string? ErrorCode { get; set; }
    }
}
