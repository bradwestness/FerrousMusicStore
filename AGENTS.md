# AGENTS.md — FerrousMusicStore

Guidance for AI coding agents and contributors working in **FerrousMusicStore**.

## Project Overview

`FerrousMusicStore` is a chapter-by-chapter .NET case study porting the classic Music Store web application from vanilla C# to Rust-grade compile-time safety using [Ferrous](https://ferrous.westness.cc/).

- `src/MusicStore.Domain/` — Domain models, `[Newtype]` IDs, `[DiscriminatedUnion]` `StoreError`, `[TypedBuilder]` `ShipmentRequest`, `[Typestate]` checkout protocol, and `[NoAlloc]` pricing engine.
- `src/MusicStore.Api/` — Minimal ASP.NET Core web API, EF Core SQLite `MusicStoreDbContext`, `Ferrous.AspNetCore` result/OpenAPI wiring, `Ferrous.Http` payment gateway client, and `Ferrous.Concurrency` fulfillment queue/inventory cache.
- `tests/MusicStore.Tests/` — End-to-end `TestServer` tests, property/zero-alloc tests, and `CompileAssert.Fails` proofs locking in compile-time safety diagnostics (`FE*`).

## Engineering Invariants

1. **Strict build quality:** `TreatWarningsAsErrors=true`, `Nullable=enable`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, and `<FerrousPedantic>true</FerrousPedantic>` are enforced across the solution via `Directory.Build.props`.
2. **Code metrics & file-size limits:**
   - Roslyn code metrics (`CA1502` <= 20, `CA1505` >= 20, `CA1506` <= 50) are enforced on `src/` via `src/.globalconfig` and `src/CodeMetricsConfig.txt`.
   - `./scripts/check-file-sizes.sh` enforces a strict 500-line ceiling on every production source file under `src/`.
3. **Pedagogical chapter integrity:**
   - Keep `CompileAssert.Fails` tests proving that real .NET antipatterns fail to compile under Ferrous (`FE0001`, `FE0200`–`FE0204`, `FE0300`–`FE0303`, `FE0400`–`FE0409`, `FE0500`–`FE0508`).
   - Preserve `[NoAlloc]` zero-allocation guarantees verified by `AllocAssert.Zero`.
   - Keep existing `chapter-*` git tags untouched.
4. **Keep docs in sync:** Update `CHANGELOG.md` under `## [Unreleased]` for notable changes and keep `ROADMAP.md` strictly forward-looking.

## Convergent Adversarial Review (`review-loop`)

Before committing or pushing any non-trivial domain, API, concurrency, or analyzer-proof change, run `.agents/skills/review-loop/SKILL.md` via `run_workflow` using `.agents/skills/review-loop/scripts/review_loop.py` (`Cwd`: `/var/home/brad/source/repos/FerrousMusicStore`, `min_severity="high"`, `max_rounds=4`) and fix every verified `critical`/`high` finding with targeted regression tests.

## Branch & Pull Request Workflow

All changes MUST land on `main` via short-lived, semantically named Pull Requests—never commit or push directly to `main`:

1. **Create a semantically named branch off up-to-date `main`:** (`feat/<slug>`, `fix/<slug>`, `refactor/<slug>`, `perf/<slug>`, `chore/<slug>`, or `docs/<slug>`).
2. **Run all local verification gates on the branch** before opening or updating the PR.
3. **Open a Pull Request against `main`** (`gh pr create`) with a concise summary and verification notes.
4. **Wait for required CI checks** (`build-and-test`) to pass, then **squash-merge** into `main` (`gh pr merge --squash`). GitHub automatically deletes the merged remote branch. Immediately switch back to `main`, run `git pull --ff-only && git fetch --prune`, and delete the merged local branch (`git branch -D <branch>`).

## Standard Verification Commands

```bash
./scripts/check-file-sizes.sh
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
```

*(Note on Fedora Silverblue/Bazzite where `/home` symlinks to `/var/home`: run `cd "$(pwd -P)"` to the canonical path before `dotnet restore` / `dotnet build` / `dotnet test` if MSBuild reports duplicate dgspec or missing `obj/.../ref/` paths.)*
