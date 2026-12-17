using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Notification;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.Notification;
using t_life_new_claim_service_api.Services.Notification;
using t_life_new_claim_service_api.Tests.TestUtil;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace t_life_new_claim_service_api.Tests.Services.Notification
{
    public sealed class NotificationServiceTests : IDisposable
    {
        private readonly SqliteDb _sqlite = new();
        private readonly Mock<IFcmClient> _fcm = new(MockBehavior.Strict);

        public void Dispose() => _sqlite.Dispose();

        private NotificationService CreateService(ClaimServiceDbContext db, int maxBroadcastTokens = 5000) => new(
            _fcm.Object,
            new NotificationLogQuery(db),
            MsOptions.Create(new FcmOptions { MaxBroadcastTokens = maxBroadcastTokens }),
            new FakeTimeProvider(),
            NullLogger<NotificationService>.Instance);

        private static string Token(int i) => $"device-token-{i:D6}-xxxxxxxxxxxxxxxx";

        [Fact]
        public async Task SendToDevice_success_returns_message_id_and_logs()
        {
            _fcm.Setup(x => x.SendToTokenAsync(Token(1), It.Is<FcmContent>(c => c.Title == "T" && c.Data!["claim_no"] == "C1"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Ok("projects/p/messages/1"));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).SendToDeviceAsync(new SendToDeviceRequest
            {
                Token = " " + Token(1) + " ",
                Title = "T",
                Body = "B",
                Data = new() { ["claim_no"] = "C1" },
            });

            response.Success.Should().BeTrue();
            response.Code.Should().Be(ResponseCodes.Success);
            response.Data!.MessageId.Should().Be("projects/p/messages/1");

            var log = db.NotificationLogs.Single();
            log.SendType.Should().Be(NotificationSendTypes.Device);
            log.Target.Should().Be(Token(1));
            log.IsSuccess.Should().BeTrue();
            log.Data.Should().Contain("\"claim_no\":\"C1\"").And.Contain("\"notification_id\":\"" + response.Data.NotificationId + "\"");
            log.BatchId.Should().Be(response.Data.NotificationId);

            db.BroadcastNotifications.Should().BeEmpty();
            var personal = db.PersonalNotifications.Single();
            personal.NotificationId.Should().Be(response.Data.NotificationId);
            personal.Token.Should().Be(Token(1));
            personal.Status.Should().Be(NotificationStatuses.Sent);
            personal.ProviderMessageId.Should().Be("projects/p/messages/1");
            personal.Data.Should().Be("{\"claim_no\":\"C1\"}");
            personal.IsRead.Should().BeFalse();
        }

        [Fact]
        public async Task SendToDevice_stores_user_id_and_failed_status()
        {
            _fcm.Setup(x => x.SendToTokenAsync(It.IsAny<string>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Fail(FcmErrorCodes.Unregistered, "gone"));
            await using var db = _sqlite.CreateContext();

            await CreateService(db).SendToDeviceAsync(new SendToDeviceRequest { Token = Token(1), UserId = " U001 ", Title = "T", Body = "B" });

            var personal = db.PersonalNotifications.Single();
            personal.UserId.Should().Be("U001");
            personal.Status.Should().Be(NotificationStatuses.Failed);
            personal.ErrorCode.Should().Be(FcmErrorCodes.Unregistered);
        }

        [Fact]
        public async Task Rich_card_fields_are_sent_in_the_data_payload()
        {
            FcmContent? sent = null;
            _fcm.Setup(x => x.SendToTokenAsync(It.IsAny<string>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .Callback((string _, FcmContent c, CancellationToken _) => sent = c)
                .ReturnsAsync(FcmSendResult.Ok("m1"));
            await using var db = _sqlite.CreateContext();
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 7, 45, 59, TimeSpan.Zero));
            var service = new NotificationService(_fcm.Object, new NotificationLogQuery(db),
                MsOptions.Create(new FcmOptions()), time, NullLogger<NotificationService>.Instance);

            var response = await service.SendToDeviceAsync(new SendToDeviceRequest
            {
                Token = Token(1),
                Title = "แพ็กเกจประกันสุขภาพ คุ้มครบทุกวัย!",
                Body = "บรรทัดแรก\nบรรทัดที่สอง",
                ImageUrl = "https://cdn.test/banner.jpg",
                IconUrl = "https://cdn.test/icon.png",
                ClickUrl = "tlife://promotion/health-2027",
                ClickLabel = "Click",
                Reference = "888-171-2010",
                Category = "promotion",
                Data = new() { ["screen"] = "promotion_detail" },
            });

            sent!.ImageUrl.Should().Be("https://cdn.test/banner.jpg");
            sent.Data.Should().BeEquivalentTo(new Dictionary<string, string>
            {
                ["screen"] = "promotion_detail",
                ["notification_id"] = response.Data!.NotificationId.ToString(),
                ["sent_at"] = "2026-12-09T07:45:59Z",
                ["title"] = "แพ็กเกจประกันสุขภาพ คุ้มครบทุกวัย!",
                ["body"] = "บรรทัดแรก\nบรรทัดที่สอง",
                ["image_url"] = "https://cdn.test/banner.jpg",
                ["icon_url"] = "https://cdn.test/icon.png",
                ["click_url"] = "tlife://promotion/health-2027",
                ["click_label"] = "Click",
                ["reference"] = "888-171-2010",
                ["category"] = "promotion",
            });

            var log = db.NotificationLogs.Single();
            log.Data.Should().Contain("\"reference\":\"888-171-2010\"").And.NotContain("\"title\"");
        }

        [Theory]
        [InlineData(FcmErrorCodes.Unregistered, ResponseCodes.NotificationTokenInvalid)]
        [InlineData(FcmErrorCodes.InvalidArgument, ResponseCodes.NotificationTokenInvalid)]
        [InlineData(FcmErrorCodes.Unavailable, ResponseCodes.NotificationFailed)]
        [InlineData(FcmErrorCodes.NotConfigured, ResponseCodes.NotificationNotConfigured)]
        public async Task SendToDevice_failure_maps_error_code(string fcmCode, string expectedCode)
        {
            _fcm.Setup(x => x.SendToTokenAsync(It.IsAny<string>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Fail(fcmCode, "err"));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).SendToDeviceAsync(new SendToDeviceRequest { Token = Token(1), Title = "T", Body = "B" });

            response.Success.Should().BeFalse();
            response.Code.Should().Be(expectedCode);
            response.Data!.ErrorCode.Should().Be(fcmCode);
            var log = db.NotificationLogs.Single();
            log.IsSuccess.Should().BeFalse();
            log.ErrorCode.Should().Be(fcmCode);
        }

        [Fact]
        public async Task Broadcast_dedupes_splits_into_batches_of_500_and_reports_dead_tokens()
        {
            var tokens = Enumerable.Range(0, 1200).Select(Token).ToList();
            tokens.Add(Token(5));    // duplicate
            tokens.Add("  ");        // blank

            var batchSizes = new List<int>();
            _fcm.Setup(x => x.SendMulticastAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyList<string> chunk, FcmContent _, CancellationToken _) =>
                {
                    batchSizes.Add(chunk.Count);
                    return chunk.Select(t => t == Token(7)
                        ? FcmSendResult.Fail(FcmErrorCodes.Unregistered, "gone")
                        : t == Token(700) ? FcmSendResult.Fail(FcmErrorCodes.Unavailable, "busy") : FcmSendResult.Ok("m-" + t))
                        .ToList();
                });
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).BroadcastToDevicesAsync(new BroadcastToDevicesRequest { Tokens = tokens, Title = "T", Body = "B" });

            batchSizes.Should().Equal(500, 500, 200);
            response.Success.Should().BeTrue();
            response.Code.Should().Be(ResponseCodes.NotificationPartial);
            response.Data!.TotalCount.Should().Be(1200);
            response.Data.SuccessCount.Should().Be(1198);
            response.Data.FailureCount.Should().Be(2);
            response.Data.Failures.Should().ContainSingle(f => f.Token == Token(7) && f.RemoveToken);
            response.Data.Failures.Should().ContainSingle(f => f.Token == Token(700) && !f.RemoveToken);

            db.NotificationLogs.Count().Should().Be(1200);
            db.NotificationLogs.Select(x => x.BatchId).Distinct().Single().Should().Be(response.Data.BatchId);

            db.PersonalNotifications.Should().BeEmpty();
            var broadcast = db.BroadcastNotifications.Single();
            broadcast.BroadcastId.Should().Be(response.Data.BatchId);
            broadcast.BroadcastType.Should().Be(BroadcastTypes.Individual);
            broadcast.Topic.Should().BeNull();
            broadcast.TotalCount.Should().Be(1200);
            broadcast.SuccessCount.Should().Be(1198);
            broadcast.FailureCount.Should().Be(2);
            broadcast.Status.Should().Be(NotificationStatuses.Partial);
        }

        [Fact]
        public async Task Broadcast_all_failed_is_failure()
        {
            _fcm.Setup(x => x.SendMulticastAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyList<string> chunk, FcmContent _, CancellationToken _) =>
                    chunk.Select(_ => FcmSendResult.Fail(FcmErrorCodes.QuotaExceeded, "quota")).ToList());
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).BroadcastToDevicesAsync(new BroadcastToDevicesRequest { Tokens = [Token(1), Token(2)], Title = "T", Body = "B" });

            response.Success.Should().BeFalse();
            response.Code.Should().Be(ResponseCodes.NotificationFailed);
            response.Data!.FailureCount.Should().Be(2);
            db.BroadcastNotifications.Single().Status.Should().Be(NotificationStatuses.Failed);
        }

        [Fact]
        public async Task Broadcast_over_limit_or_empty_is_invalid_without_calling_fcm()
        {
            await using var db = _sqlite.CreateContext();
            var service = CreateService(db, maxBroadcastTokens: 2);

            (await service.BroadcastToDevicesAsync(new BroadcastToDevicesRequest { Tokens = [Token(1), Token(2), Token(3)], Title = "T", Body = "B" }))
                .Code.Should().Be(ResponseCodes.InvalidRequest);
            (await service.BroadcastToDevicesAsync(new BroadcastToDevicesRequest { Tokens = [" ", ""], Title = "T", Body = "B" }))
                .Code.Should().Be(ResponseCodes.InvalidRequest);

            _fcm.VerifyNoOtherCalls();
            db.NotificationLogs.Should().BeEmpty();
        }

        [Fact]
        public async Task SendToTopic_sends_to_topic_and_logs()
        {
            _fcm.Setup(x => x.SendToTopicAsync("claim-agents", It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Ok("projects/p/messages/9"));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).SendToTopicAsync(new SendToTopicRequest { Topic = "claim-agents", Title = "T", Body = "B" });

            response.Success.Should().BeTrue();
            response.Data!.MessageId.Should().Be("projects/p/messages/9");
            var log = db.NotificationLogs.Single();
            log.SendType.Should().Be(NotificationSendTypes.Topic);
            log.Target.Should().Be("claim-agents");

            db.PersonalNotifications.Should().BeEmpty();
            var broadcast = db.BroadcastNotifications.Single();
            broadcast.BroadcastId.Should().Be(response.Data.NotificationId);
            broadcast.BroadcastType.Should().Be(BroadcastTypes.Group);
            broadcast.Topic.Should().Be("claim-agents");
            broadcast.Status.Should().Be(NotificationStatuses.Sent);
            broadcast.ProviderMessageId.Should().Be("projects/p/messages/9");
        }

        [Fact]
        public async Task Rich_card_fields_are_stored_in_the_notification_row()
        {
            _fcm.Setup(x => x.SendToTopicAsync(It.IsAny<string>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Ok("m"));
            await using var db = _sqlite.CreateContext();

            await CreateService(db).SendToTopicAsync(new SendToTopicRequest
            {
                Topic = "g1",
                Title = "หัวข้อ",
                Body = "ข้อความ",
                ImageUrl = "https://cdn.test/b.jpg",
                IconUrl = "https://cdn.test/i.png",
                ClickUrl = "tlife://promo/1",
                ClickLabel = "Click",
                Reference = "888-171-2010",
                Category = "promotion",
                Priority = NotificationPriority.Normal,
            });

            var row = db.BroadcastNotifications.Single();
            row.Should().BeEquivalentTo(new
            {
                Title = "หัวข้อ",
                Body = "ข้อความ",
                ImageUrl = "https://cdn.test/b.jpg",
                IconUrl = "https://cdn.test/i.png",
                ClickUrl = "tlife://promo/1",
                ClickLabel = "Click",
                Reference = "888-171-2010",
                Category = "promotion",
                Priority = "Normal",
            });
        }

        [Fact]
        public async Task SendToTopic_invalid_argument_is_not_reported_as_bad_token()
        {
            _fcm.Setup(x => x.SendToTopicAsync(It.IsAny<string>(), It.IsAny<FcmContent>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FcmSendResult.Fail(FcmErrorCodes.InvalidArgument, "bad"));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).SendToTopicAsync(new SendToTopicRequest { Topic = "x", Title = "T", Body = "B" });

            response.Code.Should().Be(ResponseCodes.NotificationFailed);
        }

        [Fact]
        public async Task Subscribe_splits_into_batches_of_1000_and_maps_error_indexes_to_tokens()
        {
            var tokens = Enumerable.Range(0, 1500).Select(Token).ToList();
            _fcm.Setup(x => x.SubscribeToTopicAsync(It.IsAny<IReadOnlyList<string>>(), "claim-agents", It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyList<string> chunk, string _, CancellationToken _) => chunk.Count == 1000
                    ? new FcmTopicResult(999, [new FcmTopicError(3, "registration-token-not-registered")])
                    : new FcmTopicResult(chunk.Count, []));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).SubscribeToTopicAsync(new TopicSubscriptionRequest { Topic = "claim-agents", Tokens = tokens });

            _fcm.Verify(x => x.SubscribeToTopicAsync(It.IsAny<IReadOnlyList<string>>(), "claim-agents", It.IsAny<CancellationToken>()), Times.Exactly(2));
            response.Code.Should().Be(ResponseCodes.NotificationPartial);
            response.Data!.SuccessCount.Should().Be(1499);
            response.Data.Failures.Should().ContainSingle()
                .Which.Should().BeEquivalentTo(new NotificationFailure { Token = Token(3), ErrorCode = "registration-token-not-registered", RemoveToken = true });
        }

        [Fact]
        public async Task Unsubscribe_not_configured_returns_not_configured()
        {
            _fcm.Setup(x => x.UnsubscribeFromTopicAsync(It.IsAny<IReadOnlyList<string>>(), "g1", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new FcmTopicResult(0, [new FcmTopicError(0, FcmErrorCodes.NotConfigured)]));
            await using var db = _sqlite.CreateContext();

            var response = await CreateService(db).UnsubscribeFromTopicAsync(new TopicSubscriptionRequest { Topic = "g1", Tokens = [Token(1)] });

            response.Success.Should().BeFalse();
            response.Code.Should().Be(ResponseCodes.NotificationNotConfigured);
        }
    }
}
