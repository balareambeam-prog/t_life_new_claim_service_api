using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Sms;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Sms;
using t_life_new_claim_service_api.Util;

namespace t_life_new_claim_service_api.Services.Sms
{
    public class MessageOtpService : IMessageOtpService
    {
        private const string OtpPlaceholder = "$(otp)";
        private const string RefPlaceholder = "$(ref)";
        private const string ExpPlaceholder = "$(exp)";
        private const string NamePlaceholder = "$(name)";
        private const int OtpLength = 6;
        private const int RefLength = 4;
        private const string RefChars = "abcdefghijklmnopqrstuvwxyz0123456789";

        private readonly IMessageOtpQuery _messageOtpQuery;
        private readonly ISmsGatewayService _smsGateway;
        private readonly SmsOptions _sms;
        private readonly byte[] _otpKey;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<MessageOtpService> _logger;

        public MessageOtpService(
            IMessageOtpQuery messageOtpQuery,
            ISmsGatewayService smsGateway,
            IOptions<SmsOptions> smsOptions,
            IOptions<MessageOtpKeyOptions> otpKeyOptions,
            TimeProvider timeProvider,
            ILogger<MessageOtpService> logger)
        {
            _messageOtpQuery = messageOtpQuery;
            _smsGateway = smsGateway;
            _sms = smsOptions.Value;
            _otpKey = Encoding.UTF8.GetBytes(otpKeyOptions.Value.ClientSecret);
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public async Task<Response<string>> SendMessageAsync(SmsMessageRequest request, CancellationToken cancellationToken = default)
        {
            var to = Masking.NormalizeMobile(request.To);
            var message = !string.IsNullOrWhiteSpace(request.Message)
                ? request.Message
                : _sms.SMSMessage.Replace(NamePlaceholder, request.Name ?? string.Empty);

            var result = await _smsGateway.SendAsync(
                new SmsSendCommand(to, message, message, SmsMessageTypes.General), cancellationToken);

            if (!result.IsSuccess)
                return Fail<string>(ResponseCodes.SmsFailed, WithError("Send Message not Success.", result));

            return new Response<string> { Success = true, Code = ResponseCodes.Success, Data = message, Message = "Send Message Success." };
        }

        public async Task<Response<MessageOtpResponse>> SendMessageOtpAsync(MessageRequest request, CancellationToken cancellationToken = default)
        {
            var now = UtcNow();
            var to = Masking.NormalizeMobile(request.To);

            var locked = await _messageOtpQuery.GetActiveLockAsync(to, now, cancellationToken);
            if (locked is not null)
            {
                _logger.LogWarning("OTP request for {Mobile} blocked until {LockedUntil:o}", Masking.MaskMobile(to), locked.LockedUntil);
                return new Response<MessageOtpResponse>
                {
                    Success = false,
                    Code = ResponseCodes.OtpLimit,
                    Message = "OTP requests too frequent. Try again later.",
                    Data = new MessageOtpResponse { MessageId = Guid.Empty, ExpiresDate = FormatUtc(locked.LockedUntil!.Value), IsLimit = true },
                };
            }

            var template = string.IsNullOrWhiteSpace(request.Message) ? _sms.SMSMessageOtp : request.Message;
            if (!template.Contains(OtpPlaceholder, StringComparison.Ordinal))
                return Fail<MessageOtpResponse>(ResponseCodes.InvalidRequest, $"Message must contain {OtpPlaceholder}.");

            var otpId = Guid.CreateVersion7();
            var otpCode = RandomNumberGenerator.GetString("0123456789", OtpLength);
            var otpRef = template.Contains(RefPlaceholder, StringComparison.Ordinal) ? RandomNumberGenerator.GetString(RefChars, RefLength) : null;
            var expires = now.AddMinutes(_sms.SMSExpire);

            string Render(string code) => template
                .Replace(OtpPlaceholder, code)
                .Replace(RefPlaceholder, otpRef ?? string.Empty)
                .Replace(ExpPlaceholder, _sms.SMSExpire.ToString(CultureInfo.InvariantCulture));

            await _messageOtpQuery.RevokeActiveAsync(to, now, cancellationToken);

            var otp = new SendOtp
            {
                OtpId = otpId,
                OtpTo = to,
                OtpCodeHash = HashOtp(otpId, otpCode),
                RefCode = otpRef,
                OtpType = request.OtpType,
                Channel = "Phone",
                UserId = request.UserId,
                CreateBy = "System",
                CreatedDate = now,
                ExpiresDate = expires,
            };
            await _messageOtpQuery.AddAsync(otp, cancellationToken);

            var sent = await _smsGateway.SendAsync(
                new SmsSendCommand(to, Render(otpCode), Render(new string('*', OtpLength)), SmsMessageTypes.Otp, otpId),
                cancellationToken);

            if (!sent.IsSuccess)
            {
                // The code never reached the user: make sure it can never be verified.
                otp.IsUsed = true;
                otp.UpdateDate = now;
                await _messageOtpQuery.UpdateAsync(otp, CancellationToken.None);
                return Fail<MessageOtpResponse>(ResponseCodes.SmsFailed, WithError("Send Otp not Success.", sent));
            }

            return new Response<MessageOtpResponse>
            {
                Success = true,
                Code = ResponseCodes.Success,
                Message = "Send Otp Success.",
                Data = new MessageOtpResponse { MessageId = otpId, Ref = otpRef, ExpiresDate = FormatUtc(expires) },
            };
        }

        public async Task<Response<string>> VerifyOtpAsync(MessageOtpRequest request, CancellationToken cancellationToken = default)
        {
            var response = await VerifyCoreAsync(request, cancellationToken);
            response.Checksum = GenerateChecksum(request.MessageId, request.Ref, request.Otp, response.Success);
            return response;
        }

        private async Task<Response<string>> VerifyCoreAsync(MessageOtpRequest request, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(request.MessageId, out var otpId))
                return Fail<string>(ResponseCodes.OtpInvalid, "Invalid message id.", string.Empty);

            if (string.IsNullOrEmpty(request.Otp))
                return Fail<string>(ResponseCodes.OtpInvalid, "Invalid OTP.", string.Empty);

            var otp = await _messageOtpQuery.GetByIdAsync(otpId, cancellationToken);
            if (otp is null || (IsValidGuid(request.UserId) && otp.UserId.HasValue && otp.UserId != request.UserId))
                return Fail<string>(ResponseCodes.OtpInvalid, "Your otp is invalid.", string.Empty);

            var now = UtcNow();

            if (otp.LockedUntil > now)
                return Fail<string>(ResponseCodes.OtpLimit, "Exceeding the limit", FormatUtc(otp.LockedUntil.Value));

            if (otp.IsUsed)
                return Fail<string>(ResponseCodes.OtpInvalid, "Your otp is invalid.", string.Empty);

            if (now > otp.ExpiresDate)
                return Fail<string>(ResponseCodes.OtpExpired, "Your otp is expired.", string.Empty);

            if (!string.IsNullOrEmpty(otp.RefCode) && !string.Equals(otp.RefCode, request.Ref, StringComparison.OrdinalIgnoreCase))
                return Fail<string>(ResponseCodes.OtpInvalid, "Your ref is invalid.", string.Empty);

            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(HashOtp(otpId, request.Otp)),
                    Encoding.ASCII.GetBytes(otp.OtpCodeHash)))
            {
                otp.Attempts++;
                otp.UpdateDate = now;
                var reachedLimit = otp.Attempts >= _sms.SMSReject;
                if (reachedLimit)
                {
                    otp.IsUsed = true;
                    otp.LockedUntil = now.AddMinutes(_sms.SMSDown);
                    _logger.LogWarning("OTP {OtpId} locked after {Attempts} wrong attempts", otpId, otp.Attempts);
                }
                await _messageOtpQuery.UpdateAsync(otp, cancellationToken);

                return reachedLimit
                    ? Fail<string>(ResponseCodes.OtpLimit, "Exceeding the limit", FormatUtc(otp.LockedUntil!.Value))
                    : Fail<string>(ResponseCodes.OtpInvalid, "Your otp is invalid.", string.Empty);
            }

            otp.IsUsed = true;
            otp.IsVerify = true;
            otp.UpdateDate = now;
            if (!await _messageOtpQuery.UpdateAsync(otp, cancellationToken))
            {
                // Lost the race with a parallel request on the same OTP.
                return Fail<string>(ResponseCodes.OtpInvalid, "Your otp is invalid.", string.Empty);
            }

            _logger.LogInformation("OTP {OtpId} verified", otpId);
            return new Response<string> { Success = true, Code = ResponseCodes.Success, Message = "Your Verify Otp Success.", Data = string.Empty };
        }

        private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;

        private static bool IsValidGuid(Guid? guid) => guid.HasValue && guid.Value != Guid.Empty;

        private static string FormatUtc(DateTime utc)
            => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture);

        private static Response<T> Fail<T>(string code, string message, T? data = default)
            => new() { Success = false, Code = code, Message = message, Data = data };

        /// <summary>"Send Otp not Success. [504] Insufficient Balance (...)".</summary>
        private static string WithError(string message, SmsSendResult result)
            => result.ErrorCode is null ? message : $"{message} [{result.ErrorCode}] {result.ErrorMessage}";

        /// <summary>The OTP id is part of the input so equal codes never produce equal hashes.</summary>
        internal string HashOtp(Guid otpId, string otpCode)
            => Convert.ToHexStringLower(HMACSHA256.HashData(_otpKey, Encoding.UTF8.GetBytes($"{otpId:N}:{otpCode}")));

        /// <summary>Same format as t_life_new_web_site_api so callers can verify it the same way.</summary>
        internal string GenerateChecksum(string? messageId, string? refNumber, string? otp, bool? status)
        {
            var preHash = $"{messageId}{refNumber}{otp}{status.ToString()?.ToLowerInvariant()}";
            return Convert.ToHexStringLower(HMACSHA256.HashData(_otpKey, Encoding.UTF8.GetBytes(preHash)));
        }
    }
}
