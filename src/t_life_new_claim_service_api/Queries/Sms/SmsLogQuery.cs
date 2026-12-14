using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Sms
{
    public class SmsLogQuery(ClaimServiceDbContext db) : ISmsLogQuery
    {
        public async Task AddAsync(SmsLog log, CancellationToken cancellationToken = default)
        {
            db.SmsLogs.Add(log);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
