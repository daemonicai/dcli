# Changelog

All notable changes to dcli are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.4.0] — 2026-12-02

### Added

- **`IInputPreamble` / `ITerminal.InputPreamble`** — a persistent multi-row band rendered immediately above the input editor. Set via `terminal.InputPreamble.SetRows(...)` using the same `Line`/`LineBuilder` API as status. Persists across input submissions; clear with `SetRows()` (no args). Truncates under a constrained `MaxFixedHeight` before the input editor loses rows; status rows remain sacred. No overlay/intercept — purely presentational.

- **`IInput.SetPrompt(Line)` / `IInput.SetPrompt(string)`** — sets a styled prefix that is rendered before the editable text on the first row of the input editor. The prefix is purely presentational: submitted values and `InputChanged` payloads contain only the user-typed text. Clears with an empty line (`SetPrompt(new Line([]))`) or via the string overload (`SetPrompt("")` or `SetPrompt(null)`). Persists across submissions and `Clear()`. First-row wrap capacity is reduced by the prompt width; continuation rows use full width.

### Security

- **Source Link tooling moved off a vulnerable release.** `Microsoft.SourceLink.GitHub` is bumped
  from 8.0.0 to 10.0.404. 8.0.0 depends on `Microsoft.Build.Tasks.Git` 8.0.0, flagged by
  [GHSA-23fw-v26w-5fgq](https://github.com/advisories/GHSA-23fw-v26w-5fgq) (CVE-2026-62900, .NET
  information disclosure) with no patched 8.x release. Build-time only (`PrivateAssets="All"`):
  package consumers gain no new dependency. The build SDK floor moves to 10.0.400 (`global.json`).

- **VT-escape injection gap closed.** Consumer text passed to `Segment`, `Line.FromText`, or
  `LineBuilder` is now sanitized at construction. A raw escape sequence embedded in user-supplied
  text could previously defeat the synchronized-output fence, reposition the cursor, or trigger
  an OSC handler — silently breaking dcli's rendering invariants.

### Fixed

- **A streaming live block taller than the live window is no longer lost**
  ([#14](https://github.com/daemonicai/dcli/issues/14)). Overflow used to commit an open
  `ILiveBlock` into scrollback, detaching it, so every later `AppendText`, `SetContent` and `Commit`
  was silently dropped and long replies were cut off after about one screen. Now an open block is
  only ever committed by its consumer: while it is taller than the live window, the window shows its
  newest rows, and on `Commit` its full final content flows into scrollback once, in order. Content
  appended after an open block waits behind it. Several blocks may stream at once, so **always call
  `Commit()`, including on error and cancellation paths**: an uncommitted block holds back everything
  after it from scrollback.

### Changed

- **BREAKING (behavioural) — `ILiveBlock.AppendText` treats `\n` and `\r\n` as line breaks.**
  Streamed text used to render as one wrapped paragraph (newlines became spaces) until `SetContent`
  replaced it. Each line now renders separately, even when a break is split across appends. Other
  control characters are still sanitized.

- **BREAKING (behavioural) — `Segment` text is sanitized at construction.** Control and escape
  bytes in the `text` argument are neutralized before storage:
  - Whitespace controls (`\t \n \v \f \r`) are replaced with a single space.
  - Other C0 bytes (`U+0000–U+0008`, `U+000E–U+001F`), DEL (`U+007F`), and C1 bytes
    (`U+0080–U+009F`) are stripped.
  - Ordinary printable text — multi-byte UTF-8, CJK, emoji, combining marks — is unaffected.

  Code that previously relied on control bytes passing through unchanged (e.g. embedding raw
  ANSI in a `Segment` string) must switch to `Segment.Raw` / `LineBuilder.Raw`.

### Added

- **`Segment.Raw(text, style)`** — constructs a `Segment` that skips sanitization entirely.
  Use only when you are emitting pre-rendered ANSI and own responsibility for terminal integrity
  (unclosed SGR/OSC sequences will corrupt output).

- **`LineBuilder.Raw(text, style?)`** — appends a raw (unsanitized) segment to a line under
  construction, for mixing sanitized and verbatim runs in a single `Line`.

- **`DCLI_SANITIZE_MODE` environment variable** — controls what happens to neutralized bytes:
  - `strip` (default) — stripped bytes are silently removed.
  - `replace` — stripped bytes are substituted with their Unicode Control-Picture glyph
    (e.g. `ESC` → `␛`, `NUL` → `␀`). Set this when debugging "where did my text go" problems.

---

## [0.2.0-rc.2] — previous release

> Release notes for earlier versions not yet migrated to this file.
