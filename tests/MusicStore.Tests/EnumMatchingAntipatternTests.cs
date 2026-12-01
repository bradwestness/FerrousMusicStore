using Ferrous;
using Ferrous.Results;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 4 (TRPL Ch. 6 &amp; 19 — Enums and Pattern Matching):
/// Verifies <c>[DiscriminatedUnion]</c>, <c>Option&lt;T&gt;</c>, <c>[TryFromEnum]</c>,
/// exhaustive <c>switch</c> (<c>FE0400</c>), unchecked enum casts (<c>FE0429</c>),
/// and null-forgiving operator bans (<c>FE0406</c>).
/// </summary>
public sealed class EnumMatchingAntipatternTests
{
    [Fact]
    public void TryFromEnumSafelyValidatesRawWireBytes()
    {
        Result<ShippingTier, byte> ok = ShippingTierTryFrom.TryFrom(2);
        Assert.Equal(ShippingTier.Express, ok.AssertOk());
        Assert.Equal(12.99m, ShippingPricing.GetFee(ShippingTier.Express));

        Result<ShippingTier, byte> invalid = ShippingTierTryFrom.TryFrom(99);
        Assert.Equal((byte)99, invalid.AssertErr());
    }

    [Fact]
    public void StoreErrorFormatsExhaustiveMessages()
    {
        StoreError err = StoreError.OutOfStock("Kind of Blue", 2, 5);
        Assert.Contains("Kind of Blue", err.FormatError(), StringComparison.Ordinal);
        Assert.Contains("2", err.FormatError(), StringComparison.Ordinal);
    }

    [Fact]
    public void NonExhaustiveEnumSwitchFailsWithFE0400()
    {
        const string badCode = """
            public enum ShippingTier : byte { Standard = 1, Express = 2, Overnight = 3 }

            public static class Broken
            {
                public static decimal BadFee(ShippingTier tier) => tier switch
                {
                    ShippingTier.Standard => 4.99m,
                    ShippingTier.Express => 12.99m,
                };
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.NonExhaustiveSwitch);
    }

    [Fact]
    public void UncheckedEnumCastFailsWithFE0429()
    {
        const string badCode = """
            public enum ShippingTier : byte { Standard = 1, Express = 2, Overnight = 3 }

            public static class Broken
            {
                public static ShippingTier BadParse(byte raw) => (ShippingTier)raw;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.UncheckedEnumCast);
    }

    [Fact]
    public void NullForgivingOperatorFailsWithFE0406()
    {
        const string badCode = """
            #nullable enable
            public static class Broken
            {
                public static int BadLength(string? title) => title!.Length;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.NullForgivingOperator);
    }
}
