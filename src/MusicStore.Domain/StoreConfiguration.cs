using Ferrous.Concurrency;

namespace MusicStore.Domain;

/// <summary>Immutable runtime settings for the music store.</summary>
public sealed record StoreSettings(string StoreName, decimal DefaultTaxRate);

/// <summary>
/// Demonstrates Rust-style <see cref="OnceLock{T}"/> and <see cref="LazyLock{T}"/> smart cells
/// for thread-safe global initialization without triggering <c>FE0501</c> (mutable static state).
/// </summary>
public static class StoreConfiguration
{
    private static readonly OnceLock<StoreSettings> CurrentSettings = new();
    private static readonly LazyLock<decimal> DefaultJazzDiscount = new(static () => 0.10m);

    /// <summary>Gets the lazily initialized default JAZZ10 discount rate.</summary>
    public static decimal JazzDiscountRate => DefaultJazzDiscount.Value;

    /// <summary>Initializes store settings once (subsequent calls return <see langword="false"/>).</summary>
    public static bool TryInitialize(StoreSettings settings) => CurrentSettings.TrySet(settings);

    /// <summary>Gets the active store settings, initializing defaults if not yet configured.</summary>
    public static StoreSettings GetOrDefault() =>
        CurrentSettings.GetOrInit(static () => new StoreSettings("Ferrous Music Store", 0.08m));
}
