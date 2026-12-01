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

## OpenSpec workflow

<!-- emmz-setup: 0.1.7 -->

Changes are tracked with OpenSpec. Build them with `/openspec-apply-change`, following this loop on top of it.
Notes go in the change's `devlog/` folder via `/emmz:devlog`.

### Gates

Run through the `Makefile`; a gate passed only if you saw its `LABEL_EXIT:0`. Quote exit lines, never
paraphrase them.

- `make build` — `dotnet build`; must be clean (analyzers run as warnings-as-errors; nullable enabled).
- `make test` — `dotnet test`; all green.
- `make format` — `dotnet format --verify-no-changes`; a check, never a rewrite.
- `make validate` — `openspec validate <change> --strict` for every active change; passes (and says so) when there is none; fails on a change folder whose name isn't `[A-Za-z0-9._-]`.
- `make gates` — all of the above.

`make deps` is separate: it checks that every tool and login in `docs/dependencies.md` is present.

### Starting a change

1. Ask which change to build, even if there is only one (`make changes`).
2. Resume point: the newest devlog note's `## Next` and the first unticked task in `tasks.md`. In a
   fresh session, `/emmz:pickup` does this and steps 3–5.
3. `make deps` → `DEPS_EXIT:0`. If not, stop: offer to install what's missing, and hand any login to the
   user as `! <cmd>` — never try to authenticate yourself.
4. Clean working tree (unless resuming a recorded stop), `make validate` green, on branch
   `change/<change-name>`.
5. Read `proposal.md`, `design.md`, and the specs the change touches.

A task that needs a tool, SDK, service or login not in `docs/dependencies.md` is a stop: ask before
adding it. Once agreed, add its row there and its check to `make deps` in the same section commit, and
say why in a devlog note.

### Each section (`## N.` in `tasks.md`), in order

1. Note the base commit (`git rev-parse --short HEAD`) — in a start note for larger sections.
2. Implement the section's tasks, with tests. Write a devlog note for any non-obvious decision. After
   each task, run the **context check** (below).
3. **Self-review** `git diff <base>` plus untracked files, against the spec requirements rather than
   just the tasks: missing requirements, untested behaviour, swallowed errors, dead or stub code,
   contracts that drifted from earlier sections, violations of `design.md ## Decisions` and the
   binding decisions and hazards in `## Project notes`. Fix what you find.
4. `make gates` — all green. A section may land red only as a deliberate, stated call (e.g. a test a
   later section turns green), recorded in the devlog note and the commit body.
5. Tick the section's tasks and write the section-done devlog note. Assume the context will be cleared
   before the next section, so the note must be enough to resume from alone. Its `## Next` names the
   next section and its first task (or the whole-change review, after the last section). It also records
   anything this session knows that the repo doesn't: the user's answers, gotchas you hit, deferred
   nits, decisions in flight. Then make **one commit** for the section:
   ```
   feat(<change-name>): <section summary> (§N)

   - N.1 <task summary>
   - N.2 <task summary>
   ```
6. Run the **context check**, then carry on with the next section.

**Context check.** Call the `context_usage` tool. At 40% or under, carry straight on. Over 40%, run
`/emmz:handoff` so a cold session can resume from the repo alone, then call the `clear_and_pickup` tool
and end the turn: it runs `/clear`, then `/emmz:pickup`, which picks the work up where the handoff left
it. Mid-section, leave the section's work uncommitted; the handoff note records it. If either tool is
missing, run `/emmz:handoff` and end the turn by asking whether to `/clear` or restart `claude`.

### Finishing a change

1. Self-review the whole change, `git diff <first-section-base>..HEAD`: duplicated abstractions,
   leftover scaffolding, cross-section drift, and whether the spec is genuinely satisfied.
2. Write the change-done devlog note and report to the user. Then **offer** to run the `code-review`
   skill on the change branch before archiving, and run it if they say yes.
3. Fixes from either review don't land as loose commits. Add them to `tasks.md` as one or more new
   sections (`## N+1. Review fixes: <theme>`), agree them with the user, and build them with the
   section loop above, context checks included. Then return to step 2.
4. Once the review is done or declined and no fix sections are open, **offer** `/openspec-archive-change`, and
   wait for a yes.

### Stop and ask

Stop when: a requirement is ambiguous or contradicts the spec or design; scope would change; a task
needs human verification (real-terminal behaviour: raw-mode entry and restore, the
`samples/Dcli.RawModeHarness` manual harness, visual correctness of a rendered frame, signal handling);
or gates won't go green after two honest attempts.

To stop: leave work uncommitted and tasks unticked; write a `stopped-…` devlog note stating exactly what
blocked and the question; send a push notification if the tool is available; end the turn with the
question — for human verification, a copy-pasteable recipe. Never decide a product question yourself
and flag it afterwards.

Before the user ends a session or clears the context at any other point, run `/emmz:handoff`. Resume
with `/emmz:pickup`.
