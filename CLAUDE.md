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

<!-- emmz-setup: 0.2.0 -->

Changes are tracked with OpenSpec. Build them with `/openspec-apply-change`, following this loop on top of it.
Notes go in the change's `devlog/` folder via `/emmz:devlog`.

Every change is one GitHub issue and one pull request, linked by the change's `.github.json`. The repo
(`tasks.md`, the devlog) is the source of truth; GitHub shows it. All GitHub operations follow
`/emmz:github`. **Never merge a pull request**: the user always merges.

Approval label: `approved`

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

One issue is one change. Work that needs more than one change is split into several issues, linked
"blocked by" in the order they must land.

1. Find the work: `/emmz:pickup next` lists open issues; or the user names an issue or change.
2. A new change starts with **`/emmz:start #<issue>`** (or `/emmz:start <description>` with no
   issue), never with `openspec-propose` on its own. Start runs propose, then links everything:
   branch `change/<issue>-<change-name>`, `.github.json`, the OpenSpec files committed and pushed, a
   draft PR, and the task mirror on the issue.
3. Resume point: the newest devlog note's `## Next` and the first unticked task in `tasks.md`. In a
   fresh session, `/emmz:pickup` does this and steps 4–6.
4. `make deps` → `DEPS_EXIT:0`. If not, stop: offer to install what's missing, and hand any login to the
   user as `! <cmd>` — never try to authenticate yourself.
5. Clean working tree (unless resuming a recorded stop), `make validate` green, on the change's branch
   from `.github.json`.
6. Read `proposal.md`, `design.md`, and the specs the change touches.

A task that needs a new framework, library, tool, SDK, service or login is a stop: decide it with the
user through `/emmz:architecture`'s mid-change mode. That records the decision (devlog note, `design.md`,
`docs/dependencies.md`, `make deps`) in the same section commit, and posts the **architect comment** on
the issue.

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
   next section and its first task (or the review, after the last section). It also records
   anything this session knows that the repo doesn't: the user's answers, gotchas you hit, deferred
   nits, decisions in flight. Then make **one commit** for the section:
   ```
   feat(<change-name>): <section summary> (§N)

   - N.1 <task summary>
   - N.2 <task summary>
   ```
6. Push, then **sync the task mirror** on the issue. If the PR carries the approval label and this
   commit touches code, **clear the approval** and tell the user it needs re-approving.
7. Run the **context check**, then carry on with the next section.

**Context check.** Call the `context_usage` tool. At 40% or under, carry straight on. Over 40%, run
`/emmz:handoff` so a cold session can resume from the repo alone, then call the `clear_and_pickup` tool
and end the turn: it runs `/clear`, then `/emmz:pickup`, which picks the work up where the handoff left
it. Mid-section, leave the section's work uncommitted; the handoff note records it. If either tool is
missing, run `/emmz:handoff` and end the turn by asking whether to `/clear` or restart `claude`.

### Finishing a change

When the last section lands, run **`/emmz:finish`**, never `openspec-archive-change` on its own.
Finish is re-entrant: each run works out the stage and does the next step. In outline:

1. Self-review the whole change, `git diff <first-section-base>..HEAD`: duplicated abstractions,
   leftover scaffolding, cross-section drift, and whether the spec is genuinely satisfied.
2. **Claude review.** Run the `code-review` skill with `--comment` on the PR, so findings land as
   inline review threads. For each finding, agree with the user whether to fix, defer or drop it.
   - **Fix:** add fix sections to `tasks.md` (`## N+1. Review fixes: <theme>`) and build them with the
     section loop above. The loop doesn't touch the threads: the next `/emmz:finish` replies
     `Fixed in <sha>` on each and resolves it.
   - **Defer:** file a `tech-debt` issue, reply on the thread with the link, and resolve it.
   - **Drop:** only with the user's agreement; reply saying why, and resolve it.
3. Write the change-done devlog note, push, sync the mirror, mark the PR **ready for review**, and
   tell the user it's ready for their check.
4. **The user's review.** Their PR comments are review threads: handle each one as in step 2, then
   tell them when every thread is resolved.
5. When the PR carries the approval label, and only then: `/openspec-archive-change`, as one docs-only
   commit (it doesn't clear approval). Push, sync the mirror, post the archived line, and tell the user
   the PR is ready to merge. Never merge it.

### Follow-ups and other repos

- Out-of-scope work found mid-change is a stop (scope change). If the user says "not now", file a
  `follow-up` issue with a priority they confirm, and record its number in a devlog note.
- If the change needs something from another of the user's repos, file a `request` issue there (with
  **What's needed** and **What to send back**), mark this change's issue blocked by it, write a
  `stopped-…` devlog note, and hand off. When a `request` issue in *this* repo is the change being
  finished, `/emmz:finish` posts the response; merging the PR closes the request and unblocks the
  other repo.

### Stop and ask

Stop when: a requirement is ambiguous or contradicts the spec or design; scope would change; a task
needs human verification (real-terminal behaviour: raw-mode entry and restore, the
`samples/Dcli.RawModeHarness` manual harness, visual correctness of a rendered frame, signal handling);
a new dependency is needed; or gates won't go green after two honest attempts.

To stop: leave work uncommitted and tasks unticked; write a `stopped-…` devlog note stating exactly what
blocked and the question; raise the question in Panopticon or send a push notification, if either tool
is available; end the turn with the question — for human verification, a copy-pasteable recipe. Never
decide a product question yourself and flag it afterwards. Questions for the user never go on GitHub
issues.

Before the user ends a session or clears the context at any other point, run `/emmz:handoff` (it
pushes). Resume with `/emmz:pickup`.
