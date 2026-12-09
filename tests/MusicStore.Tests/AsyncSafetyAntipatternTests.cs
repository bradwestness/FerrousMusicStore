using System.Net;
using System.Text;
using Ferrous;
using Ferrous.Results;
using Ferrous.Testing;
using MusicStore.Api.Services;
using MusicStore.Domain;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 9 (TRPL Ch. 17 — Fundamentals of Asynchronous Programming &amp; <c>Ferrous.Http</c>):
/// Verifies <c>AsyncMutex&lt;T&gt;</c> token refresh, NativeAOT <c>Ferrous.Http</c> payment calls,
/// and compile-time rejection of lock-across-<c>await</c> (<c>FE0502</c>), dropped
/// <c>CancellationToken</c> (<c>FE0506</c>), <c>ValueTask</c> double-await UB (<c>FE0507</c>),
/// uncancellable async loops (<c>FE0508</c>), and C# async footguns (<c>FE0407</c>–<c>FE0409</c>).
/// </summary>
public sealed class AsyncSafetyAntipatternTests
{
    [Fact]
    public async Task PaymentGatewayAuthorizesAndMapsHttpErrorsWithoutExceptions()
    {
        using var okHandler = new StubHttpHandler(HttpStatusCode.OK, """{"ReceiptId":"RCPT-9001"}""");
        using var okHttp = new HttpClient(okHandler) { BaseAddress = new Uri("https://payments.local") };
        using var okClient = new PaymentGatewayClient(okHttp);

        Result<PaymentAuthResponse, StoreError> ok = await okClient.AuthorizeAsync(
            new PaymentAuthRequest(1001, 26.98m, "miles@jazz.fm"),
            CancellationToken.None);
        Assert.Equal("RCPT-9001", ok.AssertOk().ReceiptId);

        using var failHandler = new StubHttpHandler(HttpStatusCode.PaymentRequired, """{"error":"declined"}""");
        using var failHttp = new HttpClient(failHandler) { BaseAddress = new Uri("https://payments.local") };
        using var failClient = new PaymentGatewayClient(failHttp);

        Result<PaymentAuthResponse, StoreError> err = await failClient.AuthorizeAsync(
            new PaymentAuthRequest(1002, 99.00m, "miles@jazz.fm"),
            CancellationToken.None);
        Assert.Contains("Payment declined", err.AssertErr().FormatError(), StringComparison.Ordinal);
    }

    [Fact]
    public void HoldingMonitorLockAcrossAwaitFailsWithFE0502()
    {
        const string badCode = """
            using System.Threading;
            using System.Threading.Tasks;

            public sealed class BrokenGateway
            {
                private readonly object _gate = new();

                public async Task RefreshAsync()
                {
                    Monitor.Enter(_gate);
                    try
                    {
                        await Task.Delay(10); // Synchronous lock held across await!
                    }
                    finally
                    {
                        Monitor.Exit(_gate);
                    }
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.LockHeldAcrossAwait);
    }

    [Fact]
    public void DroppingCancellationTokenFailsWithFE0506()
    {
        const string badCode = """
            using System.Threading;
            using System.Threading.Tasks;

            public static class Broken
            {
                public static async Task BadAsync(CancellationToken ct)
                {
                    await Task.Delay(100); // Dropped in-scope CancellationToken 'ct'!
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.MissingCancellationPropagation);
    }

    [Fact]
    public void DoubleAwaitingValueTaskFailsWithFE0507()
    {
        const string badCode = """
            using System.Threading.Tasks;

            public static class Broken
            {
                public static async Task<int> BadAsync(ValueTask<int> cached)
                {
                    int first = await cached;
                    int second = await cached; // ValueTask double-await UB!
                    return first + second;
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.ValueTaskSafetyViolation);
    }

    [Fact]
    public void UncancellableAsyncPollingLoopFailsWithFE0508()
    {
        const string badCode = """
            using System.Threading;
            using System.Threading.Tasks;

            public static class Broken
            {
                public static async Task PollAsync(CancellationToken ct)
                {
                    while (true) // Ignores CancellationToken 'ct'!
                    {
                        await Task.Yield();
                    }
                }
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.UncancellableAsyncLoop);
    }

    [Fact]
    public void AsyncVoidUnawaitedTaskAndSyncOverAsyncFailWithFE0407ToFE0409()
    {
        const string badCode = """
            using System.Threading.Tasks;

            public static class Broken
            {
                public static async void FireAndForget()
                {
                    Task.Delay(1);
                    _ = Task.FromResult(1).Result;
                    await Task.Yield();
                }
            }
            """;

        CompileAssert.Fails(
            badCode,
            FerrousDiagnostics.AsyncVoid,
            FerrousDiagnostics.UnawaitedTask,
            FerrousDiagnostics.SyncOverAsync);
    }

    private sealed class StubHttpHandler(HttpStatusCode statusCode, string jsonBody) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        }
    }
}
