using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.ApiLogs
{
    public class ApiLogsQuery(ClaimServiceDbContext db) : IApiLogsQuery
    {
        public async Task SaveApiLogsAsync(IReadOnlyCollection<ApiLog> logs, CancellationToken cancellationToken = default)
        {
            if (logs.Count == 0)
                return;

            db.ApiLogs.AddRange(logs);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
