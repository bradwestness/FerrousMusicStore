using Ferrous;
using Ferrous.Results;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 5 (TRPL Ch. 8–9 — Common Collections &amp; Error Handling):
/// Verifies <see cref="NonEmptyList{T}"/>, <see cref="CheckedMath"/>, and compile-time
/// rejection of discarded <c>[MustUse]</c> results (<c>FE0001</c>), <c>throw</c> inside
/// <c>Result</c>-returning methods (<c>FE0402</c>), panicking <c>.Unwrap()</c> (<c>FE0401</c>),
/// and swallowed exceptions (<c>FE0411</c>).
/// </summary>
public sealed class ErrorHandlingAntipatternTests
{
    [Fact]
    public void NonEmptyCartPricingComputesTotalAndDetectsOverflow()
    {
        NonZero<int> qty2 = NonZero<int>.TryCreate(2).AssertSome();
        NonEmptyList<CartLineItem> cart = NonEmptyList<CartLineItem>.Create(
            new CartLineItem(new AlbumId(1), qty2, 1499),
            new CartLineItem(new AlbumId(2), NonZero<int>.TryCreate(1).AssertSome(), 1599));

        int totalCents = CartPricing.ComputeTotalCents(cart).AssertOk();
        Assert.Equal(4597, totalCents);

        NonEmptyList<CartLineItem> overflowCart = NonEmptyList<CartLineItem>.Create(
            new CartLineItem(new AlbumId(1), qty2, int.MaxValue));

        StoreError overflowErr = CartPricing.ComputeTotalCents(overflowCart).AssertErr();
        Assert.Contains("overflowed", overflowErr.FormatError(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DiscardingMustUseResultFailsWithFE0001()
    {
        const string badCode = """
            using Ferrous.Results;

            public static class Broken
            {
                public static Result<int, string> Charge() => Result.Ok<int, string>(1);

                public static void Bad()
                {
                    Charge(); // Ignored Result!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.MustUseValueDiscarded);
    }

    [Fact]
    public void ThrowingInsideResultMethodFailsWithFE0402()
    {
        const string badCode = """
            using System;
            using Ferrous.Results;

            public static class Broken
            {
                public static Result<int, string> Bad(int qty)
                {
                    if (qty <= 0)
                    {
                        throw new ArgumentException("bad");
                    }

                    return Result.Ok<int, string>(qty);
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.ThrowInNoThrow);
    }

    [Fact]
    public void PanickingUnwrapAndEmptyCatchFailWithFE0401AndFE0411()
    {
        const string badCode = """
            using Ferrous.Results;

            public static class Broken
            {
                public static int Bad(Option<int> stock)
                {
                    try
                    {
                        return stock.Unwrap();
                    }
                    catch
                    {
                    }

                    return 0;
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.UnwrapUsed, FerrousDiagnostics.EmptyCatchBlock);
    }
}
