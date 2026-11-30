using Microsoft.EntityFrameworkCore;
using MusicStore.Domain;

namespace MusicStore.Api.Data;

/// <summary>EF Core SQLite database context for the Music Store.</summary>
public sealed class MusicStoreDbContext(DbContextOptions<MusicStoreDbContext> options) : DbContext(options)
{
    public DbSet<Album> Albums => Set<Album>();

    public DbSet<Order> Orders => Set<Order>();

    /// <summary>Seeds the catalog with classic albums if empty.</summary>
    public static async Task SeedAsync(MusicStoreDbContext db)
    {
        if (await db.Albums.AnyAsync())
        {
            return;
        }

        db.Albums.AddRange(
            new Album { Id = 1, ArtistId = 10, GenreId = 1, Title = "Kind of Blue", Price = 14.99m, Stock = 5 },
            new Album { Id = 2, ArtistId = 11, GenreId = 1, Title = "A Love Supreme", Price = 15.99m, Stock = 3 },
            new Album { Id = 3, ArtistId = 12, GenreId = 2, Title = "Abbey Road", Price = 18.99m, Stock = 8 });

        await db.SaveChangesAsync();
    }
}
