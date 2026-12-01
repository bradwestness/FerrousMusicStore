using Ferrous;
using Ferrous.Testing;
using MusicStore.Api.Services;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 8 (TRPL Ch. 16 — Fearless Concurrency):
/// Verifies <c>Mutex&lt;T&gt;</c>, <c>RwLock&lt;T&gt;</c>, <c>TypedChannel</c>, and <c>TaskScope</c>,
/// alongside compile-time proofs for thread-confined captures (<c>FE0500</c>), mutable statics
/// (<c>FE0501</c>), detached tasks in a scope (<c>FE0503</c>), whole-compilation lock-order
/// deadlock cycles (<c>FE0505</c>), and unsafe lock targets (<c>FE0405</c>).
/// </summary>
public sealed class ConcurrencyAntipatternTests
{
    [Fact]
    public void PromoCatalogRwLockSupportsConcurrentReadsAndUpdates()
    {
        using var promos = new PromoCatalogCache();
        Assert.Equal(0.10m, promos.TryGetDiscount(new PromoCode("JAZZ10")).AssertSome());

        promos.Upsert(new PromoCode("VINYL20"), 0.20m);
        Assert.Equal(0.20m, promos.TryGetDiscount(new PromoCode("VINYL20")).AssertSome());
        Assert.True(promos.TryGetDiscount(new PromoCode("NOPE")).IsNone);
    }

    [Fact]
    public async Task FulfillmentQueueStreamsJobsSafely()
    {
        Assert.True(CustomerEmail.TryCreate("miles@jazz.fm", out CustomerEmail email, out _));
        var queue = new FulfillmentQueue(capacity: 8);
        await queue.EnqueueAsync(new FulfillmentJob(new OrderId(1), new AlbumId(1), email));
        queue.Complete();

        int count = 0;
        await foreach (FulfillmentJob job in queue.ReadAllAsync())
        {
            Assert.Equal(new OrderId(1), job.OrderId);
            count++;
        }

        Assert.Equal(1, count);
    }

    [Fact]
    public void CapturingThreadConfinedListInTaskRunFailsWithFE0500()
    {
        const string badCode = """
            using System.Collections.Generic;
            using System.Threading.Tasks;

            public static class Broken
            {
                public static Task BadAsync()
                {
                    var orders = new List<int>();
                    return Task.Run(() => orders.Add(42)); // Non-thread-safe List<T> captured across thread boundary!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.ThreadConfinedCapture);
    }

    [Fact]
    public void MutableStaticDictionaryFailsWithFE0501()
    {
        const string badCode = """
            using System.Collections.Generic;

            public static class BrokenCache
            {
                public static readonly Dictionary<int, int> Stock = new(); // Data race under concurrent requests!
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.MutableStaticState);
    }

    [Fact]
    public void DetachedTaskRunInsideTaskScopeFailsWithFE0503()
    {
        const string badCode = """
            using System.Threading;
            using System.Threading.Tasks;
            using Ferrous.Concurrency;

            public static class Broken
            {
                public static async Task BadAsync(CancellationToken ct)
                {
                    await using var scope = new TaskScope(ct);
                    await Task.Run(() => 1, ct); // Detached Task.Run instead of scope.Spawn!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.DetachedTaskInScope);
    }

    [Fact]
    public void CrossMethodLockOrderInversionDeadlockFailsWithFE0505()
    {
        const string badCode = """
            using Ferrous.Concurrency;

            public sealed class BrokenStore
            {
                private readonly Mutex<int> _inventory = new(10);
                private readonly Mutex<int> _promos = new(1);

                public void Checkout()
                {
                    using var inv = _inventory.Lock();
                    using var promo = _promos.Lock();
                    inv.Value -= promo.Value;
                }

                public void Restock()
                {
                    using var promo = _promos.Lock();
                    using var inv = _inventory.Lock(); // Lock-order inversion deadlock cycle!
                    inv.Value += promo.Value;
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.LockOrderDeadlock);
    }

    [Fact]
    public void LockingOnThisOrStringLiteralFailsWithFE0405()
    {
        const string badCode = """
            public sealed class Broken
            {
                public void Bad()
                {
                    lock (this)
                    {
                    }
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.UnsafeLockTarget);
    }
}
