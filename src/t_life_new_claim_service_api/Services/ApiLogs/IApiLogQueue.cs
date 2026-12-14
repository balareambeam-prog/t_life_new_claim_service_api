using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Services.ApiLogs
{
    public interface IApiLogQueue
    {
        /// <summary>Never blocks: when the queue is full the oldest entry is dropped.</summary>
        void Enqueue(ApiLog log);

        ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken);
        bool TryDequeue(out ApiLog log);
    }
}
