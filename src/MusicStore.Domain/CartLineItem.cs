using Ferrous.Results;

namespace MusicStore.Domain;

/// <summary>A single album line item in a shopping cart (price in integer cents).</summary>
public readonly record struct CartLineItem(AlbumId AlbumId, NonZero<int> Quantity, int UnitPriceCents);

/// <summary>
/// Overflow-safe cart pricing using <see cref="NonEmptyList{T}"/> and <see cref="CheckedMath"/>.
/// Guarantees at the type level that a cart has at least one item and never silently wraps on overflow.
/// </summary>
public static class CartPricing
{
    /// <summary>
    /// Computes the total cart cost in cents, returning <see cref="StoreError.ValidationFailed"/>
    /// if any line item is negative or causes integer overflow.
    /// </summary>
    public static Result<int, StoreError> ComputeTotalCents(NonEmptyList<CartLineItem> items)
    {
        int total = 0;
        foreach (CartLineItem item in items)
        {
            if (item.Quantity.Value < 0 || item.UnitPriceCents < 0)
            {
                return Result.Err<int, StoreError>(
                    StoreError.ValidationFailed("Line item quantity and price must be non-negative."));
            }

            Option<int> lineTotal = CheckedMath.CheckedMul(item.UnitPriceCents, item.Quantity.Value);
            if (!lineTotal.TryGetValue(out int lineCents))
            {
                return Result.Err<int, StoreError>(
                    StoreError.ValidationFailed("Line item total overflowed."));
            }

            Option<int> nextTotal = CheckedMath.CheckedAdd(total, lineCents);
            if (!nextTotal.TryGetValue(out total))
            {
                return Result.Err<int, StoreError>(
                    StoreError.ValidationFailed("Cart total overflowed."));
            }
        }

        return Result.Ok<int, StoreError>(total);
    }
}
