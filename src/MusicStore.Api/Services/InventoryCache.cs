namespace MusicStore.Api.Services;

/// <summary>
/// Vanilla C# thread-safe inventory cache using a raw <c>lock (_gate)</c>.
/// Replaced by data-owning <c>Mutex&lt;T&gt;</c> in Lesson 5.
/// </summary>
public sealed class InventoryCache
{
    private readonly object _gate = new();
    private readonly Dictionary<int, int> _stock = new();

    public void SetStock(int albumId, int count)
    {
        lock (_gate)
        {
            _stock[albumId] = count;
        }
    }

    public int? GetStock(int albumId)
    {
        lock (_gate)
        {
            return _stock.TryGetValue(albumId, out int count) ? count : null;
        }
    }

    public bool TryReserve(int albumId, int quantity)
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
