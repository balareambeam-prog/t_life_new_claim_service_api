namespace t_life_new_claim_service_api.Models.Sms
{
    /// <summary>
    /// Request an OTP. If <see cref="SmsRequest.Message"/> is supplied it must contain $(otp);
    /// $(ref) and $(exp) are optional.
    /// </summary>
    public class MessageRequest : SmsRequest
    {
        public int? OtpType { get; set; }
    }
}
