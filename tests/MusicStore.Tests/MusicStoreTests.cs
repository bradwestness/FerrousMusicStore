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
    public async Task VanillaCheckoutSucceedsAndThrowsOnErrors()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        DbContextOptions<MusicStoreDbContext> options = new DbContextOptionsBuilder<MusicStoreDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new MusicStoreDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await MusicStoreDbContext.SeedAsync(db);

        var svc = new StoreService(db, new InventoryCache());

        Album? album = await svc.FindAlbumAsync(1);
        Assert.NotNull(album);
        Assert.Equal("Kind of Blue", album.Title);

        Order order = await svc.CheckoutAsync(new CheckoutRequest(1, 2, "miles@jazz.fm", "JAZZ10"));
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(26.98m, order.TotalAmount);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            svc.CheckoutAsync(new CheckoutRequest(999, 1, "miles@jazz.fm")));
    }
}
