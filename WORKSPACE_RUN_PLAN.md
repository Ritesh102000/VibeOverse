# Workspace Run Plan — Interpreters, Compilers, Live Terminal

Plan for running code from the in-game workspace editor and streaming the
result into the TERMINAL panel, the way VS Code's run flow works. Builds
on the shipped workspace modules (`WorkspaceSession`, `WorkspaceIO`,
`ConsolePanel`) and deliberately produces the process infrastructure that
`VIBECODING_FEATURE.md` P3 (agent dispatch) will reuse.

Status: **R1 implemented 2026-07-17** (`WorkspaceProcessRunner`,
`RunnerRegistry` with python3/node/zsh/go, live terminal with Kill/Clear
and auto-scroll, TASKS history, ▶ Run + Cmd/Ctrl+R).
**R2 implemented 2026-07-18**: stage chaining in the process runner
(compile stage exits 0 → artifact stage starts under the same job;
non-zero skips the rest), C/C++ via clang, Rust via rustc, Java via
javac+java with `-cp` cache dir, plus Ruby/Lua/PHP interpreters;
artifacts go to `Application.temporaryCachePath/WorkspaceRuns`; missing
toolchains report install hints. Deterministic edit-mode validator
`OBLITERATUS AI/Validation/Run Workspace Process Test` covers streaming,
chaining, fail-skip, and kill using only system binaries. R3-R4 remain
planned (note: the runner already exposes `SendInput` for R3 stdin).

## 1. What the player gets

Open a file, press **Run** (▶ in the editor tab bar, or Cmd/Ctrl+R). The
file auto-saves, the matching interpreter or compiler runs it with the
linked folder as working directory, and stdout/stderr stream live into
the TERMINAL tab — stderr tinted, exit code and duration printed at the
end, Kill button while it runs. The TASKS tab becomes the run history.

## 2. Architecture

Three new pieces, one upgrade:

### WorkspaceProcessRunner (Runtime/Workspace)

The single owner of child processes, generic enough for both code runs
and future `claude -p` agent jobs:

- `System.Diagnostics.Process` with redirected stdout/stderr, UTF-8
  encoding, background-thread readers pushing into a
  `ConcurrentQueue<OutputLine>`; the screen's `Update` drains the queue
  (runs regardless of `Time.timeScale = 0`).
- Commands are argument arrays, never shell strings. File content never
  reaches a command line; only validated paths inside the linked root.
- Lifecycle: jobs keep running when the screen closes (like minimizing a
  terminal); they are killed on play-mode exit, application quit, and
  editor domain reload (the documented Unity gotcha — track PIDs).
- Ring buffer of 2,000 output lines per job; a Kill action; one active
  run at a time in v1 (a second Run offers to kill the first).

### RunnerRegistry (Runtime/Workspace)

Maps file extension → runner definition (name, executable candidates,
argument template, one-stage vs compile-then-run):

| Language | Trigger | Command shape |
| --- | --- | --- |
| Python | `.py` | `python3 <file>` |
| JavaScript | `.js`, `.mjs` | `node <file>` |
| Shell | `.sh` | `/bin/zsh <file>` |
| Go | `.go` | `go run <file>` (single stage) |
| Ruby / Lua / PHP | `.rb` / `.lua` / `.php` | interpreter + file |
| C / C++ | `.c` / `.cpp` | `clang <file> -o <cache>/a.out` then run it |
| Java | `.java` | `javac` to cache dir, then `java` |

Executable discovery is the critical macOS detail: standalone apps
launched from Finder get a minimal PATH, so each candidate resolves once
via `/bin/zsh -l -c "command -v <name>"` and the result is cached.
Missing runtimes hide their Run action and print a hint in the terminal
("clang not found — install Xcode command line tools"). Detected
runtimes are announced in TERMINAL when a folder links.

### Run orchestration

- Run action: save the active buffer (notice if save fails, abort),
  look up the runner by extension, spawn via the process runner, focus
  the TERMINAL tab.
- Working directory = workspace root, so relative paths behave like a
  project. Per-file-directory becomes a setting later.
- Unknown extension → status notice "No runner for .xyz".
- Compile stage artifacts go to `Application.temporaryCachePath`, never
  into the workspace; compile errors are just the stream (clang/javac
  already print file:line, which the terminal shows verbatim).

### ConsolePanel upgrade

- TERMINAL: severity-tinted lines (stdout default, stderr red tint,
  system lines muted), draw only visible rows from the ring buffer,
  auto-scroll that disengages while the user scrolls up and re-engages
  at the bottom (VS Code behavior), Clear and Kill buttons, running
  spinner + elapsed time, final "exited with code N in T s" line.
- TASKS: list of runs this session (command, state, exit code,
  duration) — the seed of the agent job history.
- Status bar shows a run indicator while a process is live.

## 3. Security rules (extends the workspace rules)

- Only registry-defined executables run; the file being run must resolve
  inside the linked root.
- No shell-string construction anywhere; arguments are always arrays.
- stdin is closed in v1 — interactive programs will sit until killed,
  which is why Kill is mandatory UI, not polish.
- The game never auto-runs anything: every run is a player action.
- Output is displayed, never parsed and executed.

## 4. Phases

1. **R1 — Process core + interpreters.** ProcessRunner, registry with
   python3/node/zsh + login-shell probing, Run button/chord, streaming
   terminal with Kill/Clear, exit reporting, TASKS history.
   *Validate:* edit-mode validator runs `/bin/echo` and `/bin/zsh -c`
   fixtures (no external installs needed), asserts streamed lines,
   exit codes, kill behavior, and root-confinement rejection.
2. **R2 — Compiled languages.** Two-stage clang/javac flow with cache
   artifacts, `go run`, rustc; second-stage skip when compile fails.
   *Validate:* compile-stage validator gated on tool presence (skips
   cleanly on machines without them).
3. **R3 — stdin + run configs.** Single-line stdin input row for the
   running process; optional per-project run command stored in
   `workspace.json` (a launch.json-lite: `"run": "npm test"`), shown as
   a separate Run Config action.
4. **R4 — Agent convergence.** `AgentJobRunner` from
   `VIBECODING_FEATURE.md` P3 is built on the same ProcessRunner with
   `claude -p --output-format stream-json`; TASKS becomes the shared
   job list and the citizen/construction world feedback attaches to the
   same job states.

## 5. Risks and gotchas

- **PATH in standalone builds** — solved by login-shell probing, but
  must be tested from a Finder-launched build, not just the editor.
- **Editor domain reload** kills or orphans children — reload handler
  must kill tracked PIDs; orphan `a.out` runs must not survive.
- **IMGUI flooding** — never draw the whole buffer; visible rows only,
  ring-capped storage.
- **Gatekeeper/signing** — fine for dev builds; a notarized release
  needs the right entitlements to spawn processes (distribution-time
  concern, note only).
- **Interactive programs** hang without stdin until R3 — Kill button
  and a "waiting for input?" hint in the terminal mitigate.
- **C# single files** are deliberately out: no lightweight system
  runtime on macOS to assume (`dotnet-script` install is niche); C#
  users are served later via run configs (R3).

## 6. Explicit non-goals (v1)

- No PTY/full terminal emulation: ANSI escapes are stripped (not
  rendered as colors), no cursor addressing, no tab completion or shell
  prompt, no `vim`/`top`/ssh, no terminal resize. A real PTY needs
  native openpty + a VT parser — tracked as its own future project.
- No parallel runs, no debugger, no breakpoints.
- No multiple/split terminals or shell profiles; one session with
  restart.
- No auto-detected project commands (`npm start`, `cargo run` from
  manifests) until R3 run configs.

Hardening delivered 2026-07-18 (after external review): partial-line
flush, CR progress overwrite, ANSI stripping, descendant-tree kill,
SIGINT/EOF, stdin to OUTPUT jobs, input caret/history/paste, login-shell
PATH parity, per-workspace terminal trust gate, and validator coverage
for stdin/partial/descendants.
