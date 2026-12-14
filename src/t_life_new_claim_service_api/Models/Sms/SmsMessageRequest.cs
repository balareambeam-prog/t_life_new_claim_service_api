using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Models.Sms
{
    public class SmsMessageRequest : SmsRequest
    {
        /// <summary>Replaces $(name) in the SMSMessage template.</summary>
        [StringLength(200)]
        public string? Name { get; set; }
    }
}
