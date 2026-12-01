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

app.MapGet("/api/catalog/summary", (StoreService svc, CancellationToken ct) =>
    svc.GetCatalogSummaryAsync(ct));

app.MapPost("/api/orders", async (CheckoutRequest req, StoreService svc, CancellationToken ct) =>
{
    var result = await svc.CheckoutAsync(req, ct);
    return result.Match(
        onOk: order => Results.Ok(order),
        onErr: err => Results.Problem(
            title: err.FormatError(),
            statusCode: err.Match(
                onAlbumNotFound: _ => StatusCodes.Status404NotFound,
                onOutOfStock: (_, _, _) => StatusCodes.Status409Conflict,
                onInvalidPromoCode: _ => StatusCodes.Status422UnprocessableEntity,
                onPaymentDeclined: _ => StatusCodes.Status402PaymentRequired,
                onValidationFailed: _ => StatusCodes.Status400BadRequest)));
});

app.Run();

/// <summary>Marker partial class for integration testing.</summary>
public partial class Program;
