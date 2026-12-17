namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>One message sent through FCM (one row per token for a broadcast). Dates are UTC.</summary>
    public class NotificationLog
    {
        public Guid NotificationLogId { get; set; }
        public string? TraceId { get; set; }

        /// <summary>Groups the rows of one request (all tokens of one broadcast).</summary>
        public Guid BatchId { get; set; }

        /// <summary>DEVICE, BROADCAST or TOPIC.</summary>
        public string SendType { get; set; } = string.Empty;

        /// <summary>Device token, or topic name for TOPIC.</summary>
        public string Target { get; set; } = string.Empty;

        public string? Title { get; set; }
        public string? Body { get; set; }

        /// <summary>Data payload as JSON.</summary>
        public string? Data { get; set; }

        public bool IsSuccess { get; set; }
        public string? ProviderMessageId { get; set; }
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }
        public long DurationMs { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
