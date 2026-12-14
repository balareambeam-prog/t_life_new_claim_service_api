using System.ComponentModel.DataAnnotations;

namespace t_life_new_claim_service_api.Models.Sms
{
    public class MessageOtpRequest
    {
        [Required]
        public string? MessageId { get; set; }

        public Guid? UserId { get; set; }

        [Required]
        [StringLength(10)]
        public string? Otp { get; set; }

        [StringLength(10)]
        public string? Ref { get; set; }
    }
}
