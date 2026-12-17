using System.ComponentModel.DataAnnotations;
using System.Text;

namespace t_life_new_claim_service_api.Models.Notification
{
    public enum NotificationPriority
    {
        Normal,
        High,
    }

    /// <summary>
    /// What the device shows, plus what the app needs to render a rich in-app card
    /// (icon, title, body, "Click" link, large image, reference chip, time).
    /// Everything except <see cref="Data"/> is also sent in the data payload, see <see cref="NotificationDataKeys"/>.
    /// </summary>
    public class NotificationContent : IValidatableObject
    {
        /// <summary>
        /// FCM rejects messages whose notification + data exceed 4096 bytes.
        /// Thai text is 3 bytes per character in UTF-8, and title/body are sent twice (notification and data).
        /// </summary>
        internal const int MaxPayloadBytes = 4000;

        /// <summary>Allowance for the keys and values the service adds itself (notification_id, sent_at, key names).</summary>
        internal const int SystemPayloadBytes = 250;

        private static readonly string[] FcmReservedDataKeys = ["from", "notification", "message_type"];
        private static readonly string[] BlockedUrlSchemes = ["http", "javascript", "data", "file", "vbscript"];

        [Required, StringLength(200)]
        public string? Title { get; set; }

        /// <summary>Message text. Line breaks (\n) are kept.</summary>
        [Required, StringLength(1000)]
        public string? Body { get; set; }

        /// <summary>Optional large HTTPS image (banner) shown in the notification and the in-app card.</summary>
        [Url, StringLength(1000)]
        public string? ImageUrl { get; set; }

        /// <summary>Optional small HTTPS icon shown at the top of the in-app card.</summary>
        [Url, StringLength(1000)]
        public string? IconUrl { get; set; }

        /// <summary>Link opened by the "Click" button / tapping the notification: https URL or app deep link (tlife://claim/123).</summary>
        [StringLength(1000)]
        public string? ClickUrl { get; set; }

        /// <summary>Text of the link button, e.g. "Click", "ดูรายละเอียด". The app uses its own default when empty.</summary>
        [StringLength(30)]
        public string? ClickLabel { get; set; }

        /// <summary>Reference shown as a chip under the card, e.g. policy no. or claim no.</summary>
        [StringLength(50)]
        public string? Reference { get; set; }

        /// <summary>Optional category the app can use for the icon, filter or tab, e.g. promotion, claim, policy.</summary>
        [StringLength(30), RegularExpression("^[a-z0-9_-]+$", ErrorMessage = "category: lowercase letters, digits, _ and - only.")]
        public string? Category { get; set; }

        /// <summary>Optional extra key/value data for the app (e.g. claim_no, screen).</summary>
        public Dictionary<string, string>? Data { get; set; }

        public NotificationPriority Priority { get; set; } = NotificationPriority.High;

        /// <summary>Android notification channel. Falls back to Fcm:DefaultAndroidChannelId.</summary>
        [StringLength(100)]
        public string? AndroidChannelId { get; set; }

        /// <summary>iOS badge number.</summary>
        [Range(0, 9999)]
        public int? Badge { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (ImageUrl is not null && !IsHttps(ImageUrl))
                yield return new ValidationResult("image_url must be an https URL.", [nameof(ImageUrl)]);

            if (IconUrl is not null && !IsHttps(IconUrl))
                yield return new ValidationResult("icon_url must be an https URL.", [nameof(IconUrl)]);

            if (!string.IsNullOrWhiteSpace(ClickUrl) && !IsAllowedLink(ClickUrl))
                yield return new ValidationResult("click_url must be an https URL or an app deep link such as tlife://claim/123.", [nameof(ClickUrl)]);

            foreach (var key in Data?.Keys ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(key)
                    || FcmReservedDataKeys.Contains(key, StringComparer.OrdinalIgnoreCase)
                    || key.StartsWith("google", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("gcm", StringComparison.OrdinalIgnoreCase))
                {
                    yield return new ValidationResult($"Data key '{key}' is empty or reserved by FCM.", [nameof(Data)]);
                }
                else if (NotificationDataKeys.All.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    yield return new ValidationResult($"Data key '{key}' is set by the service; use the field of the same name instead.", [nameof(Data)]);
                }
            }

            var size = EstimatePayloadBytes();
            if (size > MaxPayloadBytes)
            {
                yield return new ValidationResult(
                    $"The message is about {size} bytes; FCM allows {MaxPayloadBytes}. Shorten body/title or data (Thai text is 3 bytes per character).",
                    [nameof(Body)]);
            }
        }

        /// <summary>Approximate FCM payload size: title/body twice (notification + data), the other fields, user data and system keys.</summary>
        internal int EstimatePayloadBytes()
        {
            static int B(string? s) => string.IsNullOrEmpty(s) ? 0 : Encoding.UTF8.GetByteCount(s);

            return 2 * (B(Title) + B(Body) + B(ImageUrl))
                + B(IconUrl) + B(ClickUrl) + B(ClickLabel) + B(Reference) + B(Category)
                + (Data?.Sum(x => B(x.Key) + B(x.Value)) ?? 0)
                + SystemPayloadBytes;
        }

        private static bool IsHttps(string url)
            => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        private static bool IsAllowedLink(string url)
            => Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && !BlockedUrlSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase)
               && url.Contains("://", StringComparison.Ordinal);
    }

    /// <summary>
    /// Keys the service puts in the FCM data payload so the app can render the in-app card
    /// even when the notification was tapped from the system tray (where Android passes only data).
    /// </summary>
    public static class NotificationDataKeys
    {
        public const string NotificationId = "notification_id";
        public const string SentAt = "sent_at";
        public const string Title = "title";
        public const string Body = "body";
        public const string ImageUrl = "image_url";
        public const string IconUrl = "icon_url";
        public const string ClickUrl = "click_url";
        public const string ClickLabel = "click_label";
        public const string Reference = "reference";
        public const string Category = "category";

        public static readonly string[] All =
            [NotificationId, SentAt, Title, Body, ImageUrl, IconUrl, ClickUrl, ClickLabel, Reference, Category];
    }

    /// <summary>Send to one device.</summary>
    public class SendToDeviceRequest : NotificationContent
    {
        /// <summary>FCM registration token of the device.</summary>
        [Required, StringLength(4096, MinimumLength = 20)]
        public string? Token { get; set; }

        /// <summary>Recipient's user id, stored in PersonalNotifications (optional).</summary>
        [StringLength(100)]
        public string? UserId { get; set; }
    }

    /// <summary>Send the same notification to many devices (one message per token).</summary>
    public class BroadcastToDevicesRequest : NotificationContent
    {
        /// <summary>FCM registration tokens. Duplicates and blanks are ignored.</summary>
        [Required, MinLength(1)]
        public List<string>? Tokens { get; set; }
    }

    /// <summary>Send to every device subscribed to a topic (group).</summary>
    public class SendToTopicRequest : NotificationContent
    {
        /// <summary>Topic name, e.g. claim-agents. Letters, digits and - _ . ~ % only.</summary>
        [Required, RegularExpression(NotificationTopics.Pattern, ErrorMessage = NotificationTopics.ErrorMessage)]
        public string? Topic { get; set; }
    }

    /// <summary>Add devices to, or remove devices from, a topic (group).</summary>
    public class TopicSubscriptionRequest
    {
        [Required, RegularExpression(NotificationTopics.Pattern, ErrorMessage = NotificationTopics.ErrorMessage)]
        public string? Topic { get; set; }

        /// <summary>FCM registration tokens. Duplicates and blanks are ignored.</summary>
        [Required, MinLength(1)]
        public List<string>? Tokens { get; set; }
    }

    public static class NotificationTopics
    {
        /// <summary>FCM topic name rule (without the /topics/ prefix).</summary>
        public const string Pattern = @"^[a-zA-Z0-9\-_.~%]{1,900}$";
        public const string ErrorMessage = "Invalid topic. Use letters, digits and - _ . ~ % (max 900).";
    }
}
