using System.Threading.Channels;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// Sign-in requests are handled in the background so the page answers in the same time whether or not the address has
/// licenses: the response can't reveal which addresses are customers, by its content or by how long it takes.
/// </summary>
public sealed class PortalSignInQueue
{
    private readonly Channel<PortalSignInRequest> _channel = Channel.CreateBounded<PortalSignInRequest>(
        // Wait makes TryWrite return false when the queue is full. DropWrite would drop the request and still return true.
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    /// <summary>
    /// The queued requests, read by <see cref="PortalSignInWorker"/>.
    /// </summary>
    public ChannelReader<PortalSignInRequest> Reader => _channel.Reader;

    /// <summary>
    /// Queues a request for the background sender.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>False when the queue is full and the request was dropped.</returns>
    public bool TryEnqueue(PortalSignInRequest request) => _channel.Writer.TryWrite(request);
}
