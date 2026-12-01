using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 2 (TRPL Ch. 4 — Understanding Ownership):
/// Proves both the idiomatic Ferrous ownership/borrowing APIs and that classic C# aliasing,
/// use-after-move, borrow-escape, and live-span mutation antipatterns fail at compile time.
/// </summary>
public sealed class OwnershipAntipatternTests
{
    [Fact]
    public void AudioPreviewMixAndPublishFollowsOwnershipRules()
    {
        var backingTrack = new AudioPreviewChunk(new AlbumId(1), [100, 200, 50]);
        var vocalTrack = new AudioPreviewChunk(new AlbumId(1), [20, 40, 10]);

        AudioPreviewPipeline.MixInto(backingTrack, vocalTrack);
        Assert.Equal([60, 120, 30], vocalTrack.Samples);

        var pipeline = new AudioPreviewPipeline();
        pipeline.Publish(vocalTrack);
        Assert.Equal(1, pipeline.PublishedCount);
    }

    [Fact]
    public void UseAfterMoveFailsWithFE0200()
    {
        const string badCode = """
            using Ferrous;

            public sealed class PreviewPacket { public int Gain { get; set; } }

            public static class Broken
            {
                public static void EnqueueAndOwn([Consuming] PreviewPacket packet) { }

                public static void Bad()
                {
                    var packet = new PreviewPacket();
                    EnqueueAndOwn(packet);
                    packet.Gain = 50; // Use-after-move!
                }
            }
            """;

        CompileAssert.Fails(badCode, "FE0200");
    }

    [Fact]
    public void ConditionalMoveFailsWithFE0201()
    {
        const string badCode = """
            using Ferrous;

            public sealed class PreviewPacket { public int Gain { get; set; } }

            public static class Broken
            {
                public static void EnqueueAndOwn([Consuming] PreviewPacket packet) { }

                public static void Bad(bool publishNow)
                {
                    var packet = new PreviewPacket();
                    if (publishNow)
                    {
                        EnqueueAndOwn(packet);
                    }

                    _ = packet.Gain; // Possibly moved!
                }
            }
            """;

        CompileAssert.Fails(badCode, "FE0201");
    }

    [Fact]
    public void AliasedMutableBorrowFailsWithFE0202()
    {
        const string badCode = """
            using Ferrous;

            public sealed class PreviewBuffer;

            public static class Broken
            {
                public static void Mix([Borrow] PreviewBuffer src, [BorrowMut] PreviewBuffer dst) { }

                public static void Bad()
                {
                    var buf = new PreviewBuffer();
                    Mix(buf, buf); // Aliased immutable + mutable borrow!
                }
            }
            """;

        CompileAssert.Fails(badCode, "FE0202");
    }

    [Fact]
    public void EscapingBorrowFailsWithFE0203()
    {
        const string badCode = """
            using Ferrous;

            public sealed class PreviewBuffer;

            public sealed class Broken
            {
                private PreviewBuffer? _stashed;

                public void BadStore([Borrow] PreviewBuffer buf)
                {
                    _stashed = buf; // Borrowed reference escapes into field!
                }
            }
            """;

        CompileAssert.Fails(badCode, "FE0203");
    }

    [Fact]
    public void MutatingListDuringForEachFailsWithFE0204()
    {
        const string badCode = """
            using System.Collections.Generic;

            public static class Broken
            {
                public static void Bad()
                {
                    var prices = new List<int> { 10, 20, 30 };
                    foreach (int p in prices)
                    {
                        if (p == 20)
                        {
                            prices.Remove(p); // Mutating collection while enumerator is live!
                        }
                    }
                }
            }
            """;

        CompileAssert.Fails(badCode, "FE0204");
    }
}
