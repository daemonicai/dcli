# dcli

`dcli` is a C#/.NET (`net10.0`) inline terminal-rendering **library**, shipped as a NuGet
package. It does Claude-Code-style **inline** rendering: styled output flows into the terminal's real
scrollback, with a small interactive region (input + status + dropdowns) pinned at the bottom — not a
full-screen TUI. It owns rendering and widget mechanics; the consumer (dmon) owns data and semantics.

Spec-driven development is managed with **OpenSpec** (`openspec/`, schema `spec-driven`). All feature
work flows through a change in `openspec/changes/`.

### Where to look for historical context on a shipped change

The OpenSpec archive (`openspec/changes/archive/YYYY-MM-DD-<name>/`) contains the spec deltas for every
shipped change. Alongside `proposal.md` / `design.md` / `specs/**/*.md` / `tasks.md`, changes shipped
before the emmz migration may have a **`DEVLOG.md`** — the narrative the spec files don't hold:
per-section status, decisions made under uncertainty, deviations from the plan, bugs surfaced during
implementation, and human-in-the-loop verifications. Newer changes keep the same narrative as
timestamped notes in a `devlog/` folder (see `/emmz:devlog`). When a new session needs context on *how*
a prior change was built (not just *what* it specified), read those.

## Project notes

### Binding decisions

Originally set in `openspec/changes/archive/2026-05-28-core-rendering-architecture/design.md`
(`## Decisions`); VT sanitization in `…/2026-05-29-vt-escape-sanitization/design.md`. If a task seems
to need breaking one, stop and ask.

- **Inline rendering only.** Native scrollback, no alternate screen. Above the **commit horizon** is
  frozen and terminal-owned; only the live window (`rows − fixedRegionHeight`) is re-renderable.
- **dcli = mechanics + rendering; the consumer owns data + semantics.** No RPC/JSONL or app protocol,
  no meaning of content, no notion of "accepting" or "a Turn". The package stays protocol-free.
- **Content model ≠ visual model.** Flat `Segment → Line → LineObject (TextBlock | Collapsible)`; all
  width/wrap/`wcwidth` logic behind `Render(width)`; style lives on the `Segment`, never in the text.
- **One styling primitive:** a single `Segment`/`Style` (+ `[Flags] Format`). No markup-string parser.
- **Collapsibles are one-way** (monotonic height); an oversized expansion reprints into the flow.
- **Fixed region:** component stack, at most one overlay (`OverlayState`), intercept-chain key routing,
  `MaxHeight` budget (status always shown, caret line always visible, dropdown absorbs the squeeze).
- **Raw-mode input:** own `termios`/Win32 shims, no `Console.ReadKey`, one `VtInputParser`, modern VT
  terminals only.
- **Render loop:** single-writer actor owns UI state, stdout and the raw-mode session; inbound and
  outbound `Channel`s; fire-and-forget API. Nothing else writes stdout.

### Hazards

- **Terminal restore** must happen on every exit path — dispose, exception, and signal
  (SIGINT/SIGTERM/SIGQUIT/SIGCONT). No path may leave the terminal in raw mode.
- **VT-escape sanitization:** control bytes in `Segment` text must be neutralised so content can't
  smuggle raw escape sequences into the output.
- **Single-writer discipline:** no stdout writes or UI-state mutation off the render loop's thread.
- **Bounded memory:** committed (frozen) line-objects can be dropped; don't retain scrollback history.
- **P/Invoke:** `termios` struct layouts and console-mode flags differ per OS — get each one right.
- **Frame integrity:** synchronized-output fences (`ESC[?2026h … l`) balanced; cursor parking and
  visibility correct; no smearing of the fixed region.
- **Human-in-the-loop:** real-terminal behaviour (raw-mode entry/restore, the manual harness, visual
  frame correctness, signal handling) can't be settled by tests — give Emmz an exact command and what
  she should see, and wait for her confirmation before ticking.
