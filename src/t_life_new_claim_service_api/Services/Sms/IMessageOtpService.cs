using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Sms;

namespace t_life_new_claim_service_api.Services.Sms
{
    public interface IMessageOtpService
    {
        Task<Response<string>> SendMessageAsync(SmsMessageRequest request, CancellationToken cancellationToken = default);
        Task<Response<MessageOtpResponse>> SendMessageOtpAsync(MessageRequest request, CancellationToken cancellationToken = default);
        Task<Response<string>> VerifyOtpAsync(MessageOtpRequest request, CancellationToken cancellationToken = default);
    }
}
