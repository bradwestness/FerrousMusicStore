<p align="center">
  <img src="https://raw.githubusercontent.com/bradwestness/FerrousMusicStore/main/assets/logo.png" alt="Ferrous Music Store Logo" width="128" height="128" />
</p>

# Ferrous Music Store

A hands-on, chapter-by-chapter case study porting the classic **.NET Music Store** web application from vanilla C# to **Rust-grade compile-time safety** with [Ferrous](https://ferrous.westness.cc/) — structured in the pedagogical order of *[The Rust Programming Language](https://rust-book.cs.brown.edu/)* (Brown University edition).

Every chapter introduces a real Music Store feature, exposes classic .NET antipatterns (use-after-move, escaping borrows, lock-order deadlocks, `DbContext` thread races, lock-across-`await`, premature disposal, `ValueTask` UB, typestate leaks), fixes them with Ferrous, and locks in the **"broken code fails to compile"** proof with `CompileAssert.Fails`.

## Chapter Tags (Aligned with *The Rust Programming Language*)

Check out any git tag to explore the codebase at that exact chapter:

| Tag | Chapter | Rust Book Parallel | What Changes |
| :--- | :--- | :--- | :--- |
| `chapter-01-vanilla` | **1. Vanilla C# Baseline** | Ch. 1–3 *Getting Started* | Raw `int` IDs, `string` emails, `null` returns, throwing checkout, `lock (_gate)`, mutable `OrderStatus` enum |
| `chapter-02-ownership-borrowing` | **2. Ownership, Moves & Borrowing** | Ch. 4 *Understanding Ownership* | Audio preview buffer handoff & cart merge with `[Consuming]`, `[Borrow]`, `[BorrowMut]`; `CompileAssert` proofs for `FE0200`–`FE0204` |
| `chapter-03-structs-newtypes-builders` | **3. Structs, Newtypes & Builders** | Ch. 5 *Using Structs* | `[Newtype]` (`AlbumId`, `ArtistId`, `GenreId`, `OrderId`, `CustomerEmail`, `PromoCode`), `NonEmptyString`, `NonZero<int>`, `[TypedBuilder]` (`ShipmentRequest`), `[NoDefault]` (`FE0404`), EF Core `UseFerrousNewtypes()` |
| `chapter-04-enums-matching` | **4. Enums & Pattern Matching** | Ch. 6 & 19 *Enums & Matching* | Zero-boxing `[DiscriminatedUnion]` `StoreError`, `Option<T>`, `[TryFromEnum]` `ShippingTier`, exhaustive `switch` (`FE0400`), eliminating `!` (`FE0406`) |
| `chapter-05-collections-errors` | **5. Collections & Error Handling** | Ch. 8–9 *Collections & Errors* | `NonEmptyList<CartItem>`, `Result<T, StoreError>`, `CheckedMath`, `[MustUse]` (`FE0001`), `FirstOrErrAsync` / `FirstOrOptionAsync` |
| `chapter-06-lifetimes-raii` | **6. Lifetimes & RAII** | Ch. 10 & 15 *Lifetimes & Smart Pointers* | `ScopeGuard.Defer` inventory rollback, `OnceLock<T>` / `LazyLock<T>` store config, `FE0504` disposed-before-await & `ArrayPool` leak proofs |
| `chapter-07-zero-alloc-testing` | **7. Zero-Alloc & Testing** | Ch. 11 & 13 *Tests, Iterators & Closures* | `[NoAlloc]` pricing engine verified with `AllocAssert.Zero`, `PropAssert.ForAll` / `ForAllAsync`, `Result`/`Option` assertions |
| `chapter-08-fearless-concurrency` | **8. Fearless Concurrency** | Ch. 16 *Fearless Concurrency* | `Mutex<T>`, `RwLock<T>`, `TypedChannel<FulfillmentJob>`, `TaskScope`; `CompileAssert` proofs for `FE0500` (`!Send` `DbContext`), `FE0501` (mutable static), `FE0503` (detached `Task.Run`), and **`FE0505` (lock-order deadlock cycle)** |
| `chapter-09-async-safety` | **9. Async / Await Safety & HTTP** | Ch. 17 *Fundamentals of Async* | `AsyncMutex<GatewayToken>` OAuth refresh, `Ferrous.Http` payment gateway client; `CompileAssert` proofs for `FE0502` (lock across `await`), `FE0506` (dropped `CancellationToken`), `FE0507` (`ValueTask` UB), `FE0508` (uncancellable loop), `FE0407`–`FE0409` |
| `chapter-10-typestate-checkout` | **10. Encoding State as Types** | Ch. 18 *State Pattern → Typestates* | Linear `[Typestate]` `DraftCart` → `ReservedOrder` → `PaidOrder` / `CancelledOrder` with compile-time leak & double-charge prevention (`FE0300`–`FE0303`) |
| `chapter-11-web-pedantic-audit` | **11. Web, OpenAPI, Pedantic & Audit** | Ch. 12 & 14 *I/O Project & Tooling* | `Ferrous.AspNetCore` (`.WithFerrousResults()`, `.AddFerrousOpenApi()`), `TimeProvider` promo expiration, `[Instrument]` spans, `<FerrousPedantic>true</FerrousPedantic>`, and `TestServer` end-to-end verification |

## Running

```bash
dotnet test
dotnet run --project src/MusicStore.Api/MusicStore.Api.csproj
```
