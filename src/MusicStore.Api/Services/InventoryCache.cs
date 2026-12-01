using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>
/// Vanilla C# inventory cache using a separate <c>Lock</c> object beside the dictionary.
/// Replaced by data-owning <c>Mutex&lt;T&gt;</c> / <c>RwLock&lt;T&gt;</c> in Chapter 8.
/// </summary>
public sealed class InventoryCache
{
    private readonly Lock _gate = new();
    private readonly Dictionary<AlbumId, int> _stock = [];

    public void SetStock(AlbumId albumId, int count)
    {
        lock (_gate)
        {
            _stock[albumId] = count;
        }
    }

    public int? GetStock(AlbumId albumId)
    {
        lock (_gate)
        {
            return _stock.TryGetValue(albumId, out int count) ? count : null;
        }
    }

    public bool TryReserve(AlbumId albumId, int quantity)
    {
        lock (_gate)
        {
            if (!_stock.TryGetValue(albumId, out int current) || current < quantity)
            {
                return false;
            }

            _stock[albumId] = current - quantity;
            return true;
        }
    }
}
