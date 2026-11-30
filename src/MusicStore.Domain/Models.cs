namespace MusicStore.Domain;

/// <summary>Classic mutable order status enum — replaced by linear [Typestate] in Chapter 10.</summary>
public enum OrderStatus
{
    Draft,
    Reserved,
    Paid,
    Cancelled,
}

/// <summary>An album in the music store catalog.</summary>
public sealed class Album
{
    public int Id { get; set; }

    public int ArtistId { get; set; }

    public int GenreId { get; set; }

    public string Title { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int Stock { get; set; }
}

/// <summary>A customer order.</summary>
public sealed class Order
{
    public int Id { get; set; }

    public int AlbumId { get; set; }

    public int Quantity { get; set; }

    public string CustomerEmail { get; set; } = string.Empty;

    public decimal TotalAmount { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Draft;
}

/// <summary>Request payload to place an order.</summary>
public sealed record CheckoutRequest(int AlbumId, int Quantity, string CustomerEmail, string? PromoCode = null);
