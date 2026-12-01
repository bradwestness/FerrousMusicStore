using Ferrous.EntityFrameworkCore;
using Ferrous.Results;
using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>
/// Store service upgraded with <see cref="Option{T}"/> lookups (no <see langword="null"/> returns).
/// Checkout transitions from exceptions to <see cref="Result{T, TError}"/> in Chapter 5.
/// </summary>
public sealed class StoreService(MusicStoreDbContext db, InventoryCache cache)
{
    private int _nextOrderId = 1000;

    public Task<Option<Album>> FindAlbumAsync(AlbumId id, CancellationToken ct = default)
    {
        return db.Albums.FirstOrOptionAsync(a => a.Id == id, ct);
    }

    public async Task<Order> CheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
    {
        if (!NonZero<int>.TryCreate(request.Quantity).TryGetValue(out NonZero<int> qty) || qty.Value < 0)
        {
            throw new ArgumentException("Quantity must be positive.", nameof(request));
        }

        if (!CustomerEmail.TryCreate(request.CustomerEmail, out CustomerEmail email, out string emailErr))
        {
            throw new ArgumentException(emailErr, nameof(request));
        }

        Album? album = await db.Albums.FirstOrDefaultAsync(a => a.Id == request.AlbumId, ct);
        if (album is null)
        {
            throw new KeyNotFoundException($"Album {request.AlbumId} was not found.");
        }

        if (album.Stock < qty.Value)
        {
            throw new InvalidOperationException($"Album '{album.Title}' only has {album.Stock} left in stock.");
        }

        decimal discount = request.PromoCode is { Value: "JAZZ10" } ? 0.10m : 0m;
        if (request.PromoCode is { Value.Length: > 0 } && discount == 0m)
        {
            throw new ArgumentException($"Unknown promo code '{request.PromoCode.Value.Value}'.", nameof(request));
        }

        album.Stock -= qty.Value;
        cache.SetStock(album.Id, album.Stock);

        int id = Interlocked.Increment(ref _nextOrderId);
        var order = new Order
        {
            Id = new OrderId(id),
            AlbumId = album.Id,
            Quantity = qty,
            CustomerEmail = email,
            TotalAmount = Math.Round(album.Price * qty.Value * (1m - discount), 2),
            Status = OrderStatus.Paid,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order;
    }
}
