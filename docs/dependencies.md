# Dependencies

Every SDK, CLI and login needed to build, test and ship dcli. `make deps` checks each row.

| Tool | Version | Why | Check | Install | Auth check |
|---|---|---|---|---|---|
| .NET SDK | 10.0.400+ (`global.json`, `latestPatch`) | build, test, format, pack | `dotnet --version` | `brew install --cask dotnet-sdk` | — |
| OpenSpec CLI | 2.x | validate and archive changes | `openspec --version` | `npm install -g @fission-ai/openspec` | — |
| GitHub CLI | any | open PRs, watch CI | `gh --version` | `brew install gh` | `gh auth status` → `gh auth login` |
