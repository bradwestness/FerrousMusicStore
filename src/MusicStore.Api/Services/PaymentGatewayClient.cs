using System.Text.Json.Serialization;
using Ferrous.Concurrency;
using Ferrous.Http;
using Ferrous.Results;
using MusicStore.Domain;

namespace MusicStore.Api.Services;

/// <summary>Cached OAuth bearer token for the payment gateway.</summary>
public readonly record struct GatewayToken(string AccessToken, DateTimeOffset ExpiresAtUtc)
{
    public static GatewayToken Empty => new(string.Empty, DateTimeOffset.MinValue);

    public bool IsExpired(TimeProvider clock) =>
        string.IsNullOrEmpty(AccessToken) || clock.GetUtcNow() >= ExpiresAtUtc;
}

/// <summary>AOT-serializable payment authorization request.</summary>
public sealed record PaymentAuthRequest(int OrderId, decimal Amount, string CustomerEmail);

/// <summary>AOT-serializable payment authorization receipt.</summary>
public sealed record PaymentAuthResponse(string ReceiptId);

/// <summary>Source-generated JSON metadata context (prevents <c>FE0446</c> reflection JSON).</summary>
[JsonSerializable(typeof(PaymentAuthRequest))]
[JsonSerializable(typeof(PaymentAuthResponse))]
public sealed partial class PaymentJsonContext : JsonSerializerContext;

/// <summary>
/// Exception-free payment gateway client combining <see cref="AsyncMutex{T}"/> (safe locking
/// across <c>await</c>), <see cref="TimeProvider"/> (no ambient <c>DateTime.UtcNow</c>),
/// and <c>Ferrous.Http</c> NativeAOT JSON calls.
/// </summary>
public sealed class PaymentGatewayClient(HttpClient http, TimeProvider? clock = null) : IDisposable
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly AsyncMutex<GatewayToken> _token = new(GatewayToken.Empty);

    /// <summary>Returns a valid gateway token, refreshing safely under <see cref="AsyncMutex{T}"/>.</summary>
    public async ValueTask<GatewayToken> GetValidTokenAsync(CancellationToken ct = default)
    {
        using var guard = await _token.LockAsync(ct);
        if (guard.Value.IsExpired(_clock))
        {
            await Task.Yield();
            guard.Value = new GatewayToken(
                AccessToken: "tok_live_ferrous",
                ExpiresAtUtc: _clock.GetUtcNow().AddMinutes(15));
        }

        return guard.Value;
    }

    /// <summary>Authorizes a payment over HTTP using <c>Ferrous.Http</c> and maps <see cref="HttpError"/> to <see cref="StoreError"/>.</summary>
    public async Task<Result<PaymentAuthResponse, StoreError>> AuthorizeAsync(
        PaymentAuthRequest request,
        CancellationToken ct = default)
    {
        _ = await GetValidTokenAsync(ct);

        Result<PaymentAuthResponse, HttpError> response = await http.PostResultAsync(
            "/payments/authorize",
            request,
            PaymentJsonContext.Default.PaymentAuthRequest,
            PaymentJsonContext.Default.PaymentAuthResponse,
            ct);

        return response.MapErr(static err => StoreError.PaymentDeclined(err.FormatError()));
    }

    /// <inheritdoc />
    public void Dispose() => _token.Dispose();
}
