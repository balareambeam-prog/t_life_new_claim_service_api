namespace t_life_new_claim_service_api.Models.Sms
{
    public class MessageOtpResponse
    {
        public Guid MessageId { get; set; }
        public string? Ref { get; set; }

        /// <summary>ISO-8601 (UTC). When <see cref="IsLimit"/> is true, the time the lock is lifted.</summary>
        public string? ExpiresDate { get; set; }

        public bool? IsLimit { get; set; } = false;
    }
}
