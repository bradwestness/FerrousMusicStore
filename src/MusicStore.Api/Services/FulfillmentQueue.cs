using System.Diagnostics.CodeAnalysis;
using Ferrous.Concurrency;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>Background fulfillment job dispatched over a bounded <see cref="TypedChannel"/>.</summary>
public sealed record FulfillmentJob(OrderId OrderId, AlbumId AlbumId, CustomerEmail Recipient);

/// <summary>
/// Split-capability fulfillment queue backed by <see cref="TypedChannel"/>.
/// Producers only see <see cref="ChannelSender{T}"/> and consumers only see <see cref="ChannelReceiver{T}"/>;
/// calling <c>Complete()</c> consumes the sender handle via <c>[ConsumesSelf]</c>.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Intentional domain name for the fulfillment queue service.")]
public sealed class FulfillmentQueue
{
    private readonly ChannelSender<FulfillmentJob> _sender;
    private readonly ChannelReceiver<FulfillmentJob> _receiver;

    /// <summary>Creates a bounded fulfillment queue with the specified <paramref name="capacity"/>.</summary>
    public FulfillmentQueue(int capacity = 64)
    {
        (_sender, _receiver) = TypedChannel.CreateBounded<FulfillmentJob>(capacity);
    }

    /// <summary>Enqueues a fulfillment job asynchronously with cancellation propagation.</summary>
    public ValueTask EnqueueAsync(FulfillmentJob job, CancellationToken ct = default)
    {
        return _sender.SendAsync(job, ct);
    }

    /// <summary>Streams queued jobs until the channel completes or <paramref name="ct"/> is cancelled.</summary>
    public IAsyncEnumerable<FulfillmentJob> ReadAllAsync(CancellationToken ct = default)
    {
        return _receiver.ReceiveAllAsync(ct);
    }

    /// <summary>Signals that no more fulfillment jobs will be enqueued.</summary>
    public void Complete()
    {
        ChannelSender<FulfillmentJob> sender = _sender;
        sender.Complete();
    }
}
