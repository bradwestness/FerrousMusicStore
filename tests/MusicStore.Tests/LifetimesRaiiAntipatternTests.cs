using Ferrous;
using Ferrous.Guard;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 6 (TRPL Ch. 10 &amp; 15 — Lifetimes &amp; Smart Pointers / RAII):
/// Verifies <see cref="ScopeGuard"/> rollback, <see cref="StoreConfiguration"/> (<c>OnceLock</c>/<c>LazyLock</c>),
/// and compile-time rejection of premature disposal (<c>FE0504</c>), leaked disposables (<c>FE0419</c>),
/// <c>IMemoryOwner</c> escape (<c>FE0438</c>), <c>ArrayPool</c> use-after-return (<c>FE0439</c>),
/// and capturing <c>ScopeGuard</c> closures (<c>FE0403</c>).
/// </summary>
public sealed class LifetimesRaiiAntipatternTests
{
    [Fact]
    public void ScopeGuardRollsBackUnlessDismissed()
    {
        int stock = 5;
        using (var rollback = ScopeGuard.Defer(5, prev => stock = prev))
        {
            stock = 3;
            // Leaving scope without Dismiss() restores stock to 5
        }

        Assert.Equal(5, stock);
        Assert.Equal(0.10m, StoreConfiguration.JazzDiscountRate);
        Assert.Equal("Ferrous Music Store", StoreConfiguration.GetOrDefault().StoreName);
    }

    [Fact]
    public void ReturningUnawaitedTaskOverUsingResourceFailsWithFE0504()
    {
        const string badCode = """
            using System.IO;
            using System.Threading.Tasks;

            public static class Broken
            {
                public static Task<string> BadReadAsync()
                {
                    using var reader = new StreamReader(new MemoryStream());
                    return reader.ReadToEndAsync(); // reader is disposed before Task completes!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.DisposedBeforeAwait);
    }

    [Fact]
    public void LeakingDisposableFailsWithFE0419()
    {
        const string badCode = """
            using System.IO;

            public static class Broken
            {
                public static long Bad()
                {
                    var stream = new MemoryStream();
                    return stream.Length; // Never disposed!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.ResourceLeak);
    }

    [Fact]
    public void ArrayPoolUseAfterReturnFailsWithFE0439()
    {
        const string badCode = """
            using System.Buffers;

            public static class Broken
            {
                public static byte Bad()
                {
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(256);
                    ArrayPool<byte>.Shared.Return(buffer);
                    return buffer[0]; // Use-after-return!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.ArrayPoolLifecycleViolation);
    }

    [Fact]
    public void MemoryPoolEscapeFailsWithFE0438()
    {
        const string badCode = """
            using System;
            using System.Buffers;

            public static class Broken
            {
                public static Memory<byte> Bad()
                {
                    using IMemoryOwner<byte> owner = MemoryPool<byte>.Shared.Rent(64);
                    return owner.Memory; // Escapes its owning using scope!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.MemoryPoolEscape);
    }

    [Fact]
    public void CapturingScopeGuardClosureFailsWithFE0403()
    {
        const string badCode = """
            using Ferrous.Guard;

            public static class Broken
            {
                public static void Bad()
                {
                    int x = 1;
                    using var guard = ScopeGuard.Defer(() => x = 0); // Capturing closure allocates!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.CapturingScopeGuardClosure);
    }
}
