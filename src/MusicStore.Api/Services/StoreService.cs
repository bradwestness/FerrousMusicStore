using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>
/// Vanilla C# store service returning nullable types and throwing exceptions for business failures.
/// </summary>
public sealed class StoreService(MusicStoreDbContext db, InventoryCache cache)
{
    public async Task<Album?> FindAlbumAsync(int id, CancellationToken ct = default)
    {
        return await db.Albums.FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<Order> CheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
    {
        if (request.Quantity <= 0)
        {
            throw new ArgumentException("Quantity must be positive.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.CustomerEmail) || !request.CustomerEmail.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid customer email.", nameof(request));
        }

        Album? album = await db.Albums.FirstOrDefaultAsync(a => a.Id == request.AlbumId, ct);
        if (album is null)
        {
            throw new KeyNotFoundException($"Album {request.AlbumId} was not found.");
        }

        if (album.Stock < request.Quantity)
        {
            throw new InvalidOperationException($"Album '{album.Title}' only has {album.Stock} left in stock.");
        }

        decimal discount = request.PromoCode == "JAZZ10" ? 0.10m : 0m;
        if (!string.IsNullOrWhiteSpace(request.PromoCode) && discount == 0m)
        {
            throw new ArgumentException($"Unknown promo code '{request.PromoCode}'.", nameof(request));
        }

        album.Stock -= request.Quantity;
        cache.SetStock(album.Id, album.Stock);

        var order = new Order
        {
            AlbumId = album.Id,
            Quantity = request.Quantity,
            CustomerEmail = request.CustomerEmail,
            TotalAmount = Math.Round(album.Price * request.Quantity * (1m - discount), 2),
            Status = OrderStatus.Paid,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order;
    }
}
