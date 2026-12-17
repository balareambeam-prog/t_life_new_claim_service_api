namespace t_life_new_claim_service_api.Models.Sms
{
    public static class SmsMessageTypes
    {
        public const string General = "GENERAL";
        public const string Otp = "OTP";
    }

    /// <param name="To">Normalized mobile number.</param>
    /// <param name="Message">Text sent to the provider.</param>
    /// <param name="LogMessage">Text written to SmsLogs (OTP code masked).</param>
    /// <param name="MessageType">See <see cref="SmsMessageTypes"/>.</param>
    /// <param name="OtpId">Related SendOtp row, if any.</param>
    public sealed record SmsSendCommand(string To, string Message, string LogMessage, string MessageType, Guid? OtpId = null);

    /// <param name="ErrorCode">Provider STATUS (e.g. 504), HTTP_{status}, or NETWORK_ERROR; null on success.</param>
    /// <param name="ErrorMessage">Description of <paramref name="ErrorCode"/>; null on success.</param>
    public sealed record SmsSendResult(
        bool IsSuccess,
        string? ProviderStatus,
        string? ProviderMessageId,
        string? ErrorCode = null,
        string? ErrorMessage = null);
}
