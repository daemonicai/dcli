# Design

## Context

`ScrollbackModel.PrePaint` renders every live object, sweeps committed `LiveBlock`s off the front, then
commits further objects from the front while `totalRows > maxHeight`. Nothing stops that second loop at
an open `LiveBlock`, which is the bug (proposal.md — Why). `LiveBlock.Render` builds one `Segment` from
its whole `StringBuilder`, and the `Segment` constructor sanitizes `\n` to a space.

The painter takes `RenderModel.LiveWindowRows` as-is and assumes it fits the window; committed rows go
out once through `NewlyCommittedRows`.

## Goals / Non-Goals

**Goals:**
- No open live block is ever committed by overflow; its later updates and `Commit` always land.
- `LiveWindowRows` never exceeds `maxHeight`, so the painter needs no change.
- `AppendText` newlines become line breaks.

**Non-Goals:**
- Flushing the top of an open block to scrollback while it streams (rejected by Emmz — see Decisions).
- Changing `TextBlock`, `Collapsible` or rule overflow behaviour.
- Any public API signature change.

## Decisions

### Stop the overflow loop at the first open live block; clip the rest from the top

In `PrePaint` step 3, the overflow loop commits from the front only while the object at `commitCount`
is not a `LiveBlock { IsCommitted: false }`. Whatever remains is rendered in order, and if it is taller
than `maxHeight`, `LiveWindowRows` takes the last `maxHeight` rows. The clipped rows are not stored
anywhere new: they are re-rendered from the block each frame, and emitted in full when the block
commits (it then drains like any committed object). Objects after the open block stay behind it, which
preserves scrollback order.

*Alternatives considered:*
- **Flush the block's top rows to scrollback as it grows, keep the rest live.** Lets the user scroll up
  mid-stream, but flushed rows are frozen: dmon streams raw text and then `SetContent`s the formatted
  reply, which could then only replace the tail, leaving a long reply half raw. Also forces tracking a
  flushed offset across resizes. Emmz chose newest-rows instead.
- **Commit objects behind the open block past it.** Would reorder scrollback. Rejected.

### Safety valves for a block that is never committed

Stopping overflow at an open block means a block whose consumer never calls `Commit` (stream error,
cancellation, a bug) would hold back all later output indefinitely: only the last screenful shows and
nothing reaches scrollback. Emmz chose two valves (raised by a side review):

- **Pressure valve, in `PrePaint`.** After committing what's in front of the first open block, measure the
  rows *behind* it. If there is at least one such row and they number `≥ maxHeight` — the open block is
  no longer visible at all — commit it (`LiveBlock.Commit()`), drain its rows, and re-run the loop (the
  next open block, if any, gets the same treatment). The "at least one row" clause keeps an open block
  alone in a zero-height window open, as the zero-height scenario requires.
- **`BeginLive` commits earlier open blocks**, on the loop thread in the command that inserts the new
  block, before inserting it. This covers "error, then the next reply" without waiting for pressure.

Both reuse `LiveBlock.Commit()`, so the handle goes inert exactly as after a consumer `Commit`. No event
is raised: commit is fire-and-forget today, and adding an event is a public API change (out of scope).

*Alternative considered:* a timeout on inactivity. Rejected — it needs a clock in the scrollback model and
would cut off a slow but healthy stream.

### Treat a committed-but-not-yet-at-front live block as ordinary content

No change to the existing sweep: once committed, a block that is not at the front drains when overflow
reaches it, emitting every row. An oversized committed block is drained whole in one frame, so
`NewlyCommittedRows` can exceed the window height — the same as an oversized `Collapsible` reprint today.

### Newlines: split at render time, not at append time

`LiveBlock` keeps appending into its `StringBuilder` unchanged. `Render` splits the accumulated text on
`\n` (trimming a trailing `\r` from each piece), builds one `Line` per piece and wraps each. Splitting at
render time means a break that arrives across two appends (`"a"`, `"\n"`, `"b"`) behaves exactly like one
append, and resizes re-wrap correctly. A trailing `\n` yields a final empty row — the cursor sits on the
new line, which matches how the text reads.

*Alternative considered:* split in `AppendText` into a list of lines. Rejected: it needs carry-over logic
for `\r` at a chunk end and gains nothing.

## Risks / Trade-offs

- [The top of a long streaming reply can't be scrolled to until it commits] → accepted trade-off of the
  chosen behaviour; documented in `docs/scrollback.md`.
- [The pressure valve commits a healthy block if a consumer appends a screenful of other content while
  streaming] → only when the block is entirely pushed off-screen, at which point keeping it open shows
  nothing anyway; documented.
- [Consumer isn't told its block was force-committed] → handle calls become no-ops, which is already the
  documented post-`Commit` behaviour; docs tell consumers to `Commit` on every path regardless.
- [Re-rendering a very long open block every frame costs more] → it already re-renders the whole block
  every frame today; clipping does not add work. Not addressed here.
- [Consumers relying on `\n`-as-space in `AppendText`] → marked BREAKING (behavioural) in the changelog;
  the docs already described newline splitting, so the old behaviour contradicted them.
- [Commit of an oversized block prints many rows in one frame] → same path the oversized `Collapsible`
  reprint already uses; covered by a headless test asserting the scrollback content.
