using Ferrous.EntityFrameworkCore;
using Ferrous.Guard;
using Ferrous.Results;
using MusicStore.Api.Data;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>
/// Exception-free store service returning <see cref="Option{T}"/> and <see cref="Result{T, TError}"/>
/// instead of <see langword="null"/> or thrown domain exceptions.
/// </summary>
public sealed class StoreService(MusicStoreDbContext db, InventoryCache cache)
{
    private int _nextOrderId = 1000;

    /// <summary>Finds an album by its strongly-typed ID without returning <see langword="null"/>.</summary>
    public Task<Option<Album>> FindAlbumAsync(AlbumId id, CancellationToken ct = default)
    {
        return db.Albums.FirstOrOptionAsync(a => a.Id == id, ct);
    }

    /// <summary>Places an order, returning a typed <see cref="StoreError"/> on any business failure.</summary>
    public async Task<Result<Order, StoreError>> CheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
    {
        if (!NonZero<int>.TryCreate(request.Quantity).TryGetValue(out NonZero<int> qty) || qty.Value < 0)
        {
            return Result.Err<Order, StoreError>(StoreError.ValidationFailed("Quantity must be positive."));
        }

        if (!CustomerEmail.TryCreate(request.CustomerEmail, out CustomerEmail email, out string emailErr))
        {
            return Result.Err<Order, StoreError>(StoreError.ValidationFailed(emailErr));
        }

        Result<Album, StoreError> albumResult = await db.Albums.FirstOrErrAsync(
            a => a.Id == request.AlbumId,
            () => StoreError.AlbumNotFound(request.AlbumId),
            ct);

        if (!albumResult.TryGetOk(out Album? album))
        {
            return albumResult.Match(
                _ => Result.Err<Order, StoreError>(StoreError.AlbumNotFound(request.AlbumId)),
                Result.Err<Order, StoreError>);
        }

        if (album.Stock < qty.Value)
        {
            return Result.Err<Order, StoreError>(StoreError.OutOfStock(album.Title.Value, album.Stock, qty.Value));
        }

        decimal discount = request.PromoCode is { Value: "JAZZ10" } ? StoreConfiguration.JazzDiscountRate : 0m;
        if (request.PromoCode is { Value.Length: > 0 } && discount == 0m)
        {
            return Result.Err<Order, StoreError>(
                StoreError.InvalidPromoCode(request.PromoCode.Value.Value));
        }

        Order order = CommitInventory(album, qty, email, discount);
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return Result.Ok<Order, StoreError>(order);
    }

    private Order CommitInventory(Album album, NonZero<int> qty, CustomerEmail email, decimal discount)
    {
        int previousStock = album.Stock;
        using var rollback = ScopeGuard.Defer(
            (cache, album, previousStock),
            static s =>
            {
                s.album.Stock = s.previousStock;
                s.cache.SetStock(s.album.Id, s.previousStock);
            });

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

        rollback.Dismiss();
        return order;
    }
}
