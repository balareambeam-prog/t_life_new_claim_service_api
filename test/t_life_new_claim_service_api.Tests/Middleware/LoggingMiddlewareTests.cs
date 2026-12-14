using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Middleware;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Services.ApiLogs;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace t_life_new_claim_service_api.Tests.Middleware
{
    public class LoggingMiddlewareTests
    {
        private readonly ApiLogQueue _queue = new();

        private LoggingMiddleware Create(RequestDelegate next) => new(
            next, _queue, new FakeTimeProvider(), MsOptions.Create(new ApiLoggingOptions()), NullLogger<LoggingMiddleware>.Instance);

        private static DefaultHttpContext Request(string path, string body)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = "POST";
            context.Request.Path = path;
            context.Request.ContentType = "application/json";
            context.Request.Headers.Authorization = "Bearer secret-token";
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
            context.Response.Body = new MemoryStream();
            return context;
        }

        [Fact]
        public async Task Logs_request_and_response_with_secrets_masked()
        {
            var context = Request("/api/Sms/VerifyMessageOtp", """{"message_id":"x","otp":"123456"}""");
            string? bodySeenByNext = null;

            await Create(async ctx =>
            {
                bodySeenByNext = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
                ctx.Response.ContentType = "application/json";
                ctx.Response.StatusCode = 200;
                await ctx.Response.WriteAsync("""{"success":true}""");
            }).InvokeAsync(context);

            bodySeenByNext.Should().Contain("123456", "the endpoint still receives the real body");

            context.Response.Body.Position = 0;
            (await new StreamReader(context.Response.Body).ReadToEndAsync()).Should().Be("""{"success":true}""");

            _queue.TryDequeue(out var log).Should().BeTrue();
            log.RequestBody.Should().Be("""{"message_id":"x","otp":"***"}""");
            log.ResponseBody.Should().Be("""{"success":true}""");
            log.StatusCode.Should().Be(200);
            log.RequestHeaders.Should().Contain("\"Authorization\":\"***\"").And.NotContain("secret-token");
        }

        [Fact]
        public async Task Excluded_paths_are_not_logged()
        {
            await Create(_ => Task.CompletedTask).InvokeAsync(Request("/health", "{}"));
            _queue.TryDequeue(out ApiLog _).Should().BeFalse();
        }

        [Fact]
        public async Task Request_is_logged_even_when_the_pipeline_throws()
        {
            var act = () => Create(_ => throw new InvalidOperationException()).InvokeAsync(Request("/api/Sms/SendMessage", "{}"));
            await act.Should().ThrowAsync<InvalidOperationException>();
            _queue.TryDequeue(out ApiLog _).Should().BeTrue();
        }
    }
}
