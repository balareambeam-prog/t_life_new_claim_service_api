using System.Diagnostics;
using Microsoft.Extensions.Options;
using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Models.Sms;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Sms;
using t_life_new_claim_service_api.Util;

namespace t_life_new_claim_service_api.Services.Sms
{
    /// <summary>
    /// sc4msg provider: POST {SMSUrl}?ACCOUNT=..&amp;PASSWORD=..&amp;MOBILE=..&amp;MESSAGE=..
    /// The response body is KEY=VALUE lines; STATUS=0 means accepted, other values: see <see cref="SmsProviderErrors"/>.
    /// </summary>
    public class SmsGatewayService(
        HttpClient httpClient,
        IOptions<SmsOptions> options,
        ISmsLogQuery smsLogQuery,
        TimeProvider timeProvider,
        ILogger<SmsGatewayService> logger) : ISmsGatewayService
    {
        private readonly SmsOptions _options = options.Value;

        public async Task<SmsSendResult> SendAsync(SmsSendCommand command, CancellationToken cancellationToken = default)
        {
            var log = new SmsLog
            {
                SmsLogId = Guid.CreateVersion7(),
                TraceId = Masking.CurrentTraceId(),
                MessageType = command.MessageType,
                OtpId = command.OtpId,
                MobileNo = command.To,
                Message = command.LogMessage,
                CreatedDate = timeProvider.GetUtcNow().UtcDateTime,
            };

            var maskedTo = Masking.MaskMobile(command.To);
            logger.LogInformation("Sending {MessageType} SMS to {Mobile}", command.MessageType, maskedTo);

            var stopwatch = Stopwatch.StartNew();
            SmsSendResult result;
            try
            {
                // Credentials are in the URL, so the URL itself is never logged.
                var uri = $"{_options.SMSUrl}?ACCOUNT={Uri.EscapeDataString(_options.SMSUser)}" +
                          $"&PASSWORD={Uri.EscapeDataString(_options.SMSPass)}" +
                          $"&MOBILE={Uri.EscapeDataString(command.To)}" +
                          $"&MESSAGE={Uri.EscapeDataString(command.Message)}";

                using var response = await httpClient.PostAsync(uri, content: null, cancellationToken);
                log.HttpStatusCode = (int)response.StatusCode;

                if (!response.IsSuccessStatusCode)
                {
                    var httpStatus = (int)response.StatusCode;
                    log.ErrorMessage = $"HTTP_{httpStatus}: Provider returned HTTP {httpStatus} (provider ตอบกลับ HTTP {httpStatus})";
                    logger.LogError("SMS provider returned HTTP {StatusCode} for {Mobile}", httpStatus, maskedTo);
                    result = new SmsSendResult(false, null, null, $"HTTP_{httpStatus}", $"Provider returned HTTP {httpStatus}");
                }
                else
                {
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    var parsed = SmsApiResponse.Parse(body);
                    log.ProviderStatus = parsed.Status;
                    log.ProviderMessageId = parsed.MessageId;
                    log.ProviderTaskId = parsed.TaskId;

                    var accepted = parsed.Status == SmsProviderErrors.Success;
                    if (accepted)
                    {
                        logger.LogInformation("SMS to {Mobile} accepted. MessageId {ProviderMessageId}", maskedTo, parsed.MessageId);
                        result = new SmsSendResult(true, parsed.Status, parsed.MessageId);
                    }
                    else
                    {
                        var description = SmsProviderErrors.Describe(parsed.Status);
                        log.ErrorMessage = SmsProviderErrors.Format(parsed.Status);

                        // Account/config problems (wrong password, no credit, ...) break every SMS: log as Error so alerts fire.
                        logger.Log(
                            SmsProviderErrors.IsAccountProblem(parsed.Status) ? LogLevel.Error : LogLevel.Warning,
                            "SMS to {Mobile} rejected by provider. STATUS={Status} {StatusDescription}",
                            maskedTo, parsed.Status, description);

                        result = new SmsSendResult(false, parsed.Status, parsed.MessageId, parsed.Status ?? "NO_STATUS", description);
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                var code = ex is TaskCanceledException ? "TIMEOUT" : "NETWORK_ERROR";
                var description = ex is TaskCanceledException
                    ? "Provider did not respond in time (provider ไม่ตอบกลับภายในเวลาที่กำหนด)"
                    : "Cannot connect to provider (เชื่อมต่อ provider ไม่ได้)";
                log.ErrorMessage = $"{code}: {description} - {ex.GetType().Name}: {ex.Message}";
                logger.LogError(ex, "SMS to {Mobile} failed. {ErrorCode}", maskedTo, code);
                result = new SmsSendResult(false, null, null, code, description);
            }

            stopwatch.Stop();
            log.DurationMs = stopwatch.ElapsedMilliseconds;
            log.IsSuccess = result.IsSuccess;

            try
            {
                // Not tied to the request token: the SMS has already gone out, so its log row must be kept.
                await smsLogQuery.AddAsync(log, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Cannot save SmsLog {SmsLogId}", log.SmsLogId);
            }

            return result;
        }
    }
}
