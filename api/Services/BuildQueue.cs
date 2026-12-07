using System.Threading.Channels;

namespace SenCloud.Api.Services;

// A simple in-memory queue of app IDs waiting to be built. Queued builds are lost if the API restarts.
public class BuildQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public ValueTask EnqueueAsync(Guid appId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(appId, ct);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}