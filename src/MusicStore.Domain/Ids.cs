using Ferrous;

namespace MusicStore.Domain;

/// <summary>Strongly-typed album identifier (prevents swapping with ArtistId or OrderId).</summary>
[Newtype(typeof(int))]
public readonly partial struct AlbumId;

/// <summary>Strongly-typed artist identifier.</summary>
[Newtype(typeof(int))]
public readonly partial struct ArtistId;

/// <summary>Strongly-typed genre identifier.</summary>
[Newtype(typeof(int))]
public readonly partial struct GenreId;

/// <summary>Strongly-typed order identifier.</summary>
[Newtype(typeof(int))]
public readonly partial struct OrderId;

/// <summary>Validated customer email address.</summary>
[Newtype(typeof(string))]
public readonly partial struct CustomerEmail
{
    private static bool TryValidate(string value, out string error)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains('@', StringComparison.Ordinal))
        {
            error = "Customer email must be a non-empty address containing '@'.";
            return false;
        }

        error = string.Empty;
        return true;
    }
}

/// <summary>Optional promotional discount code.</summary>
[Newtype(typeof(string))]
public readonly partial struct PromoCode;
