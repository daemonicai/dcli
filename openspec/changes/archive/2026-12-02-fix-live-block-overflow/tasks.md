# Tasks

## 1. Housekeeping

- [x] 1.1 Commit the pre-existing deletion of `.claude/commands/opsx/*` and `.claude/skills/openspec-*` (8 files) as this section's commit; verify `git status --short` shows no remaining ` D .claude/` lines

## 2. Overflow never commits an open live block

- [x] 2.1 In `ScrollbackModel.PrePaint`, stop the overflow loop at the first `LiveBlock` that is not committed, and set `LiveWindowRows` to the last `maxHeight` rows of what remains; verify with new `ScrollbackModelTests` that an open block taller than the window is still in the live list and the window shows its newest rows
- [x] 2.2 Add `ScrollbackModelTests` for: objects before an open block still commit on overflow; objects appended after an open block stay behind it; zero-height window keeps the block and shows no rows; verify each asserts `NewlyCommittedRows` and `LiveWindowRows` content
- [x] 2.3 Add `ScrollbackModelTests` for updates after overflow: `AppendText` text appears at the bottom of the window, `SetContent` shows the replacement's newest rows, and `Commit` emits every row of the final content exactly once in order; verify by comparing emitted rows to the block's full render
- [x] 2.4 Add the pressure valve in `PrePaint`: when rows behind the first open block are ≥ 1 and ≥ `maxHeight`, commit that block and continue; verify with `ScrollbackModelTests` that an abandoned block plus a screenful of later lines emits the block then the overflow in order, that its handle is inert afterwards, and that fewer trailing rows leave it open
- [x] 2.5 Make inserting a new live block commit every earlier open live block first (loop-thread command path); verify with a test that the earlier block's content reaches `NewlyCommittedRows` before the new block's and its later `AppendText` is a no-op
- [x] 2.6 Update the XML docs on `ILiveBlock` (`src/Dcli/ScrollbackSurface.cs`) and the `ScrollbackModel` / `LiveBlock` remarks to describe the bottom-anchored overflow; verify `make build` is clean

## 3. AppendText newlines break lines

- [x] 3.1 Change `LiveBlock.Render` to split accumulated text on `\n`, trim a trailing `\r` from each piece, and wrap each piece as its own `Line`; verify with `ScrollbackModelTests` (or a `LiveBlock` test) for `"first\nsecond"`, a break split across three appends, `\r\n`, and a trailing `\n`
- [x] 3.2 Verify other control characters in appended text are still sanitized, with a test appending text containing an ESC sequence and a tab alongside a newline

## 4. Headless regression, docs and changelog

- [x] 4.1 Add a `HeadlessTerminalTests` regression reproducing issue #14 (100×30, `BeginLive`, 10 short lines, ~400 words, then `"\nline 51"`): verify `line 51` is in the live window, and after `Commit` the scrollback holds the full text once with `line 51` last
- [x] 4.2 Update `docs/scrollback.md` (live block stays live while open; overflow shows the newest rows; top is scrollable after commit; always `Commit` on every path, including errors and cancellation; the two safety valves) and `docs/api-reference.md`; verify the documented `AppendText` newline behaviour matches the tests
- [x] 4.3 Add `CHANGELOG.md` `[Unreleased]` entries: `### Fixed` for issue #14 and `### Changed` **BREAKING (behavioural)** for `AppendText` newlines; verify `make gates` → `GATES_EXIT:0`

## 5. Review fixes: concurrent live blocks

Emmz's call (2026-12-02): drop both safety valves. dmon-core-next streams parent and child runs into concurrent live blocks, and either valve would cut off the parent's block and drop its later text. Built before §4 is finished, since the §4 docs depend on it. §4.2's "the two safety valves" now means: state that there are none and that consumers must `Commit`.

- [x] 5.1 Remove the pressure valve from `PrePaint` and the commit-earlier-blocks loop (`InsertLiveBlock`), restoring plain insertion on both `BeginLive` paths; replace the valve tests in `LiveBlockOverflowTests.cs` with tests that an uncommitted block with a screenful behind it stays open, later output stays behind it with nothing committed, and after `Commit` everything flushes once in order; and that two open blocks both keep accepting updates
- [x] 5.2 Remove the two valve requirements from the spec delta and the "unless the pressure valve applies" clause; update proposal.md, design.md and the `ILiveBlock`/`ScrollbackModel` XML docs to match; verify `openspec validate fix-live-block-overflow --strict` and `make gates` → `GATES_EXIT:0`


## 6. Review fixes: code-review findings

From the `code-review` run on 2026-12-02; Emmz chose all fixes below and to defer the collapsible reprint.

- [x] 6.1 Cache in `LiveBlock` the wrapped rows of finished lines (everything up to the last `\n`) per width, re-wrapping only the growing last line; clear on width change and `SetContent`; verify with tests that rendering after many appends equals a fresh render, across a width change and after `SetContent`
- [x] 6.2 In `LiveBlock.Render`, drop one final empty line (trailing `\n`) and trim every trailing `\r` from each line; update `LiveBlockNewlineTests` (trailing `\n` → no blank row; `"done\r\r\nnext"` → `done`, `next`) and verify the headless #14 test still passes
- [x] 6.3 Defer an oversized collapsible reprint when an open `LiveBlock` is ahead of it: mark the collapsible, emit its summary plus hidden rows when `PrePaint` drains it, and make later `Expand`/`AppendLine` no-ops; verify with tests that scrollback order is open block, then collapsible content, and that a second `Expand` doesn't reprint
- [x] 6.4 Fix the stale `LiveBlockOverflowTests` class summary and document in `InMemoryOutputSink.CommittedRows` that it grows for the life of the harness; verify `make gates` → `GATES_EXIT:0`

## Workflow follow-up

- Open a PR that closes #14.
- After release, tell dmon-core-next the version that carries the fix.
