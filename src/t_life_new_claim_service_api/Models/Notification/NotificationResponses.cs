namespace t_life_new_claim_service_api.Models.Notification
{
    public class NotificationSendResponse
    {
        /// <summary>Id sent to the app in data.notification_id (also NotificationLogs.BatchId).</summary>
        public Guid NotificationId { get; set; }

        /// <summary>FCM message id (projects/.../messages/...).</summary>
        public string? MessageId { get; set; }

        /// <summary>FCM error code when it failed, e.g. UNREGISTERED.</summary>
        public string? ErrorCode { get; set; }
    }

    public class NotificationFailure
    {
        public string Token { get; set; } = string.Empty;
        public string? ErrorCode { get; set; }

        /// <summary>True when the token is no longer valid and should be deleted by the caller.</summary>
        public bool RemoveToken { get; set; }
    }

    public class BroadcastResponse
    {
        /// <summary>Id sent to every device in data.notification_id (also NotificationLogs.BatchId).</summary>
        public Guid BatchId { get; set; }
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailureCount { get; set; }
        public List<NotificationFailure> Failures { get; set; } = [];
    }

    public class TopicSubscriptionResponse
    {
        public string Topic { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailureCount { get; set; }
        public List<NotificationFailure> Failures { get; set; } = [];
    }
}
