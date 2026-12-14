using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.ApiLogs
{
    public interface IApiLogsQuery
    {
        Task SaveApiLogsAsync(IReadOnlyCollection<ApiLog> logs, CancellationToken cancellationToken = default);
    }
}
