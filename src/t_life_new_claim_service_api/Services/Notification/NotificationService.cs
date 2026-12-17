using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Options;
using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Notification;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Notification;
using t_life_new_claim_service_api.Util;

namespace t_life_new_claim_service_api.Services.Notification
{
    /// <summary>
    /// Push notifications through FCM:
    /// one device (token), broadcast to a list of devices (split into batches of 500), and a group (FCM topic).
    /// Every message sent is written to NotificationLogs (one row per token for a broadcast).
    /// </summary>
    public class NotificationService(
        IFcmClient fcmClient,
        INotificationLogQuery notificationLogQuery,
        IOptions<FcmOptions> options,
        TimeProvider timeProvider,
        ILogger<NotificationService> logger) : INotificationService
    {
        private const int MaxLogDataLength = 4000;
        private readonly FcmOptions _options = options.Value;

        public async Task<Response<NotificationSendResponse>> SendToDeviceAsync(SendToDeviceRequest request, CancellationToken cancellationToken = default)
        {
            var token = request.Token!.Trim();
            var notificationId = Guid.CreateVersion7();
            var content = ToContent(request, notificationId);
            logger.LogInformation("Sending notification {NotificationId} to device {Token}", notificationId, Masking.MaskToken(token));

            var stopwatch = Stopwatch.StartNew();
            var result = await fcmClient.SendToTokenAsync(token, content, cancellationToken);
            stopwatch.Stop();

            var personal = FillContent(new PersonalNotification
            {
                NotificationId = notificationId,
                UserId = string.IsNullOrWhiteSpace(request.UserId) ? null : request.UserId.Trim(),
                Token = token,
                ProviderMessageId = result.MessageId,
                ErrorCode = result.ErrorCode,
            }, request, result.IsSuccess ? NotificationStatuses.Sent : NotificationStatuses.Failed);

            var log = CreateLog(notificationId, NotificationSendTypes.Device, token, content, result, stopwatch.ElapsedMilliseconds);
            await SaveAsync(() => notificationLogQuery.AddPersonalAsync(personal, log, CancellationToken.None), "PersonalNotification " + notificationId);
            LogResult(result, "device " + Masking.MaskToken(token));

            return ToSendResponse(result, notificationId, isTokenTarget: true);
        }

        public async Task<Response<NotificationSendResponse>> SendToTopicAsync(SendToTopicRequest request, CancellationToken cancellationToken = default)
        {
            var topic = request.Topic!;
            var notificationId = Guid.CreateVersion7();
            var content = ToContent(request, notificationId);
            logger.LogInformation("Sending notification {NotificationId} to topic {Topic}", notificationId, topic);

            var stopwatch = Stopwatch.StartNew();
            var result = await fcmClient.SendToTopicAsync(topic, content, cancellationToken);
            stopwatch.Stop();

            var broadcast = FillContent(new BroadcastNotification
            {
                BroadcastId = notificationId,
                BroadcastType = BroadcastTypes.Group,
                Topic = topic,
                SuccessCount = result.IsSuccess ? 1 : 0,
                FailureCount = result.IsSuccess ? 0 : 1,
                ProviderMessageId = result.MessageId,
                ErrorCode = result.ErrorCode,
            }, request, result.IsSuccess ? NotificationStatuses.Sent : NotificationStatuses.Failed);

            var log = CreateLog(notificationId, NotificationSendTypes.Topic, topic, content, result, stopwatch.ElapsedMilliseconds);
            await SaveAsync(() => notificationLogQuery.AddBroadcastAsync(broadcast, [log], CancellationToken.None), "BroadcastNotification " + notificationId);
            LogResult(result, "topic " + topic);

            return ToSendResponse(result, notificationId, isTokenTarget: false);
        }

        public async Task<Response<BroadcastResponse>> BroadcastToDevicesAsync(BroadcastToDevicesRequest request, CancellationToken cancellationToken = default)
        {
            var tokens = CleanTokens(request.Tokens);
            if (tokens.Count == 0)
                return Invalid<BroadcastResponse>("tokens must contain at least one token.");
            if (tokens.Count > _options.MaxBroadcastTokens)
                return Invalid<BroadcastResponse>($"tokens has {tokens.Count} tokens; the limit is {_options.MaxBroadcastTokens}.");

            var batchId = Guid.CreateVersion7();
            var content = ToContent(request, batchId);
            var data = new BroadcastResponse { BatchId = batchId, TotalCount = tokens.Count };
            var logs = new List<NotificationLog>(tokens.Count);
            var notConfigured = 0;

            logger.LogInformation("Broadcasting notification to {Count} devices. Batch {BatchId}", tokens.Count, batchId);

            foreach (var chunk in tokens.Chunk(IFcmClient.MaxMulticastTokens))
            {
                var stopwatch = Stopwatch.StartNew();
                var results = await fcmClient.SendMulticastAsync(chunk, content, cancellationToken);
                stopwatch.Stop();

                for (var i = 0; i < chunk.Length; i++)
                {
                    var result = i < results.Count ? results[i] : FcmSendResult.Fail(FcmErrorCodes.Unknown, "No result returned for this token.");
                    logs.Add(CreateLog(batchId, NotificationSendTypes.Broadcast, chunk[i], content, result, stopwatch.ElapsedMilliseconds));

                    if (result.IsSuccess)
                    {
                        data.SuccessCount++;
                        continue;
                    }

                    if (result.ErrorCode == FcmErrorCodes.NotConfigured) notConfigured++;
                    data.Failures.Add(new NotificationFailure
                    {
                        Token = chunk[i],
                        ErrorCode = result.ErrorCode,
                        RemoveToken = FcmErrorCodes.IsDeadToken(result.ErrorCode),
                    });
                }
            }

            data.FailureCount = data.Failures.Count;

            var broadcast = FillContent(new BroadcastNotification
            {
                BroadcastId = batchId,
                BroadcastType = BroadcastTypes.Individual,
                TotalCount = data.TotalCount,
                SuccessCount = data.SuccessCount,
                FailureCount = data.FailureCount,
            }, request, data.FailureCount == 0 ? NotificationStatuses.Sent
                : data.SuccessCount > 0 ? NotificationStatuses.Partial : NotificationStatuses.Failed);

            await SaveAsync(() => notificationLogQuery.AddBroadcastAsync(broadcast, logs, CancellationToken.None), "BroadcastNotification " + batchId);

            logger.LogInformation("Broadcast {BatchId} done: {SuccessCount}/{TotalCount} sent, {FailureCount} failed",
                batchId, data.SuccessCount, data.TotalCount, data.FailureCount);

            return BatchResponse(data, data.SuccessCount, data.FailureCount, notConfigured == data.TotalCount);
        }

        public Task<Response<TopicSubscriptionResponse>> SubscribeToTopicAsync(TopicSubscriptionRequest request, CancellationToken cancellationToken = default)
            => ManageTopicAsync(request, subscribe: true, cancellationToken);

        public Task<Response<TopicSubscriptionResponse>> UnsubscribeFromTopicAsync(TopicSubscriptionRequest request, CancellationToken cancellationToken = default)
            => ManageTopicAsync(request, subscribe: false, cancellationToken);

        private async Task<Response<TopicSubscriptionResponse>> ManageTopicAsync(TopicSubscriptionRequest request, bool subscribe, CancellationToken cancellationToken)
        {
            var topic = request.Topic!;
            var tokens = CleanTokens(request.Tokens);
            if (tokens.Count == 0)
                return Invalid<TopicSubscriptionResponse>("tokens must contain at least one token.");
            if (tokens.Count > _options.MaxBroadcastTokens)
                return Invalid<TopicSubscriptionResponse>($"tokens has {tokens.Count} tokens; the limit is {_options.MaxBroadcastTokens}.");

            var operation = subscribe ? "Subscribe" : "Unsubscribe";
            var data = new TopicSubscriptionResponse { Topic = topic, TotalCount = tokens.Count };
            var notConfigured = 0;

            foreach (var chunk in tokens.Chunk(IFcmClient.MaxTopicTokens))
            {
                var result = subscribe
                    ? await fcmClient.SubscribeToTopicAsync(chunk, topic, cancellationToken)
                    : await fcmClient.UnsubscribeFromTopicAsync(chunk, topic, cancellationToken);

                data.SuccessCount += result.SuccessCount;
                foreach (var error in result.Errors)
                {
                    if (error.Reason == FcmErrorCodes.NotConfigured) notConfigured++;
                    data.Failures.Add(new NotificationFailure
                    {
                        Token = error.Index >= 0 && error.Index < chunk.Length ? chunk[error.Index] : string.Empty,
                        ErrorCode = error.Reason,
                        RemoveToken = FcmErrorCodes.IsDeadToken(error.Reason),
                    });
                }
            }

            data.FailureCount = data.Failures.Count;
            logger.LogInformation("{Operation} topic {Topic}: {SuccessCount}/{TotalCount} ok, {FailureCount} failed",
                operation, topic, data.SuccessCount, data.TotalCount, data.FailureCount);

            return BatchResponse(data, data.SuccessCount, data.FailureCount, notConfigured == data.TotalCount);
        }

        private static List<string> CleanTokens(IEnumerable<string>? tokens)
            => (tokens ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

        /// <summary>
        /// The notification block carries title/body/image for the system tray. The data payload repeats them with
        /// icon, link, reference, category, id and time, so the app can render the in-app card (Android passes only
        /// data to the app when the user taps a tray notification).
        /// </summary>
        private FcmContent ToContent(NotificationContent request, Guid notificationId)
        {
            var data = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, value) in request.Data ?? [])
                data[key] = value ?? string.Empty;

            data[NotificationDataKeys.NotificationId] = notificationId.ToString();
            data[NotificationDataKeys.SentAt] = timeProvider.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
            data[NotificationDataKeys.Title] = request.Title!;
            data[NotificationDataKeys.Body] = request.Body!;
            AddIfSet(data, NotificationDataKeys.ImageUrl, request.ImageUrl);
            AddIfSet(data, NotificationDataKeys.IconUrl, request.IconUrl);
            AddIfSet(data, NotificationDataKeys.ClickUrl, request.ClickUrl);
            AddIfSet(data, NotificationDataKeys.ClickLabel, request.ClickLabel);
            AddIfSet(data, NotificationDataKeys.Reference, request.Reference);
            AddIfSet(data, NotificationDataKeys.Category, request.Category);

            return new FcmContent(
                request.Title!,
                request.Body!,
                string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl.Trim(),
                data,
                request.Priority,
                string.IsNullOrWhiteSpace(request.AndroidChannelId) ? null : request.AndroidChannelId,
                request.Badge,
                string.IsNullOrWhiteSpace(request.IconUrl) ? null : request.IconUrl.Trim(),
                string.IsNullOrWhiteSpace(request.ClickUrl) ? null : request.ClickUrl.Trim());

            static void AddIfSet(Dictionary<string, string> data, string key, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    data[key] = value.Trim();
            }
        }

        private static readonly JsonSerializerOptions LogJsonOptions = new()
        {
            // Keep Thai readable in the log column instead of \uXXXX (which also triples its length).
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private NotificationLog CreateLog(Guid batchId, string sendType, string target, FcmContent content, FcmSendResult result, long durationMs)
        {
            // Title and body have their own columns; log the rest of the data payload.
            var logData = content.Data?
                .Where(x => x.Key is not (NotificationDataKeys.Title or NotificationDataKeys.Body))
                .ToDictionary(x => x.Key, x => x.Value);
            var data = logData is { Count: > 0 } ? JsonSerializer.Serialize(logData, LogJsonOptions) : null;
            return new NotificationLog
            {
                NotificationLogId = Guid.CreateVersion7(),
                TraceId = Masking.CurrentTraceId(),
                BatchId = batchId,
                SendType = sendType,
                Target = target,
                Title = content.Title,
                Body = content.Body,
                Data = data is { Length: > MaxLogDataLength } ? data[..MaxLogDataLength] : data,
                IsSuccess = result.IsSuccess,
                ProviderMessageId = result.MessageId,
                ErrorCode = result.ErrorCode,
                ErrorMessage = result.ErrorMessage is { Length: > 2000 } m ? m[..2000] : result.ErrorMessage,
                DurationMs = durationMs,
                CreatedDate = timeProvider.GetUtcNow().UtcDateTime,
            };
        }

        /// <summary>
        /// Saves after the send. Callers pass CancellationToken.None: the messages have already gone out, so their rows
        /// must be kept even if the client disconnects. A DB failure is logged, not returned: the send itself succeeded.
        /// </summary>
        private async Task SaveAsync(Func<Task> save, string what)
        {
            try
            {
                await save();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Cannot save {What}", what);
            }
        }

        /// <summary>Copies the card content of the request into a PersonalNotification / BroadcastNotification row.</summary>
        private T FillContent<T>(T entity, NotificationContent request, string status) where T : NotificationContentBase
        {
            static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

            var data = request.Data is { Count: > 0 } ? JsonSerializer.Serialize(request.Data, LogJsonOptions) : null;

            entity.Title = request.Title!;
            entity.Body = request.Body!;
            entity.ImageUrl = Clean(request.ImageUrl);
            entity.IconUrl = Clean(request.IconUrl);
            entity.ClickUrl = Clean(request.ClickUrl);
            entity.ClickLabel = Clean(request.ClickLabel);
            entity.Reference = Clean(request.Reference);
            entity.Category = Clean(request.Category);
            entity.Data = data is { Length: > MaxLogDataLength } ? data[..MaxLogDataLength] : data;
            entity.Priority = request.Priority.ToString();
            entity.Status = status;
            entity.TraceId = Masking.CurrentTraceId();
            entity.CreatedDate = timeProvider.GetUtcNow().UtcDateTime;
            return entity;
        }

        private void LogResult(FcmSendResult result, string target)
        {
            if (result.IsSuccess)
                logger.LogInformation("Notification to {Target} sent. MessageId {MessageId}", target, result.MessageId);
            else
                logger.LogWarning("Notification to {Target} failed: {ErrorCode} {ErrorMessage}", target, result.ErrorCode, result.ErrorMessage);
        }

        private static Response<NotificationSendResponse> ToSendResponse(FcmSendResult result, Guid notificationId, bool isTokenTarget)
        {
            var data = new NotificationSendResponse { NotificationId = notificationId, MessageId = result.MessageId, ErrorCode = result.ErrorCode };
            if (result.IsSuccess)
                return new Response<NotificationSendResponse> { Success = true, Code = ResponseCodes.Success, Message = "Sent.", Data = data };

            var (code, message) = result.ErrorCode switch
            {
                FcmErrorCodes.NotConfigured => (ResponseCodes.NotificationNotConfigured, "FCM is not configured."),
                _ when isTokenTarget && FcmErrorCodes.IsDeadToken(result.ErrorCode) =>
                    (ResponseCodes.NotificationTokenInvalid, "The device token is no longer valid; delete it."),
                FcmErrorCodes.InvalidArgument when isTokenTarget =>
                    (ResponseCodes.NotificationTokenInvalid, "The device token or message was rejected by FCM."),
                _ => (ResponseCodes.NotificationFailed, "FCM did not accept the message."),
            };
            return new Response<NotificationSendResponse> { Success = false, Code = code, Message = message, Data = data };
        }

        private static Response<T> BatchResponse<T>(T data, int successCount, int failureCount, bool allNotConfigured)
        {
            if (failureCount == 0)
                return new Response<T> { Success = true, Code = ResponseCodes.Success, Message = "Done.", Data = data };

            if (successCount > 0)
                return new Response<T> { Success = true, Code = ResponseCodes.NotificationPartial, Message = $"{failureCount} token(s) failed; see failures.", Data = data };

            return allNotConfigured
                ? new Response<T> { Success = false, Code = ResponseCodes.NotificationNotConfigured, Message = "FCM is not configured.", Data = data }
                : new Response<T> { Success = false, Code = ResponseCodes.NotificationFailed, Message = "All tokens failed; see failures.", Data = data };
        }

        private static Response<T> Invalid<T>(string message)
            => new() { Success = false, Code = ResponseCodes.InvalidRequest, Message = message };
    }
}
