using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Services.ApiLogs;
using t_life_new_claim_service_api.Util;

namespace t_life_new_claim_service_api.Middleware
{
    /// <summary>
    /// Captures every request/response and queues it for the ApiLogs table.
    /// Register it first so that responses written by the exception handler are captured too.
    /// </summary>
    public class LoggingMiddleware
    {
        private static readonly HashSet<string> RedactedHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            "Authorization", "Cookie", "Set-Cookie", "X-Api-Key", "Ocp-Apim-Subscription-Key",
        };

        private readonly RequestDelegate _next;
        private readonly IApiLogQueue _queue;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<LoggingMiddleware> _logger;
        private readonly ApiLoggingOptions _options;
        private readonly Regex? _maskedFieldsRegex;

        public LoggingMiddleware(
            RequestDelegate next,
            IApiLogQueue queue,
            TimeProvider timeProvider,
            IOptions<ApiLoggingOptions> options,
            ILogger<LoggingMiddleware> logger)
        {
            _next = next;
            _queue = queue;
            _timeProvider = timeProvider;
            _logger = logger;
            _options = options.Value;

            if (_options.MaskedFields.Length > 0)
            {
                var names = string.Join('|', _options.MaskedFields.Select(Regex.Escape));
                _maskedFieldsRegex = new Regex($"(\"(?:{names})\"\\s*:\\s*)\"[^\"]*\"",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(200));
            }
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (!_options.Enabled || IsExcluded(context.Request.Path))
            {
                await _next(context);
                return;
            }

            var createdAt = _timeProvider.GetUtcNow().UtcDateTime;
            var stopwatch = Stopwatch.StartNew();
            var requestBody = await ReadRequestBodyAsync(context.Request);

            var originalBody = context.Response.Body;
            await using var buffer = new MemoryStream();
            context.Response.Body = buffer;

            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                context.Response.Body = originalBody;

                buffer.Position = 0;
                var responseBody = IsText(context.Response.ContentType)
                    ? await new StreamReader(buffer, Encoding.UTF8, leaveOpen: true).ReadToEndAsync()
                    : null;

                buffer.Position = 0;
                await buffer.CopyToAsync(originalBody);

                Enqueue(context, createdAt, stopwatch.ElapsedMilliseconds, requestBody, responseBody);
            }
        }

        private void Enqueue(HttpContext context, DateTime createdAt, long durationMs, string? requestBody, string? responseBody)
        {
            try
            {
                _queue.Enqueue(new ApiLog
                {
                    TraceId = Masking.CurrentTraceId() ?? context.TraceIdentifier,
                    HttpMethod = context.Request.Method,
                    RequestPath = context.Request.Path,
                    QueryString = context.Request.QueryString.ToString(),
                    RequestBody = Prepare(requestBody),
                    ResponseBody = Prepare(responseBody),
                    StatusCode = context.Response.StatusCode,
                    RequestHeaders = SerializeHeaders(context.Request.Headers),
                    ResponseHeaders = SerializeHeaders(context.Response.Headers),
                    ClientIp = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Truncate(context.Request.Headers.UserAgent.ToString(), 500),
                    UserName = context.User.Identity?.IsAuthenticated == true
                        ? context.User.FindFirst("azp")?.Value ?? context.User.FindFirst("appid")?.Value ?? context.User.Identity.Name
                        : null,
                    CreatedAt = createdAt,
                    DurationMs = durationMs,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cannot queue API log");
            }
        }

        private bool IsExcluded(PathString path)
            => _options.ExcludePaths.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

        private static bool IsText(string? contentType)
            => contentType is not null &&
               (contentType.Contains("json", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("xml", StringComparison.OrdinalIgnoreCase) ||
                contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase));

        private static async Task<string?> ReadRequestBodyAsync(HttpRequest request)
        {
            if (!IsText(request.ContentType) || request.ContentLength == 0)
                return null;

            request.EnableBuffering();
            using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            request.Body.Position = 0;
            return body;
        }

        private string? Prepare(string? body)
        {
            if (string.IsNullOrEmpty(body))
                return body;

            if (_maskedFieldsRegex is not null)
            {
                try { body = _maskedFieldsRegex.Replace(body, "$1\"***\""); }
                catch (RegexMatchTimeoutException) { body = "[body not logged: masking timed out]"; }
            }

            return Truncate(body, _options.MaxBodyLength);
        }

        private static string? Truncate(string? value, int max)
            => value is null || value.Length <= max ? value : string.Concat(value.AsSpan(0, max), "...[truncated]");

        private static string SerializeHeaders(IHeaderDictionary headers)
            => JsonSerializer.Serialize(headers.ToDictionary(
                h => h.Key,
                h => RedactedHeaders.Contains(h.Key) ? "***" : h.Value.ToString()));
    }
}
