namespace t_life_new_claim_service_api.Security
{
    public static class AuthPolicies
    {
        /// <summary>Caller must hold one of Authorization:AllowedRoles (any authenticated caller if empty).</summary>
        public const string ClaimService = "ClaimService";
    }

    public static class RateLimitPolicies
    {
        public const string Sms = "sms";
        public const string Notification = "notification";
    }
}
