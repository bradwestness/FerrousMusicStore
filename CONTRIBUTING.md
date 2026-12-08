# Contributing to FerrousMusicStore

Thank you for your interest in contributing to **FerrousMusicStore**!

## Prerequisites

- .NET 10 SDK (`10.0.x`)

## Local Verification

Before opening a pull request, run the full verification suite:

```bash
./scripts/check-file-sizes.sh
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
```

## Pull Request Workflow

1. Create a short-lived, semantically named branch from `main` (`feat/<slug>`, `fix/<slug>`, `refactor/<slug>`, `perf/<slug>`, `chore/<slug>`, or `docs/<slug>`).
2. Keep changes focused, well-tested, and within file-size and complexity guardrails (`AGENTS.md`).
3. Update `CHANGELOG.md` under `## [Unreleased]` for notable user-facing changes (and `ROADMAP.md` / `README.md` when applicable).
4. Open a pull request against `main` describing the motivation, changes, and verification results. All PRs are squash-merged once required CI checks pass.
