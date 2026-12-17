using System.Text;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Options;
using t_life_new_claim_service_api.Models.Notification;
using FcmNotification = FirebaseAdmin.Messaging.Notification;
using FcmOptions = t_life_new_claim_service_api.Options.FcmOptions;
using NotificationPriority = t_life_new_claim_service_api.Models.Notification.NotificationPriority;

// Message.Token / MulticastMessage.Tokens are marked obsolete in FirebaseAdmin 3.7 in favour of FIDs, but the
// mobile apps still register FCM registration tokens, which FCM still accepts. Move to Fid/Fids when the apps do.
#pragma warning disable CS0618

namespace t_life_new_claim_service_api.Services.Notification
{
    /// <summary>
    /// Singleton. The Firebase app is created on first use, so the API still starts when FCM is not configured
    /// (sends then fail with NOT_CONFIGURED). A failed initialization is retried on the next call.
    /// </summary>
    public sealed class FcmClient(IOptions<FcmOptions> options, ILogger<FcmClient> logger) : IFcmClient
    {
        private const string AppName = "t_life_new_claim_service_api";

        private readonly FcmOptions _options = options.Value;
        private readonly Lock _initLock = new();
        private FirebaseMessaging? _messaging;

        public Task<FcmSendResult> SendToTokenAsync(string token, FcmContent content, CancellationToken cancellationToken = default)
            => SendAsync(BuildMessage(content, token: token), cancellationToken);

        public Task<FcmSendResult> SendToTopicAsync(string topic, FcmContent content, CancellationToken cancellationToken = default)
            => SendAsync(BuildMessage(content, topic: topic), cancellationToken);

        public async Task<IReadOnlyList<FcmSendResult>> SendMulticastAsync(IReadOnlyList<string> tokens, FcmContent content, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tokens.Count, IFcmClient.MaxMulticastTokens);
            if (tokens.Count == 0) return [];

            try
            {
                var message = new MulticastMessage
                {
                    Tokens = tokens,
                    Notification = BuildNotification(content),
                    Data = content.Data,
                    Android = BuildAndroid(content),
                    Apns = BuildApns(content),
                    Webpush = BuildWebpush(content),
                };

                var batch = await GetMessaging().SendEachForMulticastAsync(message, _options.DryRun, cancellationToken);
                return batch.Responses
                    .Select(r => r.IsSuccess ? FcmSendResult.Ok(r.MessageId) : ToFailure(r.Exception))
                    .ToList();
            }
            catch (Exception ex) when (IsProviderError(ex, cancellationToken))
            {
                var failure = ToFailure(ex);
                logger.LogError(ex, "FCM multicast of {Count} tokens failed: {ErrorCode}", tokens.Count, failure.ErrorCode);
                return Enumerable.Repeat(failure, tokens.Count).ToList();
            }
        }

        public Task<FcmTopicResult> SubscribeToTopicAsync(IReadOnlyList<string> tokens, string topic, CancellationToken cancellationToken = default)
            => ManageTopicAsync(tokens, topic, subscribe: true, cancellationToken);

        public Task<FcmTopicResult> UnsubscribeFromTopicAsync(IReadOnlyList<string> tokens, string topic, CancellationToken cancellationToken = default)
            => ManageTopicAsync(tokens, topic, subscribe: false, cancellationToken);

        private async Task<FcmSendResult> SendAsync(Message message, CancellationToken cancellationToken)
        {
            try
            {
                var messageId = await GetMessaging().SendAsync(message, _options.DryRun, cancellationToken);
                return FcmSendResult.Ok(messageId);
            }
            catch (Exception ex) when (IsProviderError(ex, cancellationToken))
            {
                return ToFailure(ex);
            }
        }

        private async Task<FcmTopicResult> ManageTopicAsync(IReadOnlyList<string> tokens, string topic, bool subscribe, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tokens.Count, IFcmClient.MaxTopicTokens);
            if (tokens.Count == 0) return new FcmTopicResult(0, []);

            try
            {
                var messaging = GetMessaging();
                var response = subscribe
                    ? await messaging.SubscribeToTopicAsync(tokens, topic, cancellationToken)
                    : await messaging.UnsubscribeFromTopicAsync(tokens, topic, cancellationToken);

                var errors = (response.Errors ?? []).Select(e => new FcmTopicError(e.Index, e.Reason)).ToList();
                return new FcmTopicResult(response.SuccessCount, errors);
            }
            catch (Exception ex) when (IsProviderError(ex, cancellationToken))
            {
                var failure = ToFailure(ex);
                logger.LogError(ex, "FCM {Operation} of {Count} tokens to topic {Topic} failed: {ErrorCode}",
                    subscribe ? "subscribe" : "unsubscribe", tokens.Count, topic, failure.ErrorCode);
                return new FcmTopicResult(0, tokens.Select((_, i) => new FcmTopicError(i, failure.ErrorCode)).ToList());
            }
        }

        private FirebaseMessaging GetMessaging()
        {
            if (_messaging is not null) return _messaging;

            lock (_initLock)
            {
                if (_messaging is not null) return _messaging;

                var app = FirebaseApp.GetInstance(AppName) ?? FirebaseApp.Create(new AppOptions
                {
                    Credential = LoadCredential(),
                    ProjectId = string.IsNullOrWhiteSpace(_options.ProjectId) ? null : _options.ProjectId,
                }, AppName);

                logger.LogInformation("Firebase app initialized (project {ProjectId}, dry run {DryRun})", app.Options.ProjectId, _options.DryRun);
                return _messaging = FirebaseMessaging.GetMessaging(app);
            }
        }

        private GoogleCredential LoadCredential()
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_options.CredentialJson))
                    return CredentialFactory.FromJson<ServiceAccountCredential>(_options.CredentialJson).ToGoogleCredential();

                if (!string.IsNullOrWhiteSpace(_options.CredentialFile))
                    return CredentialFactory.FromFile<ServiceAccountCredential>(_options.CredentialFile).ToGoogleCredential();

                return GoogleCredential.GetApplicationDefault();
            }
            catch (Exception ex) when (ex is not FcmNotConfiguredException)
            {
                // Never include the exception message of a JSON parse: it may quote the private key.
                throw new FcmNotConfiguredException($"FCM credentials could not be loaded ({ex.GetType().Name}). Set Fcm:CredentialJson or Fcm:CredentialFile.");
            }
        }

        private Message BuildMessage(FcmContent content, string? token = null, string? topic = null) => new()
        {
            Token = token,
            Topic = topic,
            Notification = BuildNotification(content),
            Data = content.Data,
            Android = BuildAndroid(content),
            Apns = BuildApns(content),
            Webpush = BuildWebpush(content),
        };

        /// <summary>Browsers (Chrome etc.): icon, large image, and the page opened when the notification is clicked.</summary>
        private static WebpushConfig BuildWebpush(FcmContent content) => new()
        {
            Headers = new Dictionary<string, string>
            {
                ["Urgency"] = content.Priority == NotificationPriority.High ? "high" : "normal",
            },
            Notification = new WebpushNotification
            {
                Title = content.Title,
                Body = content.Body,
                Icon = content.IconUrl,
                Image = content.ImageUrl,
            },
            // FCM accepts only an https link here; deep links are left to the app (data.click_url).
            FcmOptions = content.ClickUrl is not null && content.ClickUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? new WebpushFcmOptions { Link = content.ClickUrl }
                : null,
        };

        private static FcmNotification BuildNotification(FcmContent content) => new()
        {
            Title = content.Title,
            Body = content.Body,
            ImageUrl = content.ImageUrl,
        };

        private AndroidConfig BuildAndroid(FcmContent content) => new()
        {
            Priority = content.Priority == NotificationPriority.High ? Priority.High : Priority.Normal,
            Notification = new AndroidNotification
            {
                ChannelId = content.AndroidChannelId ?? _options.DefaultAndroidChannelId,
                Sound = "default",
            },
        };

        private static ApnsConfig BuildApns(FcmContent content) => new()
        {
            Headers = new Dictionary<string, string>
            {
                ["apns-priority"] = content.Priority == NotificationPriority.High ? "10" : "5",
            },
            Aps = new Aps
            {
                Badge = content.Badge,
                Sound = "default",
                MutableContent = content.ImageUrl is not null,
            },
        };

        private static bool IsProviderError(Exception ex, CancellationToken cancellationToken)
            => ex is FirebaseException or FcmNotConfiguredException or HttpRequestException or ArgumentException
            || (ex is TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested);

        private static FcmSendResult ToFailure(Exception? ex) => ex switch
        {
            FirebaseMessagingException { MessagingErrorCode: { } code } => FcmSendResult.Fail(ToUpperSnake(code.ToString()), ex.Message),
            FirebaseException fe => FcmSendResult.Fail(ToUpperSnake(fe.ErrorCode.ToString()), fe.Message),
            FcmNotConfiguredException => FcmSendResult.Fail(FcmErrorCodes.NotConfigured, ex.Message),
            ArgumentException => FcmSendResult.Fail(FcmErrorCodes.InvalidArgument, ex.Message),
            OperationCanceledException => FcmSendResult.Fail(FcmErrorCodes.Unavailable, "FCM request timed out."),
            null => FcmSendResult.Fail(FcmErrorCodes.Unknown, null),
            _ => FcmSendResult.Fail(FcmErrorCodes.Unavailable, ex.GetType().Name + ": " + ex.Message),
        };

        /// <summary>SenderIdMismatch -> SENDER_ID_MISMATCH.</summary>
        internal static string ToUpperSnake(string name)
        {
            var sb = new StringBuilder(name.Length + 8);
            for (var i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
                    sb.Append('_');
                sb.Append(char.ToUpperInvariant(name[i]));
            }
            return sb.ToString();
        }
    }

    public sealed class FcmNotConfiguredException(string message) : Exception(message);
}
