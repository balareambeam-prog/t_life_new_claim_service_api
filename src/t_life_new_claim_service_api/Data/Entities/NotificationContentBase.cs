namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>
    /// Columns shared by <see cref="PersonalNotification"/> and <see cref="BroadcastNotification"/>
    /// (what the app shows in the in-app card). Not an entity: each table has its own copy of these columns.
    /// </summary>
    public abstract class NotificationContentBase
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? IconUrl { get; set; }
        public string? ClickUrl { get; set; }
        public string? ClickLabel { get; set; }
        public string? Reference { get; set; }
        public string? Category { get; set; }

        /// <summary>The request's own data keys as JSON (the keys the service adds are not repeated here).</summary>
        public string? Data { get; set; }

        /// <summary>High or Normal.</summary>
        public string Priority { get; set; } = string.Empty;

        /// <summary>SENT, PARTIAL (broadcast only) or FAILED. See <c>NotificationStatuses</c>.</summary>
        public string Status { get; set; } = string.Empty;

        public string? TraceId { get; set; }

        /// <summary>UTC.</summary>
        public DateTime CreatedDate { get; set; }
    }
}
