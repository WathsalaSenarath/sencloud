using System.Threading.Channels;

namespace SenCloud.Api.Services;

/// <summary>
/// In-memory queue of deployment IDs waiting to be built.
/// Queued work is lost if the API restarts; a durable queue would remove that limitation.
/// </summary>
public class BuildQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public ValueTask EnqueueAsync(Guid deploymentId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(deploymentId, ct);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}