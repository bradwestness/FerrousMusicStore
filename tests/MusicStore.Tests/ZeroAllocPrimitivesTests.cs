using Ferrous;
using Ferrous.Results;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 12 (Zero-Allocation Primitives — v3.2 &amp; v3.3):
/// Verifies <c>RentedBuffer&lt;T&gt;</c>, <c>SmallBuffer&lt;T&gt;</c>, <c>CowStr</c>,
/// <c>TrySplitOnce</c>, <c>Chunks</c>, <c>Instant</c>, <c>NonEmptyReadOnlySpan&lt;T&gt;</c>,
/// <c>FixedRingBuffer&lt;T&gt;</c>, <c>[InlineVec]</c> (<c>FE0104</c>), <c>ScopedValue&lt;T&gt;</c>,
/// <c>Mem.Take</c>, and <c>OnceCell&lt;T&gt;</c> in action.
/// </summary>
public sealed class ZeroAllocPrimitivesTests
{
    private sealed class FixedTimeProvider(long initialTicks) : TimeProvider
    {
        private long _ticks = initialTicks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan delta) => _ticks += delta.Ticks;
    }

    [Fact]
    public void CatalogFilterAndCleanSlugNormalizationAllocateZeroBytes()
    {
        AllocAssert.Zero(static () =>
        {
            bool parsed = CatalogQueryPrimitives.TryParseFilter("genre=jazz".AsSpan(), out ReadOnlySpan<char> field, out ReadOnlySpan<char> value);
            CowStr slug = CatalogQueryPrimitives.NormalizeSlug(value);
            _ = parsed && slug.IsBorrowed && field.Length == 5;
        });

        CowStr rewritten = CatalogQueryPrimitives.NormalizeSlug("Miles Davis".AsSpan());
        Assert.True(rewritten.IsOwned);
        Assert.Equal("miles-davis", rewritten.ToOwned());
    }

    [Fact]
    public void SmallBufferCollectsAffordableIndicesStackOnlyAndSpillsOnLargeCatalogs()
    {
        int[] smallCatalog = [999, 1499, 1999, 1299];
        Span<int> smallOut = stackalloc int[4];
        int smallCount = CatalogQueryPrimitives.CollectAffordableIndices(smallCatalog, 1500, smallOut);
        Assert.Equal(3, smallCount);
        Assert.Equal([0, 1, 3], smallOut[..smallCount].ToArray());

        // > 16 matches triggers ArrayPool spill transparently
        int[] largeCatalog = Enumerable.Repeat(999, 25).ToArray();
        Span<int> largeOut = stackalloc int[25];
        int largeCount = CatalogQueryPrimitives.CollectAffordableIndices(largeCatalog, 1000, largeOut);
        Assert.Equal(25, largeCount);
    }

    [Fact]
    public void AudioPreviewProcessesChunksInRentedBufferAndMeasuresWithInstant()
    {
        byte[] pcm = new byte[150];
        pcm[70] = 212;
        var clock = new FixedTimeProvider(1_000);

        int peak = AudioPreviewPipeline.ProcessFramesAndMeasure(pcm, clock, out TimeSpan elapsed);
        Assert.Equal(212, peak);
        Assert.Equal(TimeSpan.Zero, elapsed);

        Instant start = Instant.Now(clock);
        clock.Advance(TimeSpan.FromMilliseconds(12));
        Assert.Equal(TimeSpan.FromMilliseconds(12), start.Elapsed());
    }

    [Fact]
    public void NonEmptySpanAverageInlineTagSetAndRingBufferWorkWithZeroAlloc()
    {
        int[] bundle = [1000, 1500, 2000];
        Assert.True(NonEmptyReadOnlySpan<int>.TryCreate(bundle, out NonEmptyReadOnlySpan<int> nonEmpty));
        Assert.Equal(1500, PricingEngine.ComputeAverageCents(nonEmpty));

        // [InlineVec(8, typeof(string))]
        var tags = default(AlbumTagSet);
        Assert.True(tags.TryPush("jazz"));
        Assert.True(tags.TryPush("vinyl"));
        Assert.Equal(["jazz", "vinyl"], tags.ToArray());

        // FixedRingBuffer rolling window keeps last 3 samples: (30 + 40 + 50) / 3 = 40
        long avg = CatalogQueryPrimitives.ComputeRecentAverageTicks([10, 20, 30, 40, 50], windowCapacity: 3);
        Assert.Equal(40, avg);
    }

    [Fact]
    public void BatchReindexerUsesScopedValueMemTakeAndOnceCell()
    {
        var reindexer = new CatalogBatchReindexer();
        Assert.Equal("catalog-v1", reindexer.GetFingerprint());
        Assert.Equal(Option<string>.None, reindexer.ProcessPendingBatch(static _ => { }));

        reindexer.StageBatch("batch-42");
        bool observedActive = false;
        Option<string> processed = reindexer.ProcessPendingBatch(id =>
        {
            observedActive = reindexer.IsReindexing;
            Assert.Equal("batch-42", id);
        });

        Assert.True(observedActive);
        Assert.False(reindexer.IsReindexing);
        Assert.Equal(Option<string>.Some("batch-42"), processed);

        // Second call sees None because Mem.Take drained the staged batch
        Assert.Equal(Option<string>.None, reindexer.ProcessPendingBatch(static _ => { }));
    }

    [Fact]
    public void InvalidInlineVecDeclarationFailsWithFE0104()
    {
        const string badCode = """
            using Ferrous;

            [InlineVec(0)]
            public partial struct BrokenVec<T> { }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.InvalidInlineVec);
    }
}
