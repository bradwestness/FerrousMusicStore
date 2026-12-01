using Ferrous;
using Ferrous.Results;
using Ferrous.Testing;
using MusicStore.Api.Services;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 7 (TRPL Ch. 11 &amp; 13 — Automated Tests, Iterators &amp; Zero-Alloc Closures):
/// Verifies <c>[NoAlloc]</c> hot paths with <see cref="AllocAssert.Zero"/>, property-based testing
/// with <see cref="PropAssert"/>, and compile-time rejection of direct/interprocedural allocations
/// (<c>FE0413</c>, <c>FE0422</c>) and needless LINQ materializations (<c>FE0425</c>).
/// </summary>
public sealed class ZeroAllocAndPropertyTests
{
    [Fact]
    public void PricingEngineAllocatesZeroBytes()
    {
        AllocAssert.Zero(static () =>
        {
            Option<int> total = PricingEngine.ApplyDiscountCents(1499, 3, 1000);
            _ = total.UnwrapOr(0);
        });
    }

    [Fact]
    public void PricingEngineInvariantsHoldUnderPropertyTesting()
    {
        PropAssert.ForAll(
            Gen.Decimal(1m, 200m),
            Gen.NonZeroInt(1, 20),
            Gen.Decimal(0m, 0.5m),
            (unitPrice, qty, discount) =>
            {
                decimal total = PricingEngine.ComputeLineTotal(unitPrice, qty, discount);
                return total >= 0m && total <= Math.Round(unitPrice * qty.Value, 2) + 0.01m;
            },
            iterations: 200,
            seed: 42);
    }

    [Fact]
    public async Task InventoryCacheNeverGoesNegativeUnderAsyncPropertyTesting()
    {
        await PropAssert.ForAllAsync(
            Gen.Int(1, 50),
            Gen.Int(1, 60),
            async (initialStock, requested) =>
            {
                await Task.Yield();
                var cache = new InventoryCache();
                var id = new AlbumId(7);
                cache.SetStock(id, initialStock);

                bool reserved = cache.TryReserve(id, requested);
                int remaining = cache.GetStock(id).UnwrapOr(-1);

                Assert.Equal(requested <= initialStock, reserved);
                Assert.True(remaining >= 0);
            },
            iterations: 100,
            seed: 99);
    }

    [Fact]
    public void HeapAllocationInsideNoAllocFailsWithFE0413()
    {
        const string badCode = """
            using System.Collections.Generic;
            using Ferrous;

            public static class Broken
            {
                [NoAlloc]
                public static List<int> Bad() => new List<int>();
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.AllocationInNoAlloc);
    }

    [Fact]
    public void CallingAllocatingHelperFromNoAllocFailsWithFE0422()
    {
        const string badCode = """
            using System.Collections.Generic;
            using Ferrous;

            public static class Broken
            {
                private static List<int> MakeList() => new List<int>();

                [NoAlloc]
                public static int Bad() => MakeList().Count;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.InterproceduralAllocInNoAlloc);
    }

    [Fact]
    public void NeedlessLinqMaterializationFailsWithFE0425()
    {
        const string badCode = """
            using System.Collections.Generic;
            using System.Linq;

            public static class Broken
            {
                public static bool HasAlbums(IEnumerable<int> ids) => ids.Count() > 0;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.NeedlessCollectionAllocation);
    }
}
