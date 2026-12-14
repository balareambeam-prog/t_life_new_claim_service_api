using t_life_new_claim_service_api.Models.Sms;

namespace t_life_new_claim_service_api.Services.Sms
{
    /// <summary>Sends one SMS through the provider and records it in SmsLogs.</summary>
    public interface ISmsGatewayService
    {
        Task<SmsSendResult> SendAsync(SmsSendCommand command, CancellationToken cancellationToken = default);
    }
}
