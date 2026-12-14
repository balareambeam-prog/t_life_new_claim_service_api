using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using RichardSzalay.MockHttp;
using t_life_new_claim_service_api.Models.Sms;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Sms;
using t_life_new_claim_service_api.Services.Sms;
using t_life_new_claim_service_api.Tests.TestUtil;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace t_life_new_claim_service_api.Tests.Services.Sms
{
    public sealed class SmsGatewayServiceTests : IDisposable
    {
        private readonly SqliteDb _sqlite = new();
        private readonly MockHttpMessageHandler _http = new();

        public void Dispose() => _sqlite.Dispose();

        private SmsGatewayService CreateService(t_life_new_claim_service_api.Data.ClaimServiceDbContext db) => new(
            _http.ToHttpClient(),
            MsOptions.Create(new SmsOptions { SMSUser = "user@acc", SMSPass = "p&ss", SMSUrl = "https://sms.test/SendMessage" }),
            new SmsLogQuery(db),
            new FakeTimeProvider(),
            NullLogger<SmsGatewayService>.Instance);

        [Fact]
        public async Task Accepted_message_is_url_encoded_and_logged()
        {
            _http.Expect(HttpMethod.Post, "https://sms.test/SendMessage")
                .WithExactQueryString(new Dictionary<string, string>
                {
                    ["ACCOUNT"] = "user@acc",
                    ["PASSWORD"] = "p&ss",
                    ["MOBILE"] = "0812345678",
                    ["MESSAGE"] = "รหัส 123456 & more",
                })
                .Respond("text/plain", "STATUS=0\nMESSAGE_ID=abc\nTASK_ID=t1\nEND=OK");

            await using var db = _sqlite.CreateContext();
            var otpId = Guid.NewGuid();
            var result = await CreateService(db).SendAsync(
                new SmsSendCommand("0812345678", "รหัส 123456 & more", "รหัส ****** & more", SmsMessageTypes.Otp, otpId));

            result.IsSuccess.Should().BeTrue();
            result.ProviderMessageId.Should().Be("abc");
            _http.VerifyNoOutstandingExpectation();

            var log = db.SmsLogs.Single();
            log.IsSuccess.Should().BeTrue();
            log.Message.Should().Be("รหัส ****** & more", "the OTP code must not be stored");
            log.OtpId.Should().Be(otpId);
            log.ProviderTaskId.Should().Be("t1");
            log.HttpStatusCode.Should().Be(200);
        }

        [Fact]
        public async Task Provider_status_not_zero_is_a_failure()
        {
            _http.When("https://sms.test/*").Respond("text/plain", "STATUS=104\nEND=OK");
            await using var db = _sqlite.CreateContext();

            var result = await CreateService(db).SendAsync(new SmsSendCommand("0812345678", "m", "m", SmsMessageTypes.General));

            result.IsSuccess.Should().BeFalse();
            db.SmsLogs.Single().ErrorMessage.Should().Be("Provider STATUS=104");
        }

        [Fact]
        public async Task Http_error_and_network_failure_are_failures_and_logged()
        {
            _http.When("https://sms.test/*").Respond(HttpStatusCode.ServiceUnavailable);
            await using var db = _sqlite.CreateContext();
            (await CreateService(db).SendAsync(new SmsSendCommand("0812345678", "m", "m", SmsMessageTypes.General)))
                .IsSuccess.Should().BeFalse();

            _http.Clear();
            _http.When("https://sms.test/*").Throw(new HttpRequestException("boom"));
            (await CreateService(db).SendAsync(new SmsSendCommand("0812345678", "m", "m", SmsMessageTypes.General)))
                .IsSuccess.Should().BeFalse();

            db.SmsLogs.Select(x => x.HttpStatusCode).Should().BeEquivalentTo(new int?[] { 503, null });
        }
    }
}
