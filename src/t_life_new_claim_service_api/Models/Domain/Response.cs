using System.Text.Json.Serialization;

namespace t_life_new_claim_service_api.Models.Domain
{
    /// <summary>Standard response envelope (same shape as t_life_new_web_site_api).</summary>
    public class Response<T>
    {
        public bool? Success { get; set; } = true;
        public T? Data { get; set; }
        public string? Message { get; set; }

        /// <summary>Machine-readable result code, see <see cref="ResponseCodes"/>.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Code { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Checksum { get; set; }
    }
}
