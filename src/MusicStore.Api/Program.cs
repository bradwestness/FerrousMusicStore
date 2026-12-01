using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Api.Services;
using MusicStore.Domain;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

await using var keepAliveConnection = new SqliteConnection("Data Source=:memory:");
keepAliveConnection.Open();

builder.Services.AddSingleton(keepAliveConnection);
builder.Services.AddDbContext<MusicStoreDbContext>(opt => opt.UseSqlite(keepAliveConnection));
builder.Services.AddSingleton<InventoryCache>();
builder.Services.AddScoped<StoreService>();

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    MusicStoreDbContext db = scope.ServiceProvider.GetRequiredService<MusicStoreDbContext>();
    await db.Database.EnsureCreatedAsync();
    await MusicStoreDbContext.SeedAsync(db);
}

app.MapGet("/api/albums/{id}", async (AlbumId id, StoreService svc, CancellationToken ct) =>
{
    var album = await svc.FindAlbumAsync(id, ct);
    return album.Match(
        onSome: found => Results.Ok(found),
        onNone: () => Results.NotFound());
});

app.MapPost("/api/orders", async (CheckoutRequest req, StoreService svc, CancellationToken ct) =>
{
    try
    {
        Order order = await svc.CheckoutAsync(req, ct);
        return Results.Ok(order);
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { error = ex.Message });
    }
});

app.Run();

/// <summary>Marker partial class for integration testing.</summary>
public partial class Program;
