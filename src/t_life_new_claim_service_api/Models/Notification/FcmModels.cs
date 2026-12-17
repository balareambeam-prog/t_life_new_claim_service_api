namespace t_life_new_claim_service_api.Models.Notification
{
    public static class NotificationSendTypes
    {
        public const string Device = "DEVICE";
        public const string Broadcast = "BROADCAST";
        public const string Topic = "TOPIC";
    }

    /// <summary>BroadcastNotifications.BroadcastType.</summary>
    public static class BroadcastTypes
    {
        /// <summary>Sent to a list of people (device tokens).</summary>
        public const string Individual = "INDIVIDUAL";

        /// <summary>Sent to a group (FCM topic).</summary>
        public const string Group = "GROUP";
    }

    /// <summary>PersonalNotifications.Status / BroadcastNotifications.Status.</summary>
    public static class NotificationStatuses
    {
        public const string Sent = "SENT";
        public const string Partial = "PARTIAL";
        public const string Failed = "FAILED";
    }

    /// <summary>FCM error codes (MessagingErrorCode / topic management reasons) used by this service.</summary>
    public static class FcmErrorCodes
    {
        public const string Unregistered = "UNREGISTERED";
        public const string InvalidArgument = "INVALID_ARGUMENT";
        public const string SenderIdMismatch = "SENDER_ID_MISMATCH";
        public const string QuotaExceeded = "QUOTA_EXCEEDED";
        public const string Unavailable = "UNAVAILABLE";
        public const string Internal = "INTERNAL";
        public const string ThirdPartyAuthError = "THIRD_PARTY_AUTH_ERROR";
        public const string NotConfigured = "NOT_CONFIGURED";
        public const string Unknown = "UNKNOWN";

        /// <summary>The token will never work again: the caller should delete it.</summary>
        public static bool IsDeadToken(string? code)
            => code is Unregistered or SenderIdMismatch
            || string.Equals(code, "registration-token-not-registered", StringComparison.OrdinalIgnoreCase)
            || string.Equals(code, "invalid-registration-token", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Provider-independent message given to <c>IFcmClient</c>.</summary>
    public sealed record FcmContent(
        string Title,
        string Body,
        string? ImageUrl,
        IReadOnlyDictionary<string, string>? Data,
        NotificationPriority Priority,
        string? AndroidChannelId,
        int? Badge,
        string? IconUrl = null,
        string? ClickUrl = null);

    public sealed record FcmSendResult(bool IsSuccess, string? MessageId, string? ErrorCode, string? ErrorMessage)
    {
        public static FcmSendResult Ok(string? messageId) => new(true, messageId, null, null);
        public static FcmSendResult Fail(string? errorCode, string? errorMessage) => new(false, null, errorCode ?? FcmErrorCodes.Unknown, errorMessage);
    }

    /// <summary>Result of a topic (un)subscribe call. <see cref="Errors"/> index into the token list sent.</summary>
    public sealed record FcmTopicResult(int SuccessCount, IReadOnlyList<FcmTopicError> Errors);

    public sealed record FcmTopicError(int Index, string? Reason);
}
