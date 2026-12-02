# Stopped — safety valves cut off concurrently streaming blocks

<!-- Section: 4 · Tasks: 4.1 (in progress) · Base: ee3ed3b -->

A second side review flagged that the "`BeginLive` commits earlier open blocks" valve stops two blocks
streaming at once. I checked the consumer: `dmon-core-next/src/Dmon.Terminal/Transcript.cs` keeps one
live block per run (`_live[RunId]`). Child runs (`_children`) stream into their own blocks while the
parent run's block can still be open. So:

- **`BeginLive` valve** (§2, task 2.5): a child run's `BeginLive` commits the parent's open block. The
  parent's later deltas are silently dropped, which is the issue #14 symptom again.
- **Pressure valve** (§2, task 2.4): when child output fills the window behind an open parent block,
  the parent block is committed and its later deltas are dropped.

Without valves nothing is lost: a block that's never committed delays scrollback (only the last
screenful shows) until it commits, then everything flushes in order. dmon-core-next calls `Commit` on
restart (l.46), step end (l.226), and via `Commit(runId)` (l.346); not every path was audited.

Both valves come from spec requirements Emmz chose ("Content behind an open live block forces it to
commit", "Beginning a live block commits earlier open blocks"), so removing or keeping them is her call.

WIP, uncommitted:
- `tests/Dcli.Tests/Testing/HeadlessTerminalTests.cs`: issue #14 regression
  (`StreamingLiveBlockTallerThanWindowKeepsUpdatesAndCommitsWhole`). Passes.
- `src/Dcli.Testing/Internal/InMemoryOutputSink.cs`: internal `CommittedRows`, which accumulates every
  committed row across paints (needed by 4.1; no public API change).

Question for Emmz: keep both valves, drop the `BeginLive` valve only, or drop both and rely on
consumers calling `Commit` (documented)?

## Next

- Apply Emmz's answer. Dropping a valve means: remove its code (`InsertLiveBlock`'s commit loop and/or
  the pressure-valve branch in `PrePaint`) and its tests in `LiveBlockOverflowTests.cs`; replace its
  spec requirement (and the design.md section); update the `ILiveBlock` remarks. Do it as a new section
  `## 5. Review fixes: concurrent live blocks` in tasks.md.
- Then finish §4: 4.1 (test already passing), 4.2 docs (must state the final valve behaviour),
  4.3 changelog and `make gates`.
