# Tasks

## 1. Bump Source Link and restore the gates

- [x] 1.1 Change `Microsoft.SourceLink.GitHub` from 8.0.0 to 10.0.404 in `src/Dcli/Dcli.csproj` and `src/Dcli.Testing/Dcli.Testing.csproj`; verify `dotnet restore` succeeds with no `NU190x` diagnostics
- [x] 1.2 Run `dotnet list package --vulnerable --include-transitive` across the solution; verify it reports no vulnerable packages
- [x] 1.3 Run `make gates`; verify `BUILD_EXIT:0`, `TEST_EXIT:0`, `FORMAT_EXIT:0` and `VALIDATE_EXIT:0`

## 2. Verify packaging and record the fix

- [x] 2.1 Run `dotnet pack -c Release` for `src/Dcli` and `src/Dcli.Testing`; verify each produces a `.nupkg` and `.snupkg`, and the packed PDB carries a Source Link map to the GitHub repository
- [x] 2.2 Add a `### Security` entry to `CHANGELOG.md` `[Unreleased]` naming GHSA-23fw-v26w-5fgq and the SourceLink bump; verify `make format` still passes
- [x] 2.3 Carry the `global.json` SDK bump to 10.0.400 (made by Emmz): update the .NET SDK row in `docs/dependencies.md` and the `make deps` version check to 10.0.400+; verify `make deps` prints `DEPS_EXIT:0` with SDK 10.0.404 and that the check rejects a 10.0.3xx version string

## 3. Harden Makefile change discovery

- [ ] 3.1 Rewrite `validate` and `changes` in `Makefile` to loop over `openspec/changes/*/` inside the shell, skip `archive`, and quote every name, so no folder name is ever pasted into recipe text; remove the `CHANGES` make variable; verify `make validate` and `make changes` list and validate `fix-sourcelink-nu1902`
- [ ] 3.2 Verify a hostile folder name is inert: create `openspec/changes/x;touch pwned/` (or equivalent) in a scratch copy, run `make changes` and `make validate`, and confirm no `pwned` file appears; remove the folder afterwards
