namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>A notification sent to one person (one device token). Dates are UTC.</summary>
    public class PersonalNotification : NotificationContentBase
    {
        /// <summary>Same value as data.notification_id received by the app, and NotificationLogs.BatchId.</summary>
        public Guid NotificationId { get; set; }

        /// <summary>Recipient's user id given by the caller (optional).</summary>
        public string? UserId { get; set; }

        public string Token { get; set; } = string.Empty;

        public string? ProviderMessageId { get; set; }
        public string? ErrorCode { get; set; }

        public bool IsRead { get; set; }
        public DateTime? ReadDate { get; set; }
    }
}
