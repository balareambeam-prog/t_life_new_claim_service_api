using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Options
{
    /// <summary>Bound from the "SMSOTP" section (same keys as t_life_new_web_site_api).</summary>
    public sealed class SmsOptions
    {
        public const string SectionName = "SMSOTP";

        [Required] public string SMSUser { get; set; } = string.Empty;
        [Required] public string SMSPass { get; set; } = string.Empty;
        [Required] public string SMSMessageOtp { get; set; } = string.Empty;
        [Required] public string SMSMessage { get; set; } = string.Empty;
        public string? SMSSender { get; set; }
        [Required, Url] public string SMSUrl { get; set; } = string.Empty;

        /// <summary>OTP lifetime in minutes.</summary>
        [Range(1, 60)] public int SMSExpire { get; set; } = 5;

        /// <summary>Lock duration in minutes after too many wrong attempts.</summary>
        [Range(1, 1440)] public int SMSDown { get; set; } = 10;

        /// <summary>Wrong attempts allowed before the OTP is locked.</summary>
        [Range(1, 10)] public int SMSReject { get; set; } = 3;

        [Range(1, 120)] public int TimeoutSeconds { get; set; } = 30;
    }
}
