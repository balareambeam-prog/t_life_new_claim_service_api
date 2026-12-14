using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Options
{
    /// <summary>HMAC key used to hash stored OTP codes and sign verify responses (Checksum).</summary>
    public sealed class MessageOtpKeyOptions
    {
        public const string SectionName = "MessageOtpKey";

        [Required, MinLength(16)] public string ClientSecret { get; set; } = string.Empty;
    }
}
