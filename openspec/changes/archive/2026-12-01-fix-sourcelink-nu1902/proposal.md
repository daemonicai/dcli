# Proposal

## Why

`dotnet build`, `dotnet test` and `dotnet format` all fail at restore with `NU1902` (a NuGet audit
warning, made an error by `TreatWarningsAsErrors`). `Microsoft.SourceLink.GitHub` 8.0.0 — referenced by
`src/Dcli` and `src/Dcli.Testing` — pulls in `Microsoft.Build.Tasks.Git` 8.0.0, which advisory
GHSA-23fw-v26w-5fgq (CVE-2026-62900, .NET information disclosure, published 2026-09-08) marks as
vulnerable with no patched 8.x release. Every gate is red until the reference moves.

## What Changes

- Bump `Microsoft.SourceLink.GitHub` from 8.0.0 to 10.0.404 in `src/Dcli/Dcli.csproj` and
  `src/Dcli.Testing/Dcli.Testing.csproj`. 10.0.404 is outside every vulnerable range in the advisory.
- Harden the `Makefile`'s `validate` and `changes` targets so folder names under `openspec/changes/`
  are never expanded into shell recipe text (flagged by an automated security review: a crafted folder
  name could run commands when a gate runs).
- Record the fix under `### Security` in `CHANGELOG.md` `[Unreleased]`.
- No public API change. The reference stays `PrivateAssets="All"`, so consumers of the `dcli` and
  `Dcli.Testing` packages gain no new dependency.

## Capabilities

### New Capabilities

- `packaging`: how dcli's NuGet packages are built — Source Link metadata for debugging into dcli
  source, and a restore that fails on any dependency with a known vulnerability.

### Modified Capabilities

None.

## Impact

- **Code:** two `.csproj` files, `CHANGELOG.md`. No source changes.
- **Build:** restore, build, test and format go green again; `make gates` reaches its real result.
- **Packages:** `.nupkg`/`.snupkg` contents unchanged apart from the Source Link tooling version used
  to produce them.
- **CI:** `ci.yml` and `release.yml` install `10.0.x` SDKs; SourceLink 10.0.404 runs on any 10.0 SDK.
