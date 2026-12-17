namespace t_life_new_claim_service_api.Models.Domain
{
    public static class ResponseCodes
    {
        public const string Success = "00";
        public const string Failed = "04";
        public const string InvalidRequest = "INVALID_REQUEST";
        public const string SmsFailed = "SMS_FAILED";
        public const string OtpInvalid = "OTP_INVALID";
        public const string OtpExpired = "OTP_EXPIRED";
        public const string OtpLimit = "OTP_LIMIT";
        public const string NotificationFailed = "NOTIFY_FAILED";
        public const string NotificationPartial = "NOTIFY_PARTIAL";
        public const string NotificationTokenInvalid = "NOTIFY_TOKEN_INVALID";
        public const string NotificationNotConfigured = "NOTIFY_NOT_CONFIGURED";
    }
}
