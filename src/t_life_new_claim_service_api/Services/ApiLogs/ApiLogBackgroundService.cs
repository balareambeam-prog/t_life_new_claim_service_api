using t_life_new_claim_service_api.Data.Entities;
using t_life_new_claim_service_api.Queries.ApiLogs;

namespace t_life_new_claim_service_api.Services.ApiLogs
{
    /// <summary>Writes queued ApiLogs to the database in batches, off the request path.</summary>
    public class ApiLogBackgroundService(
        IApiLogQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<ApiLogBackgroundService> logger) : BackgroundService
    {
        private const int BatchSize = 100;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                while (await queue.WaitToReadAsync(stoppingToken))
                {
                    await SaveBatchAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Shutting down: flush whatever is left.
                await SaveBatchAsync(CancellationToken.None);
            }
        }

        private async Task SaveBatchAsync(CancellationToken cancellationToken)
        {
            var batch = new List<ApiLog>(BatchSize);
            while (batch.Count < BatchSize && queue.TryDequeue(out var log))
                batch.Add(log);

            if (batch.Count == 0)
                return;

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var query = scope.ServiceProvider.GetRequiredService<IApiLogsQuery>();
                await query.SaveApiLogsAsync(batch, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Cannot save {Count} API logs", batch.Count);
            }
        }
    }
}
