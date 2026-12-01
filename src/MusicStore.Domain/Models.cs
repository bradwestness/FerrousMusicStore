using Ferrous.Results;

namespace MusicStore.Domain;

/// <summary>Classic mutable order status enum — replaced by linear [Typestate] in Chapter 10.</summary>
public enum OrderStatus
{
    Draft,
    Reserved,
    Paid,
    Cancelled,
}

/// <summary>An album in the music store catalog with strongly-typed IDs and refined title.</summary>
public sealed class Album
{
    public AlbumId Id { get; set; }

    public ArtistId ArtistId { get; set; }

    public GenreId GenreId { get; set; }

    public NonEmptyString Title { get; set; }

    public decimal Price { get; set; }

    public int Stock { get; set; }
}

/// <summary>A customer order with strongly-typed IDs, non-zero quantity, and validated email.</summary>
public sealed class Order
{
    public OrderId Id { get; set; }

    public AlbumId AlbumId { get; set; }

    public NonZero<int> Quantity { get; set; }

    public CustomerEmail CustomerEmail { get; set; }

    public decimal TotalAmount { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Draft;
}

/// <summary>Request payload to place an order.</summary>
public sealed record CheckoutRequest(AlbumId AlbumId, int Quantity, string CustomerEmail, PromoCode? PromoCode = null);
