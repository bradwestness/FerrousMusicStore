using Ferrous;

namespace MusicStore.Domain;

/// <summary>
/// Owned audio preview chunk handed off to a streaming sink via <c>[Consuming]</c>.
/// Once published, the caller cannot mutate or re-publish the chunk (<c>FE0200</c>/<c>FE0201</c>).
/// </summary>
public sealed class AudioPreviewChunk(AlbumId albumId, byte[] samples)
{
    public AlbumId AlbumId { get; } = albumId;

    public byte[] Samples { get; } = samples;

    public int GainPercent { get; set; } = 100;
}

/// <summary>
/// Demonstrates Rust-style ownership transfer (<c>[Consuming]</c>) and aliasing-XOR-mutability
/// borrowing (<c>[Borrow]</c> / <c>[BorrowMut]</c>) for audio preview processing.
/// </summary>
public sealed class AudioPreviewPipeline
{
    private readonly List<AudioPreviewChunk> _published = [];

    /// <summary>Number of owned chunks currently queued for streaming.</summary>
    public int PublishedCount => _published.Count;

    /// <summary>
    /// Takes ownership of <paramref name="chunk"/>. Any use of the caller's variable after this call
    /// fails at compile time with <c>FE0200</c> (or <c>FE0201</c> across branches).
    /// </summary>
    public void Publish([Consuming] AudioPreviewChunk chunk)
    {
        _published.Add(chunk);
    }

    /// <summary>
    /// Mixes <paramref name="source"/> into <paramref name="destination"/> without transferring ownership.
    /// Passing the same chunk for both parameters fails at compile time with <c>FE0202</c>,
    /// and storing either parameter in a field or returning it fails with <c>FE0203</c>.
    /// </summary>
    public static void MixInto([Borrow] AudioPreviewChunk source, [BorrowMut] AudioPreviewChunk destination)
    {
        int len = Math.Min(source.Samples.Length, destination.Samples.Length);
        for (int i = 0; i < len; i++)
        {
            int mixed = (source.Samples[i] + destination.Samples[i]) / 2;
            destination.Samples[i] = checked((byte)mixed);
        }
    }
}
