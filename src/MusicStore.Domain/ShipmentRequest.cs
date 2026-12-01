using Ferrous;

namespace MusicStore.Domain;

/// <summary>
/// Compile-time typestate builder (<c>[TypedBuilder]</c>) for order fulfillment shipments.
/// Calling <c>Build()</c> before every required field is set fails at compile time (<c>CS1061</c>).
/// </summary>
[TypedBuilder]
public sealed partial record ShipmentRequest(
    OrderId OrderId,
    CustomerEmail RecipientEmail,
    string DestinationAddress,
    bool RequireSignature = false);
