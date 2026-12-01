using Ferrous;
using Ferrous.Results;

namespace MusicStore.Domain;

/// <summary>
/// Allocation-free pricing hot path enforced at compile time by <c>[NoAlloc]</c> (<c>FE0413</c>/<c>FE0422</c>)
/// and verified at runtime by <c>AllocAssert.Zero</c>.
/// </summary>
public static class PricingEngine
{
    /// <summary>
    /// Computes the discounted line total in integer cents with zero heap allocations
    /// and overflow protection via <see cref="CheckedMath"/>.
    /// </summary>
    /// <param name="unitPriceCents">Unit price in cents.</param>
    /// <param name="quantity">Number of units.</param>
    /// <param name="discountBasisPoints">Discount in basis points (e.g. 1000 = 10%).</param>
    /// <returns>The discounted total in cents, or <see cref="Option{T}.None"/> on invalid input or overflow.</returns>
    [NoAlloc]
    public static Option<int> ApplyDiscountCents(int unitPriceCents, int quantity, int discountBasisPoints)
    {
        if (unitPriceCents < 0 || quantity <= 0 || discountBasisPoints is < 0 or > 10_000)
        {
            return Option<int>.None;
        }

        Option<int> subtotalOpt = CheckedMath.CheckedMul(unitPriceCents, quantity);
        if (!subtotalOpt.TryGetValue(out int subtotal))
        {
            return Option<int>.None;
        }

        Option<int> discountOpt = CheckedMath.CheckedMul(subtotal, discountBasisPoints);
        if (!discountOpt.TryGetValue(out int scaledDiscount))
        {
            return Option<int>.None;
        }

        int discount = scaledDiscount / 10_000;
        return CheckedMath.CheckedSub(subtotal, discount);
    }

    /// <summary>Computes a rounded decimal line total with zero heap allocations.</summary>
    [NoAlloc]
    public static decimal ComputeLineTotal(decimal unitPrice, NonZero<int> quantity, decimal discountRate)
    {
        return Math.Round(unitPrice * quantity.Value * (1m - discountRate), 2);
    }

    /// <summary>
    /// Computes the average unit price in cents over a guaranteed non-empty span
    /// (<see cref="NonEmptyReadOnlySpan{T}"/>), making division by zero impossible at the API boundary.
    /// </summary>
    [NoAlloc]
    public static int ComputeAverageCents(NonEmptyReadOnlySpan<int> itemCents)
    {
        long total = itemCents.Head;
        foreach (int price in itemCents.Tail)
        {
            total += price;
        }

        return checked((int)(total / itemCents.Length.Value));
    }
}
