using System.Diagnostics.CodeAnalysis;
using Ferrous;
using Ferrous.Results;

namespace MusicStore.Domain;

/// <summary>
/// Initial state of the linear checkout protocol (TRPL Ch. 18: "Encoding States and Behavior as Types").
/// Cannot be paid or fulfilled until inventory is reserved via <see cref="ReserveInventory"/>
/// (enforced at compile time by <c>FE0300</c>–<c>FE0303</c>).
/// </summary>
[Typestate(IsInitial = true)]
public sealed class DraftCart
{
    /// <summary>Initializes a new draft cart for checkout.</summary>
    public DraftCart(AlbumId albumId, NonZero<int> quantity, CustomerEmail email, decimal unitPrice, decimal discountRate = 0m)
    {
        AlbumId = albumId;
        Quantity = quantity;
        Email = email;
        UnitPrice = unitPrice;
        DiscountRate = discountRate;
    }

    public AlbumId AlbumId { get; }

    public NonZero<int> Quantity { get; }

    public CustomerEmail Email { get; }

    public decimal UnitPrice { get; }

    public decimal DiscountRate { get; }

    /// <summary>Consumes this draft cart and returns a new draft cart with <paramref name="discountRate"/> applied.</summary>
    [ConsumesSelf]
    public DraftCart ApplyPromo(decimal discountRate)
    {
        return new DraftCart(AlbumId, Quantity, Email, UnitPrice, discountRate);
    }

    /// <summary>Consumes this draft cart and transitions to <see cref="ReservedOrder"/>.</summary>
    [ConsumesSelf]
    public ReservedOrder ReserveInventory(OrderId orderId)
    {
        decimal total = PricingEngine.ComputeLineTotal(UnitPrice, Quantity, DiscountRate);
        return new ReservedOrder(orderId, AlbumId, Quantity, Email, total);
    }

    /// <summary>Abandons the draft cart cleanly without holding inventory.</summary>
    [ConsumesSelf]
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Typestate [ConsumesSelf] transition consumes this instance.")]
    public CancelledOrder Abandon(string reason)
    {
        return new CancelledOrder(reason);
    }
}

/// <summary>
/// Intermediate state holding reserved inventory. Must transition to either <see cref="PaidOrder"/>
/// or <see cref="CancelledOrder"/> before leaving scope (otherwise <c>FE0303</c> flags a resource leak).
/// </summary>
[Typestate]
public sealed class ReservedOrder
{
    internal ReservedOrder(OrderId orderId, AlbumId albumId, NonZero<int> quantity, CustomerEmail email, decimal totalAmount)
    {
        OrderId = orderId;
        AlbumId = albumId;
        Quantity = quantity;
        Email = email;
        TotalAmount = totalAmount;
    }

    public OrderId OrderId { get; }

    public AlbumId AlbumId { get; }

    public NonZero<int> Quantity { get; }

    public CustomerEmail Email { get; }

    public decimal TotalAmount { get; }

    /// <summary>Captures payment and transitions to the terminal <see cref="PaidOrder"/> state.</summary>
    [ConsumesSelf]
    public PaidOrder CapturePayment(string receiptId)
    {
        return new PaidOrder(OrderId, AlbumId, Quantity, Email, TotalAmount, receiptId);
    }

    /// <summary>Releases reserved inventory and transitions to the terminal <see cref="CancelledOrder"/> state.</summary>
    [ConsumesSelf]
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Typestate [ConsumesSelf] transition consumes this instance.")]
    public CancelledOrder ReleaseInventory(string reason)
    {
        return new CancelledOrder(reason);
    }
}

/// <summary>Terminal state representing a paid, ready-to-fulfill order.</summary>
[Typestate(IsTerminal = true)]
public sealed class PaidOrder
{
    internal PaidOrder(OrderId orderId, AlbumId albumId, NonZero<int> quantity, CustomerEmail email, decimal totalAmount, string receiptId)
    {
        OrderId = orderId;
        AlbumId = albumId;
        Quantity = quantity;
        Email = email;
        TotalAmount = totalAmount;
        ReceiptId = receiptId;
    }

    public OrderId OrderId { get; }

    public AlbumId AlbumId { get; }

    public NonZero<int> Quantity { get; }

    public CustomerEmail Email { get; }

    public decimal TotalAmount { get; }

    public string ReceiptId { get; }

    /// <summary>Projects this terminal paid order into the persisted <see cref="Order"/> entity.</summary>
    public Order ToOrderEntity()
    {
        return new Order
        {
            Id = OrderId,
            AlbumId = AlbumId,
            Quantity = Quantity,
            CustomerEmail = Email,
            TotalAmount = TotalAmount,
            Status = OrderStatus.Paid,
        };
    }
}

/// <summary>Terminal state representing a cancelled or abandoned checkout.</summary>
[Typestate(IsTerminal = true)]
public sealed class CancelledOrder
{
    internal CancelledOrder(string reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
