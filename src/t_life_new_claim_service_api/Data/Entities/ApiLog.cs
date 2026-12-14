namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>One HTTP request handled by this API (written by LoggingMiddleware). Dates are UTC.</summary>
    public class ApiLog
    {
        public long ApiLogId { get; set; }
        public string? TraceId { get; set; }
        public string? HttpMethod { get; set; }
        public string? RequestPath { get; set; }
        public string? QueryString { get; set; }
        public string? RequestBody { get; set; }
        public string? ResponseBody { get; set; }
        public int StatusCode { get; set; }
        public string? RequestHeaders { get; set; }
        public string? ResponseHeaders { get; set; }
        public string? ClientIp { get; set; }
        public string? UserAgent { get; set; }
        public string? UserName { get; set; }
        public DateTime CreatedAt { get; set; }
        public long DurationMs { get; set; }
    }
}
