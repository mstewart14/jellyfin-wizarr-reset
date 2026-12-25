using System.Threading.Channels;

namespace Jellyfin.Plugin.WizarrReset.Reset;

/// <summary>A reset asked for a known Jellyfin user.</summary>
public sealed record ResetRequest(Guid UserId, string Username);

public interface IResetQueue
{
    /// <summary>Queues a request without waiting. False when the queue is full.</summary>
    bool TryEnqueue(ResetRequest request);

    IAsyncEnumerable<ResetRequest> ReadAllAsync(CancellationToken ct);
}

/// <summary>
/// Hands requests from the HTTP thread to <see cref="ResetWorker"/>. The forgot-password reply never waits
/// on Wizarr or SMTP, so its timing says nothing; the small bound caps memory under a flood.
/// </summary>
internal sealed class ResetQueue : IResetQueue
{
    public const int Capacity = 32;

    private readonly Channel<ResetRequest> _channel = Channel.CreateBounded<ResetRequest>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait, // with Wait, TryWrite reports a full queue instead of dropping quietly
            SingleReader = true,
        });

    public bool TryEnqueue(ResetRequest request) => _channel.Writer.TryWrite(request);

    public IAsyncEnumerable<ResetRequest> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
