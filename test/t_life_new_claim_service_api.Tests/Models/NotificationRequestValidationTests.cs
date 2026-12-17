using System.ComponentModel.DataAnnotations;
using FluentAssertions;
using t_life_new_claim_service_api.Models.Notification;

namespace t_life_new_claim_service_api.Tests.Models
{
    public class NotificationRequestValidationTests
    {
        private static List<ValidationResult> Validate(object model)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
            return results;
        }

        [Fact]
        public void Valid_topic_request_passes()
            => Validate(new SendToTopicRequest { Topic = "claim-agents_TH.1", Title = "T", Body = "B", Data = new() { ["claim_no"] = "C1" } })
                .Should().BeEmpty();

        [Theory]
        [InlineData("has space")]
        [InlineData("/topics/x")]
        [InlineData("ไทย")]
        public void Invalid_topic_is_rejected(string topic)
            => Validate(new SendToTopicRequest { Topic = topic, Title = "T", Body = "B" })
                .Should().Contain(r => r.MemberNames.Contains(nameof(SendToTopicRequest.Topic)));

        [Theory]
        [InlineData("from")]
        [InlineData("google.sent_time")]
        [InlineData("gcm.x")]
        public void Reserved_data_keys_are_rejected(string key)
            => Validate(new SendToDeviceRequest { Token = new string('t', 30), Title = "T", Body = "B", Data = new() { [key] = "v" } })
                .Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.Data)));

        [Fact]
        public void Oversized_data_and_http_image_are_rejected()
        {
            var results = Validate(new SendToDeviceRequest
            {
                Token = new string('t', 30),
                Title = "T",
                Body = "B",
                ImageUrl = "http://example.com/a.png",
                Data = new() { ["big"] = new string('x', NotificationContent.MaxPayloadBytes) },
            });

            results.Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.Body)) && r.ErrorMessage!.Contains("FCM allows"));
            results.Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.ImageUrl)));
        }

        [Fact]
        public void Rich_card_like_the_promotion_example_passes()
            => Validate(new SendToDeviceRequest
            {
                Token = new string('t', 30),
                Title = "แพ็กเกจ PLAY ALL คุ้มครบทุกกีฬา!",
                Body = "Enjoy Bundesliga, Thai League, NBA & more!\n3BB Fibre3 customer with Internet No. 8881712010\n" +
                       "Subscribe PLAY ALL,Special offer at THB199/month (Excl.VAT) or THB1,999/year (Excl.VAT).\n" +
                       "Offer:1 Dec2026-31 Jan2027.Stream on1device.\nLimit 1 offer/number.",
                ImageUrl = "https://cdn.test/banner.jpg",
                IconUrl = "https://cdn.test/icon.png",
                ClickUrl = "https://www.test/promotion",
                ClickLabel = "Click",
                Reference = "888-171-2010",
                Category = "promotion",
            }).Should().BeEmpty();

        [Theory]
        [InlineData("http://example.com/x")]
        [InlineData("javascript:alert(1)")]
        [InlineData("not a url")]
        [InlineData("data:text/html,x")]
        public void Unsafe_click_url_is_rejected(string url)
            => Validate(new SendToDeviceRequest { Token = new string('t', 30), Title = "T", Body = "B", ClickUrl = url })
                .Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.ClickUrl)));

        [Theory]
        [InlineData("https://www.tlife.co.th/promo")]
        [InlineData("tlife://claim/CL-001")]
        public void Https_and_deep_link_click_url_pass(string url)
            => Validate(new SendToDeviceRequest { Token = new string('t', 30), Title = "T", Body = "B", ClickUrl = url })
                .Should().BeEmpty();

        [Fact]
        public void Long_thai_body_over_the_fcm_limit_is_rejected()
            => Validate(new SendToDeviceRequest { Token = new string('t', 30), Title = "T", Body = new string('ก', 1000) })
                .Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.Body)));

        [Theory]
        [InlineData("title")]
        [InlineData("click_url")]
        [InlineData("notification_id")]
        public void Data_keys_set_by_the_service_are_rejected(string key)
            => Validate(new SendToDeviceRequest { Token = new string('t', 30), Title = "T", Body = "B", Data = new() { [key] = "v" } })
                .Should().Contain(r => r.MemberNames.Contains(nameof(NotificationContent.Data)));

        [Fact]
        public void Broadcast_requires_tokens()
            => Validate(new BroadcastToDevicesRequest { Tokens = [], Title = "T", Body = "B" })
                .Should().Contain(r => r.MemberNames.Contains(nameof(BroadcastToDevicesRequest.Tokens)));
    }
}
