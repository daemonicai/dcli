# Tasks

## 1. Housekeeping

- [ ] 1.1 Commit the pre-existing deletion of `.claude/commands/opsx/*` and `.claude/skills/openspec-*` (8 files) as this section's commit; verify `git status --short` shows no remaining ` D .claude/` lines

## 2. Overflow never commits an open live block

- [ ] 2.1 In `ScrollbackModel.PrePaint`, stop the overflow loop at the first `LiveBlock` that is not committed, and set `LiveWindowRows` to the last `maxHeight` rows of what remains; verify with new `ScrollbackModelTests` that an open block taller than the window is still in the live list and the window shows its newest rows
- [ ] 2.2 Add `ScrollbackModelTests` for: objects before an open block still commit on overflow; objects appended after an open block stay behind it; zero-height window keeps the block and shows no rows; verify each asserts `NewlyCommittedRows` and `LiveWindowRows` content
- [ ] 2.3 Add `ScrollbackModelTests` for updates after overflow: `AppendText` text appears at the bottom of the window, `SetContent` shows the replacement's newest rows, and `Commit` emits every row of the final content exactly once in order; verify by comparing emitted rows to the block's full render
- [ ] 2.4 Add the pressure valve in `PrePaint`: when rows behind the first open block are ≥ 1 and ≥ `maxHeight`, commit that block and continue; verify with `ScrollbackModelTests` that an abandoned block plus a screenful of later lines emits the block then the overflow in order, that its handle is inert afterwards, and that fewer trailing rows leave it open
- [ ] 2.5 Make inserting a new live block commit every earlier open live block first (loop-thread command path); verify with a test that the earlier block's content reaches `NewlyCommittedRows` before the new block's and its later `AppendText` is a no-op
- [ ] 2.6 Update the XML docs on `ILiveBlock` (`src/Dcli/ScrollbackSurface.cs`) and the `ScrollbackModel` / `LiveBlock` remarks to describe the bottom-anchored overflow; verify `make build` is clean

## 3. AppendText newlines break lines

- [ ] 3.1 Change `LiveBlock.Render` to split accumulated text on `\n`, trim a trailing `\r` from each piece, and wrap each piece as its own `Line`; verify with `ScrollbackModelTests` (or a `LiveBlock` test) for `"first\nsecond"`, a break split across three appends, `\r\n`, and a trailing `\n`
- [ ] 3.2 Verify other control characters in appended text are still sanitized, with a test appending text containing an ESC sequence and a tab alongside a newline

## 4. Headless regression, docs and changelog

- [ ] 4.1 Add a `HeadlessTerminalTests` regression reproducing issue #14 (100×30, `BeginLive`, 10 short lines, ~400 words, then `"\nline 51"`): verify `line 51` is in the live window, and after `Commit` the scrollback holds the full text once with `line 51` last
- [ ] 4.2 Update `docs/scrollback.md` (live block stays live while open; overflow shows the newest rows; top is scrollable after commit; always `Commit` on every path, including errors and cancellation; the two safety valves) and `docs/api-reference.md`; verify the documented `AppendText` newline behaviour matches the tests
- [ ] 4.3 Add `CHANGELOG.md` `[Unreleased]` entries: `### Fixed` for issue #14 and `### Changed` **BREAKING (behavioural)** for `AppendText` newlines; verify `make gates` → `GATES_EXIT:0`

## Workflow follow-up

- Open a PR that closes #14.
- After release, tell dmon-core-next the version that carries the fix.
