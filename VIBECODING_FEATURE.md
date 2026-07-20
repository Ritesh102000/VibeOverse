# Vibecoding Feature — Workspace Link & In-World Code Editor

Design spec for the game feature where players link a real folder on their
machine into the city and then read, direct, and ship code changes from
inside the game — interactively and with full visual feedback.

This makes `VIBECODING_ANALYSIS.md` buildable. The analysis stays the
concept map; this document is the feature contract: player flows, data,
components, security rules, and acceptance criteria. Nothing below is
implemented yet.

## 1. The Player Fantasy

You spawn in your city. You drive your car past buildings that ARE your
repos — the tall glass one is the backend monorepo, the small brick one is
that weekend experiment. A billboard over the tallest one glows green:
tests passing. One district has flickering street lights — something broke
there overnight.

You park, walk through the door of a building, and its lobby shows you the
README, the file tree, and last night's commits. You sit at the site-office
desk, type "add rate limiting to the login endpoint", hire the `git` and
`test-runner` shops for the job, and confirm. A citizen in a hard hat
spawns at the agency, walks to your building, and scaffolding goes up.
Cranes move while the real `claude -p` process works in the real folder.
When the scaffolding comes down, the diff is waiting in the lobby, the
building has a fresh floor, and the billboard flips green.

That loop — **see status → inspect → prompt → watch the city work →
review** — is the product. You never type code; you direct the citizens
who do.

### Current spatial direction: the repository factory

The first linked repository now occupies a compact factory campus in the
middle of the existing city. This supersedes the earlier idea that every file
must be represented as a floor inside one large building:

- file groups and major modules become small structures, machines, or screens;
- dependency and data relationships become readable pipes or cable runs;
- active jobs and changing state can travel through those connections;
- the surrounding city remains intact as navigation context and future
  multi-project space.

The generated prototype reserves a **94 x 94 m** central plot for this campus.
Ordinary city blocks remain **64 x 64 m**, and the complete road grid is only
**330 x 330 m**, keeping one-repository traversal short while leaving enough
room to test the factory metaphor.

## 2. Feature A — Linking the Game to a Folder

### In-world flow: the Land Registry

Linking is a place, not a settings menu. One civic building near spawn is
the **Land Registry**:

1. Walk to the counter (`E` — existing `PlayerInteractor` flow).
2. First visit: the clerk panel asks for the workspace root folder.
3. Pick the folder → the panel lists what was found ("14 projects,
   3 languages, 2 with git remotes") and asks to confirm.
4. On confirm, the skyline rebuilds: each top-level project folder gets a
   deed — a named lot in the city. New-since-last-visit projects start as
   construction sites; that IS the onboarding animation.
5. Returning visits: manage the link (re-scan, change root, unlink,
   per-project mute).

### Folder selection on macOS

Unity has no built-in runtime folder picker. First platform is macOS, so:

- Primary: shell out to
  `osascript -e 'POSIX path of (choose folder ...)'` via
  `System.Diagnostics.Process` — native picker dialog, zero dependencies.
- Fallback: text field in the clerk panel accepting an absolute path or
  `~/` path (also what CI/tests use).

### Persisted link data

`Application.persistentDataPath/workspace.json` (runtime-owned; the empty
`Code/Runtime/Save/` folder finally gets its module):

```json
{
  "version": 1,
  "rootPath": "/Users/you/Projects",
  "linkedAt": "2026-07-17T09:00:00Z",
  "projects": {
    "my-backend": { "muted": false, "lotSeed": "sha1:af92..." }
  }
}
```

### Scanning rules (`WorkspaceScanner`)

- Scan only direct children of the root; each folder = one project (P1
  keeps nesting out of scope).
- Per project collect: name, file count, rough LOC, dominant language by
  extension, last-modified time, git branch/last-commit (parse `.git/HEAD`
  and one `git log -1` — no library dependency).
- Ignore heavy noise: `node_modules`, `Library`, `Temp`, `dist`, `build`,
  `.git` internals, anything over a per-project file cap (scan must stay
  under ~1 s for a typical workspace; run on a background thread).
- Re-scan triggers: Land Registry action, `FileSystemWatcher` events
  (debounced), and agent-job completion. A change rebuilds **one
  building**, never the whole city.

### Deterministic mapping (`ProjectCityDataSource`)

- Stable hash of the project name → lot on the `CityLayout` grid.
  **Buildings never move between sessions** — spatial memory is the whole
  point of the metaphor.
- Height = log(LOC). Facade variant = dominant language. Street sign =
  project name. Recent commit activity = construction props on the lot.
- Feeds the existing building pipeline (`LegacyCityPortBuilder` lineage)
  as explicit specs instead of seeded random. Unclaimed lots keep the
  current ambient city so the world never looks empty.

### Folder lifecycle

- New folder appears → vacant lot becomes a construction site, then a
  building on next re-scan.
- Folder deleted → building becomes boarded-up/condemned with a notice
  panel. It is never silently removed, and the game never deletes folders.

### Security invariants (non-negotiable)

- Only the linked root is ever read; nothing outside it is touched.
- Linking is read-only. Writes happen only through explicitly confirmed
  agent jobs (Feature B).
- No file deletion is reachable from any game action.
- `workspace.json` never stores secrets, tokens, or file contents.

## 3. Feature B — The City as a Code Editor

Design position (from the analysis, kept): **no embedded typing editor.**
Reading is in-world and visual; writing is prompting. You direct; citizens
type.

### Reading code (per-building lobby)

Door interaction (`IInteractable`) opens the **Lobby panel** — UI Toolkit,
gamepad/keyboard navigable:

- **Front desk:** README rendered as text (markdown styling later).
- **Directory:** collapsible file tree; selecting a file opens a read-only
  viewer with line numbers and lightweight syntax tinting (TextMeshPro
  rich text; a full highlighter is explicitly out of scope).
- **Notice board:** recent commits, current branch, dirty/clean state.
- **Job archive:** past agent jobs on this project with their diffs.

Interiors as walkable floors (floor = folder) stay a stretch goal; panels
deliver most of the value at a fraction of the cost.

### Writing code (the vibecoding loop)

At the building's **site-office desk** (second interactable):

1. **Prompt:** free-text field — what you want done, in your words.
2. **Crew:** pick tool-shops to authorize for this job (see marketplace
   below). Hired shops appear as crew members on the job.
3. **Contract:** confirmation panel shows the exact prompt, the exact
   target folder, and the authorized tools. Nothing dispatches without
   this explicit confirm. No auto-dispatch exists.
4. **Dispatch:** `AgentJobRunner` starts
   `claude -p "<prompt>" --output-format stream-json` (any CLI agent is
   pluggable) with `cwd` = the project folder, stdout streamed on a
   background thread, status marshalled to the main thread.
5. **Watch the city work:** a worker-citizen spawns at the agency and
   walks to the building — dispatched agents use the installed-but-unused
   AI Navigation package while ambient pedestrians keep their loop walks.
   Scaffolding and crane props go up (construction kit already exists).
   The stream becomes readable progress: status board at the site +
   speech-bubble one-liners from the worker.
6. **Review:** on exit, the scaffolding comes down and the lobby shows a
   diff summary (files changed, +/- counts, per-file diff view). The
   building visibly reacts — new floor on growth, fresh facade paint on
   refactors, billboard flips to the new test status.

One job per building at a time; queueing is a later problem.

### The tool marketplace (shops)

- A marketplace street where each shop is a tool: static core registry
  (git, npm, test runner, Claude Code) plus **MCP discovery** — parse
  `~/.claude.json` and per-project `.mcp.json`; every configured MCP
  server automatically gets a storefront. The street literally mirrors
  your real setup.
- Shop interaction: what it does, and per-job hiring (step 2 above).

### Incidents (the fun stakes)

A failing test suite or CI run is a physical event in that project's
district: flickering traffic signals (`TrafficSignalNetwork`), smoke, a
blocked lane. Fixing it is a normal agent job; success visibly restores
the district. This makes the old "Meridian Signal Failure" mission from
the legacy docs literally implementable.

## 4. Visual Language

| Code/workspace state | In-world visual | Existing system |
| --- | --- | --- |
| Project size / language / name | Building height / facade / street sign | Building pipeline, sign baking |
| Recent commit activity | Construction props on the lot | Construction kit |
| Agent job running | Scaffolding + crane + worker citizen | Construction kit, `PedestrianSystem`, AI Navigation |
| Job progress stream | Site status board + speech bubbles | UI Toolkit, TextMeshPro |
| Tests passing / failing | Billboard + building light color | Billboard baking, emissive materials |
| Incident (CI/test failure) | Flickering signals, smoke in district | `TrafficSignalNetwork` |
| Folder added / removed | Construction site / condemned building | Building pipeline |
| Fast travel between projects | Player car + garage return | `ArcadeVehicleController`, `VehicleGarageReturn` |

## 5. New Modules

All runtime code under `Assets/_Project/Code/Runtime/`, following the
existing deterministic, plain-component discipline:

| Module | Location | Responsibility |
| --- | --- | --- |
| `WorkspaceLink` | `Runtime/Save/` | Load/store `workspace.json`; link/unlink API |
| `WorkspaceScanner` | `Runtime/Workspace/` | Background folder scan → project metadata |
| `ProjectCityDataSource` | `Runtime/Workspace/` | Deterministic project → lot/building specs |
| `AgentJobRunner` | `Runtime/Agents/` | Process lifecycle, stream parsing, job state |
| `AgentCitizenDirector` | `Runtime/Agents/` | Spawns/walks worker citizens for jobs |
| Lobby/desk/registry panels | `Runtime/UI/` | UI Toolkit panels (first real UI module) |
| `WorkspaceCityBuilder` | `Code/Editor/` + runtime rebuild path | Builds/rebuilds project buildings from specs |

Platform notes carried from the analysis: standalone macOS apps launched
from Finder get a minimal `PATH` (resolve `claude`/`git` via login shell
or absolute path); editor domain reloads kill child processes (track PIDs,
kill or re-attach on reload); `FileSystemWatcher` and `Process` work fine
on Mono/macOS. No new paid dependencies.

## 6. Phasing and Acceptance

Each phase ships alone and gets a deterministic validator in the existing
`OBLITERATUS AI/Validation/` suite (edit-mode, batch-runnable), same
discipline as the city smoke test.

1. **P1 — Workspace mirror.** Link a folder at the Land Registry; real
   projects appear as stable named buildings; door opens README + file
   tree. *Accept:* re-linking the same folder reproduces identical
   building placement; validator checks mapping determinism and scan
   ignore rules against a fixture workspace.
2. **P2 — Marketplace.** Core tool shops + MCP discovery from real config
   files. *Accept:* validator parses fixture `.mcp.json` files into the
   expected shop registry.
3. **P3 — Agent dispatch.** One job type end-to-end: prompt → confirm →
   process → citizen walk + construction → diff panel. *Accept:* validator
   runs a stub CLI (not a real agent) and asserts job state transitions,
   stream parsing, and confirmation gating; a real `claude -p` run is the
   manual check.
4. **P4 — Incidents.** Signal-failure mission bound to a real failing
   test suite. *Accept:* forced failure flickers exactly that district's
   signals; a passing re-run restores them.

## 7. Guardrail Check

- Pillar "AI agents are collaborators, not chat windows": the entire
  writing path is agent dispatch with world feedback — no chat window, no
  embedded editor.
- Small, measurable prototype: P1 is a read-only mirror with a validator;
  scope grows one shippable layer at a time.
- Free tooling only: System.IO, Process, FileSystemWatcher, UI Toolkit,
  TextMeshPro, already-installed AI Navigation.
- macOS first: picker, PATH handling, and process rules are specced for
  macOS standalone; the product is the standalone build so the "IDE" is
  not tethered to the Unity editor.
- Existing city systems are reused, not rebuilt — the city-life work is
  the interface, per the analysis.

## 8. Open Decisions

- Diff handling: agent writes directly and the panel is a review (current
  spec), or jobs run on a temporary git branch the player merges from the
  lobby. Branch mode is safer but requires git in every project.
- Progress voice: speech bubbles above the worker, the site status board,
  or both (spec assumes both, bubbles minimal).
- Small inline edits (rename a string, tweak a config value) — allow a
  tiny single-field "work order" edit at the desk, or keep 100% of writes
  behind agent jobs. Spec currently keeps all writes behind agents.
- Multiplayer: is a linked workspace per-player (private district) or
  shared world state? Deterministic mapping supports both; deferred until
  the netcode phase.
- Non-macOS folder picking when Windows/Linux become targets.
