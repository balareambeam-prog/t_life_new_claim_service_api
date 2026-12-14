namespace t_life_new_claim_service_api.Options
{
    public sealed class ApiLoggingOptions
    {
        public const string SectionName = "ApiLogging";

        public bool Enabled { get; set; } = true;

        /// <summary>Request/response bodies longer than this are truncated before saving.</summary>
        public int MaxBodyLength { get; set; } = 32_000;

        /// <summary>Path prefixes that are not written to ApiLogs.</summary>
        public string[] ExcludePaths { get; set; } = ["/swagger", "/health"];

        /// <summary>JSON property names whose values are masked in stored bodies.</summary>
        public string[] MaskedFields { get; set; } = ["otp", "password"];
    }
}
