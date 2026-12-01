using Ferrous.AspNetCore;
using Ferrous.Results;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MusicStore.Api.Data;
using MusicStore.Api.Services;
using MusicStore.Domain;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

await using var keepAliveConnection = new SqliteConnection("Data Source=:memory:");
keepAliveConnection.Open();

builder.Services.AddSingleton(keepAliveConnection);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<MusicStoreDbContext>(opt => opt.UseSqlite(keepAliveConnection));
builder.Services.AddSingleton<InventoryCache>();
builder.Services.AddSingleton<PromoCatalogCache>();
builder.Services.AddSingleton<FulfillmentQueue>();
builder.Services.AddScoped<StoreService>();
builder.Services.AddOpenApi(options => options.AddFerrousOpenApi());

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    MusicStoreDbContext db = scope.ServiceProvider.GetRequiredService<MusicStoreDbContext>();
    await db.Database.EnsureCreatedAsync();
    await MusicStoreDbContext.SeedAsync(db);
}

app.MapOpenApi();

var api = app.MapGroup("/api").WithFerrousResults();

api.MapGet("/albums/{id}", (AlbumId id, StoreService svc, CancellationToken ct) =>
    svc.FindAlbumAsync(id, ct))
    .Produces<Album>(StatusCodes.Status200OK);

api.MapGet("/catalog/summary", (StoreService svc, CancellationToken ct) =>
    svc.GetCatalogSummaryAsync(ct));

api.MapPost("/orders", async (CheckoutRequest req, StoreService svc, CancellationToken ct) =>
{
    Result<Order, StoreError> result = await svc.CheckoutAsync(req, ct);
    return result.ToProblemResult(
        statusCodeSelector: err => err.Match(
            onAlbumNotFound: _ => StatusCodes.Status404NotFound,
            onOutOfStock: (_, _, _) => StatusCodes.Status409Conflict,
            onInvalidPromoCode: _ => StatusCodes.Status422UnprocessableEntity,
            onPaymentDeclined: _ => StatusCodes.Status402PaymentRequired,
            onValidationFailed: _ => StatusCodes.Status400BadRequest),
        titleSelector: err => err.FormatError());
});

app.Run();

/// <summary>Marker partial class for integration testing.</summary>
public partial class Program;
