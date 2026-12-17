using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Sms;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Sms;
using t_life_new_claim_service_api.Services.Sms;
using t_life_new_claim_service_api.Tests.TestUtil;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace t_life_new_claim_service_api.Tests.Services.Sms
{
    public sealed class MessageOtpServiceTests : IDisposable
    {
        private const string Phone = "0812345678";

        private readonly SqliteDb _sqlite = new();
        private readonly ClaimServiceDbContext _db;
        private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero));
        private readonly Mock<ISmsGatewayService> _gateway = new();
        private readonly List<SmsSendCommand> _sent = [];
        private readonly SmsOptions _smsOptions = new()
        {
            SMSUser = "u", SMSPass = "p", SMSUrl = "https://sms.test/send",
            SMSMessageOtp = "OTP $(otp) REF $(ref) within $(exp) min",
            SMSMessage = "Hello $(name)",
            SMSExpire = 5, SMSDown = 10, SMSReject = 3,
        };
        private readonly MessageOtpService _service;

        public MessageOtpServiceTests()
        {
            _db = _sqlite.CreateContext();
            GatewayReturns(true);
            _service = new MessageOtpService(
                new MessageOtpQuery(_db),
                _gateway.Object,
                MsOptions.Create(_smsOptions),
                MsOptions.Create(new MessageOtpKeyOptions { ClientSecret = "unit-test-secret-key-123" }),
                _time,
                NullLogger<MessageOtpService>.Instance);
        }

        public void Dispose()
        {
            _db.Dispose();
            _sqlite.Dispose();
        }

        private void GatewayReturns(bool success)
        {
            _gateway.Reset();
            _gateway.Setup(g => g.SendAsync(It.IsAny<SmsSendCommand>(), It.IsAny<CancellationToken>()))
                .Callback<SmsSendCommand, CancellationToken>((c, _) => _sent.Add(c))
                .ReturnsAsync(success
                    ? new SmsSendResult(true, "0", "m1")
                    : new SmsSendResult(false, "504", null, "504", SmsProviderErrors.Describe("504")));
        }

        private string LastOtpCode() => Regex.Match(_sent[^1].Message, @"OTP (\d{6})").Groups[1].Value;

        private async Task<MessageOtpResponse> SendOtp(string to = Phone)
        {
            var result = await _service.SendMessageOtpAsync(new MessageRequest { To = to });
            result.Success.Should().BeTrue();
            return result.Data!;
        }

        private Task<Response<string>> Verify(MessageOtpResponse otp, string code)
            => _service.VerifyOtpAsync(new MessageOtpRequest { MessageId = otp.MessageId.ToString(), Ref = otp.Ref, Otp = code });

        [Fact]
        public async Task SendMessageOtp_sends_sms_and_stores_only_a_hash()
        {
            var data = await SendOtp("081-234-5678");

            data.MessageId.Should().NotBeEmpty();
            data.Ref.Should().MatchRegex("^[a-z0-9]{4}$");
            data.ExpiresDate.Should().Be("2026-12-14T08:05:00.0000000Z");

            var sms = _sent.Should().ContainSingle().Subject;
            sms.To.Should().Be(Phone, "spaces and dashes are removed");
            sms.Message.Should().MatchRegex(@"^OTP \d{6} REF [a-z0-9]{4} within 5 min$");
            sms.LogMessage.Should().Be($"OTP ****** REF {data.Ref} within 5 min");
            sms.OtpId.Should().Be(data.MessageId);

            var row = _db.SendOtps.Single();
            row.OtpCodeHash.Should().HaveLength(64).And.NotContain(LastOtpCode());
        }

        [Fact]
        public async Task Verify_with_correct_code_succeeds_once()
        {
            var otp = await SendOtp();
            var code = LastOtpCode();

            var first = await Verify(otp, code);
            first.Success.Should().BeTrue();
            first.Checksum.Should().HaveLength(64);

            var second = await Verify(otp, code);
            second.Success.Should().BeFalse("an OTP can be used only once");
            second.Code.Should().Be(ResponseCodes.OtpInvalid);
        }

        [Fact]
        public async Task Verify_after_expiry_fails()
        {
            var otp = await SendOtp();
            _time.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromSeconds(1)));

            var result = await Verify(otp, LastOtpCode());

            result.Success.Should().BeFalse();
            result.Code.Should().Be(ResponseCodes.OtpExpired);
        }

        [Fact]
        public async Task Verify_with_wrong_ref_fails()
        {
            var otp = await SendOtp();
            var result = await _service.VerifyOtpAsync(new MessageOtpRequest { MessageId = otp.MessageId.ToString(), Ref = "zzzz", Otp = LastOtpCode() });
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task Three_wrong_codes_lock_the_number_for_SMSDown_minutes()
        {
            var otp = await SendOtp();
            var code = LastOtpCode();
            var wrong = code == "000000" ? "111111" : "000000";

            (await Verify(otp, wrong)).Code.Should().Be(ResponseCodes.OtpInvalid);
            (await Verify(otp, wrong)).Code.Should().Be(ResponseCodes.OtpInvalid);
            var third = await Verify(otp, wrong);
            third.Code.Should().Be(ResponseCodes.OtpLimit);
            third.Data.Should().Be("2026-12-14T08:10:00.0000000Z");

            (await Verify(otp, code)).Success.Should().BeFalse("the OTP is dead once locked");

            var blocked = await _service.SendMessageOtpAsync(new MessageRequest { To = Phone });
            blocked.Success.Should().BeFalse();
            blocked.Code.Should().Be(ResponseCodes.OtpLimit);
            blocked.Data!.IsLimit.Should().BeTrue();
            _sent.Should().HaveCount(1, "no SMS is sent while locked");

            _time.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));
            (await _service.SendMessageOtpAsync(new MessageRequest { To = Phone })).Success.Should().BeTrue();
        }

        [Fact]
        public async Task New_otp_revokes_the_previous_one()
        {
            var first = await SendOtp();
            var firstCode = LastOtpCode();
            await SendOtp();

            (await Verify(first, firstCode)).Success.Should().BeFalse();
        }

        [Fact]
        public async Task Failed_sms_returns_SMS_FAILED_and_otp_cannot_be_used()
        {
            GatewayReturns(false);

            var result = await _service.SendMessageOtpAsync(new MessageRequest { To = Phone });

            result.Success.Should().BeFalse();
            result.Code.Should().Be(ResponseCodes.SmsFailed);
            result.Message.Should().Be("Send Otp not Success. [504] Insufficient Balance (เครดิตที่มีอยู่ไม่พอส่ง หรือเครดิตหมดอายุการใช้งาน)");
            _db.ChangeTracker.Clear();
            _db.SendOtps.Single().IsUsed.Should().BeTrue();
        }

        [Fact]
        public async Task Custom_message_without_otp_placeholder_is_rejected()
        {
            var result = await _service.SendMessageOtpAsync(new MessageRequest { To = Phone, Message = "no placeholder" });

            result.Code.Should().Be(ResponseCodes.InvalidRequest);
            _sent.Should().BeEmpty();
        }

        [Fact]
        public async Task SendMessage_uses_template_and_reports_provider_failure()
        {
            var ok = await _service.SendMessageAsync(new SmsMessageRequest { To = Phone, Name = "Somchai" });
            ok.Success.Should().BeTrue();
            ok.Data.Should().Be("Hello Somchai");

            GatewayReturns(false);
            var failed = await _service.SendMessageAsync(new SmsMessageRequest { To = Phone, Name = "Somchai" });
            failed.Success.Should().BeFalse();
            failed.Code.Should().Be(ResponseCodes.SmsFailed);
            failed.Message.Should().StartWith("Send Message not Success. [504] Insufficient Balance");
        }

        [Fact]
        public void Checksum_matches_web_site_api_format()
        {
            // HMAC-SHA256("unit-test-secret-key-123", "id" + "ref" + "123456" + "true")
            var expected = Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData(
                "unit-test-secret-key-123"u8.ToArray(), "idref123456true"u8.ToArray()));

            _service.GenerateChecksum("id", "ref", "123456", true).Should().Be(expected);
        }
    }
}
