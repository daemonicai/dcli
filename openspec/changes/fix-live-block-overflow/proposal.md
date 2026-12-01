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
- **An abandoned open block can't stall output forever.** Two safety valves, for a block whose consumer
  never calls `Commit` (stream error, cancellation, a missed call):
  - **Pressure valve:** when the content queued behind an open live block fills the live window on its
    own, the open block is committed as it stands, and output flows again.
  - **New block commits old:** `BeginLive` commits any earlier live block that is still open.

  A block committed either way behaves as if its consumer had called `Commit`: its handle goes inert.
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

- `inline-scrollback`: the commit horizon no longer commits an open live block except through the
  pressure valve; the live streaming block gains overflow, late-update, auto-commit and newline
  behaviour.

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
