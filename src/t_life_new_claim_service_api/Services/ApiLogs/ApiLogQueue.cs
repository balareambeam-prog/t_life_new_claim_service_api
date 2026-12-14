using System.Threading.Channels;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Services.ApiLogs
{
    public class ApiLogQueue : IApiLogQueue
    {
        private readonly Channel<ApiLog> _channel = Channel.CreateBounded<ApiLog>(new BoundedChannelOptions(5000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });

        public void Enqueue(ApiLog log) => _channel.Writer.TryWrite(log);

        public ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken) => _channel.Reader.WaitToReadAsync(cancellationToken);

        public bool TryDequeue(out ApiLog log) => _channel.Reader.TryRead(out log!);
    }
}
