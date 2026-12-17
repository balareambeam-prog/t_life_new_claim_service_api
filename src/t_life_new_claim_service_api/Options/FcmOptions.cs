using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Options
{
    /// <summary>
    /// Bound from the "Fcm" section. Credentials come from (first one set wins):
    /// <see cref="CredentialJson"/> (service account JSON, as a secret), <see cref="CredentialFile"/> (path),
    /// otherwise Google Application Default Credentials.
    /// </summary>
    public sealed class FcmOptions
    {
        public const string SectionName = "Fcm";

        /// <summary>Firebase project id. Optional when the service account JSON contains it.</summary>
        public string? ProjectId { get; set; }

        /// <summary>Service account JSON content. Keep it in user-secrets / Key Vault, never in appsettings.</summary>
        public string? CredentialJson { get; set; }

        /// <summary>Path to a service account JSON file.</summary>
        public string? CredentialFile { get; set; }

        /// <summary>Validate messages with FCM without delivering them (for testing).</summary>
        public bool DryRun { get; set; }

        /// <summary>Most tokens accepted by one broadcast request (split into FCM batches of 500).</summary>
        [Range(1, 100_000)] public int MaxBroadcastTokens { get; set; } = 5000;

        /// <summary>Android notification channel used when the request does not give one.</summary>
        public string? DefaultAndroidChannelId { get; set; }
    }
}
