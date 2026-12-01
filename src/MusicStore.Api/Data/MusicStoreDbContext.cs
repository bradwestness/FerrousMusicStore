using Ferrous.EntityFrameworkCore;
using Ferrous.Results;
using Microsoft.EntityFrameworkCore;
using MusicStore.Domain;

namespace MusicStore.Api.Data;

/// <summary>EF Core SQLite database context with automatic Ferrous refined-type and [Newtype] conventions.</summary>
public sealed class MusicStoreDbContext(DbContextOptions<MusicStoreDbContext> options) : DbContext(options)
{
    public DbSet<Album> Albums => Set<Album>();

    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder
            .UseFerrousConventions()
            .UseFerrousNewtypes<AlbumId>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Album>(e => e.HasKey(a => a.Id));
        modelBuilder.Entity<Order>(e =>
        {
            e.HasKey(o => o.Id);
            e.Property(o => o.Id).ValueGeneratedNever();
        });
    }

    /// <summary>Seeds the catalog with classic albums if empty.</summary>
    public static async Task SeedAsync(MusicStoreDbContext db)
    {
        if (await db.Albums.AnyAsync())
        {
            return;
        }

        db.Albums.AddRange(
            new Album
            {
                Id = new AlbumId(1),
                ArtistId = new ArtistId(10),
                GenreId = new GenreId(1),
                Title = RequireTitle("Kind of Blue"),
                Price = 14.99m,
                Stock = 5,
            },
            new Album
            {
                Id = new AlbumId(2),
                ArtistId = new ArtistId(11),
                GenreId = new GenreId(1),
                Title = RequireTitle("A Love Supreme"),
                Price = 15.99m,
                Stock = 3,
            },
            new Album
            {
                Id = new AlbumId(3),
                ArtistId = new ArtistId(12),
                GenreId = new GenreId(2),
                Title = RequireTitle("Abbey Road"),
                Price = 18.99m,
                Stock = 8,
            });

        await db.SaveChangesAsync();
    }

    private static NonEmptyString RequireTitle(string raw)
    {
        return NonEmptyString.TryCreate(raw).Match(
            some => some,
            () => throw new InvalidOperationException($"Invalid seed title '{raw}'."));
    }
}
