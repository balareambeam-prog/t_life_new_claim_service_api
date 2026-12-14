using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Models.Sms
{
    public class SmsRequest
    {
        /// <summary>Mobile number, e.g. 0812345678 (spaces and dashes are ignored).</summary>
        [Required]
        [RegularExpression(@"^\+?[0-9][0-9\- ]{8,19}$", ErrorMessage = "Invalid mobile number.")]
        public string? To { get; set; }

        /// <summary>Optional message. When empty, the template from configuration is used.</summary>
        [StringLength(1000)]
        public string? Message { get; set; }

        public Guid? UserId { get; set; }
    }
}
