using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using t_life_new_claim_service_api.Models.Notification;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Services.Notification;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace t_life_new_claim_service_api.Tests.Services.Notification
{
    public class FcmClientTests
    {
        private static readonly FcmContent Content = new("T", "B", null, null, NotificationPriority.High, null, null);

        [Theory]
        [InlineData("Unregistered", "UNREGISTERED")]
        [InlineData("SenderIdMismatch", "SENDER_ID_MISMATCH")]
        [InlineData("ThirdPartyAuthError", "THIRD_PARTY_AUTH_ERROR")]
        [InlineData("InvalidArgument", "INVALID_ARGUMENT")]
        public void ToUpperSnake_matches_fcm_error_names(string name, string expected)
            => FcmClient.ToUpperSnake(name).Should().Be(expected);

        [Fact]
        public async Task Bad_credentials_fail_with_not_configured_without_leaking_the_json()
        {
            var client = new FcmClient(
                MsOptions.Create(new FcmOptions { CredentialJson = "{ \"private_key\": \"SECRET-KEY\" " }),
                NullLogger<FcmClient>.Instance);

            var single = await client.SendToTokenAsync("token-xxxxxxxxxxxxxxxxxxxx", Content);
            single.IsSuccess.Should().BeFalse();
            single.ErrorCode.Should().Be(FcmErrorCodes.NotConfigured);
            single.ErrorMessage.Should().NotContain("SECRET-KEY");

            var multi = await client.SendMulticastAsync(["a", "b"], Content);
            multi.Should().HaveCount(2).And.OnlyContain(r => r.ErrorCode == FcmErrorCodes.NotConfigured);

            var topic = await client.SubscribeToTopicAsync(["a", "b"], "g1");
            topic.SuccessCount.Should().Be(0);
            topic.Errors.Select(e => e.Index).Should().Equal(0, 1);
        }
    }
}
