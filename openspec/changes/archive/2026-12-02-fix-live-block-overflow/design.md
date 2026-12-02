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

### No safety valves: only the consumer commits an open block

Stopping overflow at an open block means a block whose consumer never calls `Commit` (stream error,
cancellation, a bug) holds back all later output: only the newest screenful shows, and nothing reaches
scrollback until it commits. Nothing is lost, though: on commit everything flows out in order.

Two valves were specified and built in §2, then removed in §5:
- **Pressure valve:** commit an open block once the rows behind it fill the window.
- **`BeginLive` commits earlier open blocks.**

Both broke a real consumer. `dmon-core-next` (`Transcript.cs`) keeps one live block per run and
streams parent and child runs concurrently. Either valve would commit the parent's block mid-stream and
silently drop its later text, which is the issue #14 symptom again. Emmz chose to drop both: a delay in
reaching scrollback is recoverable, lost text is not. The docs and `ILiveBlock` remarks tell consumers
to `Commit` on every path, including errors and cancellation.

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

### Review fixes (§6)

- **Render cache.** An open block is no longer bounded by overflow, so re-wrapping all its text every
  frame became quadratic over a long stream. `LiveBlock` now caches the wrapped rows of finished lines
  (up to the last `\n`) for one width and re-wraps only the growing last line. The cache is cleared on a
  width change and on `SetContent`. `PrePaint` still copies row references every frame, but no longer
  re-wraps text.
- **Trailing breaks.** A final `\n` ends the last line rather than adding an empty row, so a block
  streamed as `\n`-terminated lines commits no trailing blank. Every trailing `\r` on a line is trimmed.
- **Deferred collapsible reprint.** An oversized expansion used to write its hidden lines straight into
  the commit queue. Behind an open block, that put them in scrollback above content that came before
  them. Now, while an open `LiveBlock` is ahead, the reprint is marked pending
  (`Collapsible.Reprint = Pending`). `PrePaint` emits it once no open block is ahead, after that block's
  rows, or right after the collapsible's own summary if overflow commits it first. Requesting the
  reprint (pending or done) makes further `Expand`/`AppendLine` no-ops. This also fixes a second
  `Expand` reprinting the hidden lines again, a duplicate that already existed. Non-open content ahead
  of an expansion still behaves as before.

## Risks / Trade-offs

- [The top of a long streaming reply can't be scrolled to until it commits] → accepted trade-off of the
  chosen behaviour; documented in `docs/scrollback.md`.
- [A consumer that never commits a block stalls scrollback behind it] → accepted (see Decisions);
  documented as a consumer obligation, and nothing is lost once the block commits.
- [Re-rendering a very long open block every frame costs more] → it already re-renders the whole block
  every frame today; clipping does not add work. Not addressed here.
- [Consumers relying on `\n`-as-space in `AppendText`] → marked BREAKING (behavioural) in the changelog;
  the docs already described newline splitting, so the old behaviour contradicted them.
- [Commit of an oversized block prints many rows in one frame] → same path the oversized `Collapsible`
  reprint already uses; covered by a headless test asserting the scrollback content.
