# packaging Specification

## Purpose

Defines how dcli's NuGet packages are produced: what debugging metadata they carry and which supply-chain
checks the build enforces before anything is packed.

## Requirements

### Requirement: Packages carry Source Link metadata
The `dcli` and `Dcli.Testing` packages SHALL ship with a symbol package and Source Link metadata that
maps their sources to the public GitHub repository, so a consumer can step into dcli source in a
debugger.

#### Scenario: Packed library maps sources to GitHub
- **WHEN** `dotnet pack -c Release` builds the `dcli` package
- **THEN** a `.snupkg` is produced alongside the `.nupkg`
- **AND** the assembly's PDB contains a Source Link document map pointing at the GitHub repository

### Requirement: Restore rejects known-vulnerable dependencies
The build SHALL fail at restore when any direct or transitive NuGet dependency of a dcli project has a
known vulnerability of moderate severity or higher, rather than warning and continuing.

#### Scenario: Clean dependency graph restores
- **WHEN** `dotnet restore` runs on the solution and no dependency matches a published advisory
- **THEN** restore succeeds with no `NU1901`–`NU1904` diagnostics

#### Scenario: Vulnerable dependency stops the build
- **WHEN** a dependency of a dcli project matches a published advisory of moderate severity or higher
- **THEN** restore fails with the corresponding `NU190x` error and no build output is produced
