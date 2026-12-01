using Ferrous.Concurrency;
using Ferrous.EntityFrameworkCore;
using Ferrous.Guard;
using Ferrous.Results;
using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>Snapshot of store catalog and order metrics gathered via structured concurrency.</summary>
public sealed record CatalogSummary(int AlbumCount, int TotalStock, int OrderCount);

/// <summary>
/// Exception-free store service combining <see cref="Result{T, TError}"/>, <see cref="Mutex{T}"/>,
/// <see cref="ScopeGuard"/> rollback, and structured <see cref="TaskScope"/> fan-out.
/// </summary>
public sealed class StoreService(MusicStoreDbContext db, InventoryCache cache)
{
    private static readonly Mutex<int> NextOrderId = new(1000);

    /// <summary>Finds an album by its strongly-typed ID without returning <see langword="null"/>.</summary>
    public Task<Option<Album>> FindAlbumAsync(AlbumId id, CancellationToken ct = default)
    {
        return db.Albums.FirstOrOptionAsync(a => a.Id == id, ct);
    }

    /// <summary>
    /// Computes a catalog summary using structured concurrency (<see cref="TaskScope"/>) so all
    /// child tasks are guaranteed to complete or cancel before returning.
    /// </summary>
    public async Task<CatalogSummary> GetCatalogSummaryAsync(CancellationToken ct = default)
    {
        List<Album> albums = await db.Albums.AsNoTracking().ToListAsync(ct);
        int orderCount = await db.Orders.CountAsync(ct);

        int albumCount = 0;
        int totalStock = 0;

        await using (var scope = new TaskScope(ct))
        {
            _ = scope.Spawn(_ =>
            {
                albumCount = albums.Count;
                return Task.CompletedTask;
            });

            _ = scope.Spawn(_ =>
            {
                int sum = 0;
                foreach (Album album in albums)
                {
                    sum += album.Stock;
                }

                totalStock = sum;
                return Task.CompletedTask;
            });
        }

        return new CatalogSummary(albumCount, totalStock, orderCount);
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

        int id;
        using (var idGuard = NextOrderId.Lock())
        {
            id = ++idGuard.Value;
        }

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
