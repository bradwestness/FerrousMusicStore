using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Api.Services;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

public sealed class MusicStoreTests
{
    [Fact]
    public async Task CheckoutWithStronglyTypedIdsReducesStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        DbContextOptions<MusicStoreDbContext> options = new DbContextOptionsBuilder<MusicStoreDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new MusicStoreDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await MusicStoreDbContext.SeedAsync(db);

        var cache = new InventoryCache();
        var svc = new StoreService(db, cache);

        var orderResult = await svc.CheckoutAsync(new CheckoutRequest(new AlbumId(1), 2, "miles@jazz.fm", new PromoCode("JAZZ10")));
        Assert.True(orderResult.IsOk);
        Order order = orderResult.Match(ok => ok, err => throw new InvalidOperationException(err.FormatError()));
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(26.98m, order.TotalAmount);

        var remaining = await svc.FindAlbumAsync(new AlbumId(1));
        Assert.True(remaining.IsSome);
        Assert.Equal(3, remaining.Match(a => a.Stock, () => -1));
    }
}
