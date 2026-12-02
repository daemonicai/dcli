# Proposal

## Why

A streaming live block that grows taller than the live window is lost partway through (GitHub issue
#14). When the live rows exceed `Rows − fixedRegionHeight`, `ScrollbackModel.PrePaint` commits objects
from the front of the live list until the window fits — including a live block that is still open. Its
rows so far go to scrollback, it leaves the live list, and every later `AppendText`, `SetContent` or
`Commit` on its handle mutates a detached object that is never painted again. In dmon, a 2,091-character
model reply was cut off after about one screen.

A second fault makes the first worse: `AppendText` renders `\n` as a space (the `Segment` sanitizer
neutralises it), so streamed replies show as one paragraph until `SetContent` replaces them. The docs
already promise "Newlines split it into rows".

## What Changes

- An **uncommitted live block is never committed by overflow.** Overflow still commits objects in front
  of it, but stops at the first open live block. If what remains is still taller than the live window,
  the window shows its **newest rows** (bottom-anchored); the clipped top rows are not lost — they stay
  part of the live block.
- Updates after overflow (`AppendText`, `SetContent`) keep landing and repainting. On `Commit`, the
  block's full final content — replacement included — flows into native scrollback once, with no rows
  lost or duplicated.
- Objects appended after an open live block stay behind it in order, and are never committed before it.
- **Only the consumer commits a live block.** Several may stream at once (dmon-core-next streams parent
  and child runs concurrently). A block that is never committed holds back the output behind it from
  scrollback until it commits, and then everything flows out in order. Consumers must `Commit` on every
  path, including errors and cancellation. Safety valves that auto-committed a block were tried and
  dropped, because they cut off concurrent streams (see design.md).
- **`AppendText` treats `\n` and `\r\n` as line breaks**, rendering each line separately. Other control
  characters stay sanitized as before. **BREAKING (behavioural):** text that previously rendered as one
  wrapped paragraph now breaks at its newlines.
- Commit the pre-existing deletion of the repo-local `.claude/commands/opsx/*` and
  `.claude/skills/openspec-*` files (superseded by the user-level OpenSpec skills) — housekeeping
  carried with this change at Emmz's request.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `inline-scrollback`: the commit horizon no longer commits an open live block; the live streaming
  block gains overflow, late-update, consumer-only-commit and newline behaviour.

## Impact

- **Code:** `src/Dcli/Internal/Scrollback/ScrollbackModel.cs` (`PrePaint`),
  `src/Dcli/Internal/Scrollback/LiveBlock.cs` (`Render`), XML docs on `ILiveBlock`
  (`src/Dcli/ScrollbackSurface.cs`).
- **Public API:** no signature changes. Behavioural changes as above.
- **Docs:** `docs/scrollback.md`, `docs/api-reference.md`, `CHANGELOG.md`.
- **Tests:** `tests/Dcli.Tests/ScrollbackModelTests.cs`, plus a headless regression test reproducing the
  issue in `tests/Dcli.Tests/Testing/HeadlessTerminalTests.cs`.
- **Downstream:** dmon-core-next will pick the fix up from the next release and add its own regression
  test.
