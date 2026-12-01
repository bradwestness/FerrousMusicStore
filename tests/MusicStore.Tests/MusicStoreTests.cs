using System.Net;
using System.Net.Http.Json;
using Ferrous.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MusicStore.Api.Data;
using MusicStore.Api.Services;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

public sealed class MusicStoreTests
{
    [Fact]
    public async Task EndToEndHttpPipelineAndOpenApiWorkTogether()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<MusicStoreDbContext>(opt => opt.UseSqlite(connection));
        builder.Services.AddSingleton<InventoryCache>();
        builder.Services.AddScoped<StoreService>();
        builder.Services.AddOpenApi(options => options.AddFerrousOpenApi());

        await using WebApplication app = builder.Build();
        using (IServiceScope scope = app.Services.CreateScope())
        {
            MusicStoreDbContext db = scope.ServiceProvider.GetRequiredService<MusicStoreDbContext>();
            await db.Database.EnsureCreatedAsync();
            await MusicStoreDbContext.SeedAsync(db);
        }

        app.MapOpenApi();
        var api = app.MapGroup("/api").WithFerrousResults();
        api.MapGet("/albums/{id}", (AlbumId id, StoreService svc, CancellationToken ct) => svc.FindAlbumAsync(id, ct))
            .Produces<Album>(StatusCodes.Status200OK);
        api.MapGet("/catalog/summary", (StoreService svc, CancellationToken ct) => svc.GetCatalogSummaryAsync(ct));
        api.MapPost("/orders", async (CheckoutRequest req, StoreService svc, CancellationToken ct) =>
            (await svc.CheckoutAsync(req, ct)).ToProblemResult(
                statusCodeSelector: err => err.Match(
                    onAlbumNotFound: _ => StatusCodes.Status404NotFound,
                    onOutOfStock: (_, _, _) => StatusCodes.Status409Conflict,
                    onInvalidPromoCode: _ => StatusCodes.Status422UnprocessableEntity,
                    onPaymentDeclined: _ => StatusCodes.Status402PaymentRequired,
                    onValidationFailed: _ => StatusCodes.Status400BadRequest),
                titleSelector: err => err.FormatError()));

        await app.StartAsync();
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage okAlbum = await client.GetAsync("/api/albums/1");
        Assert.Equal(HttpStatusCode.OK, okAlbum.StatusCode);

        using HttpResponseMessage missingAlbum = await client.GetAsync("/api/albums/999");
        Assert.Equal(HttpStatusCode.NotFound, missingAlbum.StatusCode);

        using HttpResponseMessage summaryResp = await client.GetAsync("/api/catalog/summary");
        Assert.Equal(HttpStatusCode.OK, summaryResp.StatusCode);
        string summaryJson = await summaryResp.Content.ReadAsStringAsync();
        Assert.Contains("\"albumCount\":3", summaryJson, StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage orderOk = await client.PostAsJsonAsync(
            "/api/orders",
            new CheckoutRequest(new AlbumId(1), 2, "miles@jazz.fm", new PromoCode("JAZZ10")));
        Assert.Equal(HttpStatusCode.OK, orderOk.StatusCode);

        using HttpResponseMessage orderConflict = await client.PostAsJsonAsync(
            "/api/orders",
            new CheckoutRequest(new AlbumId(1), 99, "miles@jazz.fm"));
        Assert.Equal(HttpStatusCode.Conflict, orderConflict.StatusCode);

        using HttpResponseMessage openApi = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        string openApiJson = await openApi.Content.ReadAsStringAsync();
        Assert.Contains("\"minLength\": 1", openApiJson, StringComparison.Ordinal);

        await app.StopAsync();
    }
}
