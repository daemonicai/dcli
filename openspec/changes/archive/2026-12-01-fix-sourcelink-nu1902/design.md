# Design

## Context

Source Link is wired in each packable project: `PublishRepositoryUrl`, `EmbedUntrackedSources`,
`IncludeSymbols` and `SymbolPackageFormat=snupkg`, plus a direct `Microsoft.SourceLink.GitHub` 8.0.0
reference with `PrivateAssets="All"`. NuGet audit is on by default and `TreatWarningsAsErrors` (in
`Directory.Build.props`) turns `NU1902` into a restore error. There is no central package management.

## Goals / Non-Goals

**Goals:**
- Restore, build, test and format pass with NuGet audit left fully on.
- Packages keep their Source Link and symbol output.

**Non-Goals:**
- Central package management (`Directory.Packages.props`) — a separate change if wanted.
- Bumping test-only packages (`xunit`, `Microsoft.NET.Test.Sdk`, `coverlet`) unless audit flags them.
- Changing `global.json` or the CI SDK selection.

## Decisions

### Bump `Microsoft.SourceLink.GitHub` to 10.0.404

The advisory lists `Microsoft.Build.Tasks.Git` `= 8.0.0` with no patch, and vulnerable 10.x ranges up to
10.0.301 (fixed in 10.0.111 and 10.0.303). 10.0.404 is the newest 10.x on nuget.org and outside every
range. Both projects move together so they never diverge.

*Alternatives considered:*
- **Remove the reference and use the SDK-bundled Source Link** (built into the .NET 8+ SDK). Less to
  maintain, but whether the build is safe then depends on each machine's SDK patch level, and NuGet
  audit can no longer see the dependency. Rejected for being implicit.
- **Suppress `NU1902`** (`NoWarn` or `NuGetAuditSuppress`). Rejected: it hides a real advisory.
- **Bump plus central package management.** Rejected as scope creep for a security fix.

### Keep audit strict

No change to `NuGetAudit`, `NuGetAuditLevel` or `WarningsAsErrors`. The new `packaging` spec makes the
fail-on-advisory behaviour an explicit contract rather than a side effect.

## Risks / Trade-offs

- [SourceLink 10.x needs a newer SDK than 8.x] → the repo already pins SDK 10.0.300+ and CI installs
  `10.0.x`; verify with a full `make gates` and a `dotnet pack -c Release`.
- [Source Link output changes shape across major versions] → check the packed PDB still carries a
  GitHub document map (`dotnet sourcelink test` or inspecting the `.snupkg`).
- [Another advisory appears later in the test-project graph] → audit catches it at restore, which is the
  intended behaviour; it would be its own change.
