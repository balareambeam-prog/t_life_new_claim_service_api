using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Sms
{
    public interface ISmsLogQuery
    {
        Task AddAsync(SmsLog log, CancellationToken cancellationToken = default);
    }
}
