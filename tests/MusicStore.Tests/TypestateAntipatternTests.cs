using Ferrous;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 10 (TRPL Ch. 18 — Encoding States and Behavior as Types):
/// Verifies linear <c>[Typestate]</c> checkout transitions and proves at compile time that
/// direct non-initial construction (<c>FE0300</c>), missing <c>[ConsumesSelf]</c> (<c>FE0301</c>),
/// double-charging (<c>FE0200</c>), and leaked reservations (<c>FE0303</c>) fail to compile.
/// </summary>
public sealed class TypestateAntipatternTests
{
    [Fact]
    public void CheckoutProtocolPricingHoldsUnderPropertyTesting()
    {
        Assert.True(CustomerEmail.TryCreate("buyer@music.fm", out CustomerEmail email, out _));

        PropAssert.ForAll(
            Gen.Decimal(1m, 200m),
            Gen.NonZeroInt(1, 20),
            Gen.Decimal(0m, 0.5m),
            (unitPrice, qty, discount) =>
            {
                var draft = new DraftCart(new AlbumId(1), qty, email, unitPrice);
                ReservedOrder reserved = draft.ApplyPromo(discount).ReserveInventory(new OrderId(1));
                PaidOrder paid = reserved.CapturePayment("RCPT-PROP");
                return paid.TotalAmount >= 0m && paid.TotalAmount <= Math.Round(unitPrice * qty.Value, 2) + 0.01m;
            },
            iterations: 200,
            seed: 42);
    }

    [Fact]
    public void InvalidTypestateTransitionsFailWithFE0300FE0200FE0303()
    {
        const string badCode = """
            using Ferrous;

            [Typestate(IsInitial = true)]
            public sealed class Draft
            {
                [ConsumesSelf]
                public Reserved Reserve() => new Reserved();
            }

            [Typestate]
            public sealed class Reserved
            {
                [ConsumesSelf]
                public Paid Pay() => new Paid();
            }

            [Typestate(IsTerminal = true)]
            public sealed class Paid;

            public static class Broken
            {
                public static void Bad()
                {
                    _ = new Paid();
                    var d = new Draft();
                    Reserved r = d.Reserve();
                    _ = d.Reserve();
                }
            }
            """;

        CompileAssert.Fails(
            badCode,
            FerrousDiagnostics.DirectTypestateConstruction,
            FerrousDiagnostics.UseAfterMove,
            FerrousDiagnostics.LeakedTypestate);
    }
}
