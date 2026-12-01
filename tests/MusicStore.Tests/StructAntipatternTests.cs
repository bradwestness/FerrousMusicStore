using Ferrous;
using Ferrous.Testing;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 3 (TRPL Ch. 5 — Using Structs to Structure Related Data):
/// Verifies <c>[Newtype]</c>, <c>[TypedBuilder]</c>, and <c>[NoDefault]</c> (<c>FE0404</c>).
/// </summary>
public sealed class StructAntipatternTests
{
    [Fact]
    public void TypedBuilderProducesValidShipmentRequest()
    {
        Assert.True(CustomerEmail.TryCreate("coltrane@jazz.fm", out CustomerEmail email, out _));

        ShipmentRequest shipment = ShipmentRequest.CreateBuilder()
            .WithOrderId(new OrderId(1001))
            .WithRecipientEmail(email)
            .WithDestinationAddress("42 Blue Note Ave")
            .WithRequireSignature(true)
            .Build();

        Assert.Equal(new OrderId(1001), shipment.OrderId);
        Assert.Equal("coltrane@jazz.fm", shipment.RecipientEmail.Value);
        Assert.True(shipment.RequireSignature);
    }

    [Fact]
    public void DefaultInitializedNewtypeFailsWithFE0404()
    {
        const string badCode = """
            using Ferrous;

            [Newtype(typeof(int))]
            public readonly partial struct AlbumId;

            public static class Broken
            {
                public static AlbumId Bad() => default;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.DefaultValueForbidden);
    }

    [Fact]
    public void OmittingRequiredTypedBuilderFieldFailsToCompile()
    {
        const string badCode = """
            using Ferrous;

            [TypedBuilder]
            public sealed partial record Shipment(int OrderId, string Address);

            public static class Broken
            {
                public static Shipment Bad() => Shipment.CreateBuilder().WithOrderId(1).Build();
            }
            """;

        CompileAssert.Fails(badCode, "CS1061");
    }
}
