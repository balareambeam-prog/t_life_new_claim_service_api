namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>One call to the SMS provider. Dates are UTC.</summary>
    public class SmsLog
    {
        public Guid SmsLogId { get; set; }
        public string? TraceId { get; set; }
        public string MessageType { get; set; } = string.Empty;
        public Guid? OtpId { get; set; }
        public string MobileNo { get; set; } = string.Empty;

        /// <summary>Message as sent, with any OTP code masked.</summary>
        public string? Message { get; set; }

        public bool IsSuccess { get; set; }
        public int? HttpStatusCode { get; set; }
        public string? ProviderStatus { get; set; }
        public string? ProviderMessageId { get; set; }
        public string? ProviderTaskId { get; set; }
        public string? ErrorMessage { get; set; }
        public long DurationMs { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
