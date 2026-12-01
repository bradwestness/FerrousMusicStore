using Ferrous;

namespace MusicStore.Domain;

/// <summary>
/// Exhaustive, zero-boxing discriminated union of all domain errors in the Music Store.
/// Replaces <see cref="KeyNotFoundException"/>, <see cref="ArgumentException"/>, and
/// <see cref="InvalidOperationException"/> with compile-time exhaustiveness checking.
/// </summary>
[DiscriminatedUnion]
public readonly partial struct StoreError
{
    /// <summary>The requested album does not exist in the catalog.</summary>
    [ErrorMessage("Album {id} was not found.")]
    public static partial StoreError AlbumNotFound(AlbumId id);

    /// <summary>Requested quantity exceeds current inventory.</summary>
    [ErrorMessage("Album '{title}' only has {available} copies left in stock (requested {requested}).")]
    public static partial StoreError OutOfStock(string title, int available, int requested);

    /// <summary>The supplied promo code is not recognized or has expired.</summary>
    [ErrorMessage("Unknown or expired promo code '{code}'.")]
    public static partial StoreError InvalidPromoCode(string code);

    /// <summary>Payment authorization was declined.</summary>
    [ErrorMessage("Payment declined: {reason}")]
    public static partial StoreError PaymentDeclined(string reason);

    /// <summary>Input validation failed.</summary>
    [ErrorMessage("Validation failed: {message}")]
    public static partial StoreError ValidationFailed(string message);
}
