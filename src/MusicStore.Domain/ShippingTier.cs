using Ferrous;

namespace MusicStore.Domain;

/// <summary>
/// Shipping speed tier with zero-allocation <c>[TryFromEnum]</c> conversion
/// (companion to <c>FE0429</c> unchecked enum cast protection).
/// </summary>
[TryFromEnum]
public enum ShippingTier : byte
{
    Standard = 1,
    Express = 2,
    Overnight = 3,
}

/// <summary>Exhaustive pattern-matching helpers for <see cref="ShippingTier"/>.</summary>
public static class ShippingPricing
{
    /// <summary>Computes the flat shipping surcharge via an exhaustive <c>switch</c> (<c>FE0400</c>).</summary>
    public static decimal GetFee(ShippingTier tier) => tier switch
    {
        ShippingTier.Standard => 4.99m,
        ShippingTier.Express => 12.99m,
        ShippingTier.Overnight => 24.99m,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown shipping tier."),
    };
}
