using Ferrous.Concurrency;
using Ferrous.Results;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>
/// Data-owning inventory cache backed by <see cref="Mutex{T}"/>.
/// Eliminates raw <c>lock</c> blocks — it is impossible to read or mutate the dictionary without holding the guard.
/// </summary>
public sealed class InventoryCache
{
    private readonly Mutex<Dictionary<AlbumId, int>> _stock = new([]);

    /// <summary>Updates the cached stock level for <paramref name="albumId"/>.</summary>
    public void SetStock(AlbumId albumId, int count)
    {
        using var guard = _stock.Lock();
        guard.Value[albumId] = count;
    }

    /// <summary>Reads the cached stock level for <paramref name="albumId"/> as an <see cref="Option{T}"/>.</summary>
    public Option<int> GetStock(AlbumId albumId)
    {
        using var guard = _stock.Lock();
        return guard.Value.TryGetValue(albumId, out int count)
            ? Option.Some(count)
            : Option.None<int>();
    }

    /// <summary>Atomically reserves <paramref name="quantity"/> units if sufficient stock is cached.</summary>
    public bool TryReserve(AlbumId albumId, int quantity)
    {
        using var guard = _stock.Lock();
        if (!guard.Value.TryGetValue(albumId, out int current) || current < quantity)
        {
            return false;
        }

        guard.Value[albumId] = current - quantity;
        return true;
    }
}

/// <summary>
/// Read-heavy promo discount cache backed by <see cref="RwLock{T}"/>.
/// Allows many concurrent readers while guaranteeing exclusive writer access.
/// </summary>
public sealed class PromoCatalogCache : IDisposable
{
    private readonly RwLock<Dictionary<string, decimal>> _promos = new(
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["JAZZ10"] = StoreConfiguration.JazzDiscountRate,
        });

    /// <summary>Looks up a promo code discount rate under a shared read lock.</summary>
    public Option<decimal> TryGetDiscount(PromoCode code)
    {
        using var guard = _promos.Read();
        return guard.Value.TryGetValue(code.Value, out decimal rate)
            ? Option.Some(rate)
            : Option.None<decimal>();
    }

    /// <summary>Registers or updates a promo code under an exclusive write lock.</summary>
    public void Upsert(PromoCode code, decimal discountRate)
    {
        using var guard = _promos.Write();
        guard.Value[code.Value] = discountRate;
    }

    /// <inheritdoc />
    public void Dispose() => _promos.Dispose();
}
