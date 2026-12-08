# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Repository hygiene guardrails: strict Roslyn analysis (`AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`), code metrics (`CA1502`/`CA1505`/`CA1506`), 500-line file-size gate (`scripts/check-file-sizes.sh`), `dotnet format` CI enforcement, Dependabot configuration, governance documentation, and the per-repo `review-loop` skill.

## Chapters 01–11

- Complete 11-chapter Music Store case study (`chapter-01-vanilla` through `chapter-11-web-pedantic-audit`) demonstrating Ferrous ownership, newtypes, discriminated unions, error handling, RAII, zero-allocation pricing, fearless concurrency, async safety, linear typestates, and ASP.NET Core / EF Core / OpenAPI integration.
