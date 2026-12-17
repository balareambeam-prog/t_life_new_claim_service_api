namespace t_life_new_claim_service_api.Options
{
    /// <summary>Per-client-IP fixed window applied to the Sms endpoints (also used for the Notification endpoints).</summary>
    public sealed class SmsRateLimitOptions
    {
        public const string SectionName = "RateLimiting:Sms";
        public const string NotificationSectionName = "RateLimiting:Notification";

        public int PermitLimit { get; set; } = 10;
        public int WindowSeconds { get; set; } = 60;
    }
}
