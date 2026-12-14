using FluentAssertions;
using t_life_new_claim_service_api.Models.Sms;

namespace t_life_new_claim_service_api.Tests.Models
{
    public class SmsApiResponseTests
    {
        [Fact]
        public void Parses_provider_lines()
        {
            var r = SmsApiResponse.Parse("STATUS=0\r\nMESSAGE_ID=m=1\nTASK_ID=9\nEND=OK\n");
            r.Status.Should().Be("0");
            r.MessageId.Should().Be("m=1");
            r.TaskId.Should().Be("9");
            r.End.Should().Be("OK");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        public void Unexpected_body_has_no_status(string? body)
            => SmsApiResponse.Parse(body).Status.Should().BeNull();
    }
}
