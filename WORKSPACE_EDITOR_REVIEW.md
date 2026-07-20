# Workspace Editor — Critical Review vs VS Code

Honest gap analysis of the in-game editor (2026-07-17 state) against the
"feels like VS Code" bar, ordered by what actually matters for this
project. The goal is not parity — VS Code is two decades of editor
science — it is credibility: the editor must never feel broken, and it
must serve the vibecoding loop where agents do the heavy lifting.

## 1. Correctness bugs we are currently shipping

These are not missing features; they are defects a user will hit.

| # | Defect | Consequence |
| --- | --- | --- |
| C1 | Line endings are normalized CRLF→LF on load and always saved as LF | Saving any CRLF file silently rewrites every line ending — noisy diffs in other people's repos. Must preserve the file's original EOL style and trailing-newline presence. |
| C2 | No external-change detection | If the file changes on disk while open (another editor — or, critically, a future agent job), saving silently overwrites it. The vibecoding loop makes this a first-class scenario, not an edge case. Needs mtime check on focus/save with a reload/keep prompt. |
| C3 | Column math assumes 1 char = 1 monospace cell | Tabs inside file content, CJK characters, and emoji break caret/click/selection alignment. Minimum fix: expand tabs on load (we already insert spaces) and measure-per-line when a non-ASCII char is present; otherwise caret drift looks like data corruption. |
| C4 | No desired-column memory | Arrowing vertically through a short line collapses the caret to that line's length permanently. Every real editor restores the column; small fix, disproportionate feel. |
| C5 | Whole-buffer undo snapshots | 120 copies of a 6,000-line file is real memory; snapshot granularity also makes undo coarse. Fine for the prototype; must become operation-based before large files or agent-generated edits. |

## 2. Daily-feel gaps (users notice within five minutes)

Highest value per effort, roughly ordered:

1. **Word-level operations** — Alt+←/→ word jump, Alt+Backspace,
   double-click selects word, triple-click selects line. Absence is the
   single fastest "this isn't a real editor" tell.
2. **Comment toggle (⌘/)** — we already know each language's line
   comment from the highlighter; this is nearly free and constantly used.
3. **Find → Replace** — find exists; replace + replace-all + highlight
   all matches (we already count them) + case/whole-word toggles.
4. **Quick Open (⌘P)** — fuzzy file finder over the linked tree. The
   most-used navigation in VS Code; our command-palette pill is already
   sitting there as the natural home.
5. **Line operations** — move line up/down (Alt+↑/↓), duplicate line,
   delete line (⌘⇧K), insert line below (⌘Enter).
6. **Go to Line (⌃G)** — trivial once a small input popover exists
   (the find bar pattern is reusable).
7. **Scrollbars** — wheel-only scrolling gives no position affordance
   and no grab-scroll on long files. Thin draggable bars, editor + tree.
8. **Auto-closing brackets/quotes + bracket match highlight** — cheap
   approximation (insert pair, skip-over on close) covers most typing.
9. **Explorer context menu (right-click)** — with **Rename** (safe,
   unlike delete, which stays excluded by the security rules), reveal
   path, new file/folder here. Right-click is deeply expected.
10. **Session restore** — reopen the previous tabs when the screen
    opens; `workspace.json` already exists for exactly this kind of
    state.

## 3. UI/UX flexibility (the "flexible like VS Code" ask)

The current layout is fixed: explorer 236 px, agent 300 px, console
128 px, tabs 152 px, maximum 8 documents.

- **Resizable splitters** between panels (drag the card gaps) — the
  core of VS Code's flexibility and very achievable in IMGUI; persist
  sizes in `workspace.json`.
- **Collapsible panels** — ⌘B sidebar, ⌘J console, and make the rail
  icons real toggles instead of decoration (explorer / agent / console
  visibility). The rail is already drawn; it just doesn't do anything.
- **Tab strip scaling** — shrink tabs when many are open, close button
  on hover for inactive tabs, middle-click close, and raise the
  8-document cap once tabs compress.
- **Settings panel** — there are no user settings at all. A small
  settings card (font size separate from UI zoom, tab width, autosave
  on/off, EOL policy, theme accent) backed by a JSON file; the Window
  menu is the obvious entry point.
- **Word wrap toggle** — for prose/markdown files especially.
- **Cosmetics with outsized effect**: I-beam cursor over text, smooth
  scroll steps, hover states on tree rows already exist — scroll
  position indicators are the missing piece.

## 4. Functionality gaps that serve the vibecoding thesis

Ordered by how much they feed the product, not by VS Code parity:

1. **Interactive terminal** — ours is output-only; you cannot type a
   command. A persistent `zsh` child with stdin forwarding turns the
   TERMINAL tab into a real tool and subsumes run-plan R3's stdin item.
2. **Git awareness** — VS Code's identity is unthinkable without it,
   and the agent-review loop needs it more than we need it for humans:
   dirty/untracked badges in the tree, and above all a **diff viewer**
   — the agent dispatch flow ends in "review the diff", which currently
   has nowhere to render.
3. **Global search (⌘⇧F)** — search across the linked tree; also the
   foundation for the agent's "show me where" answers.
4. **Run plan R2/R3** — compiled languages, run configurations.
5. **Agent dispatch (R4)** — the Dispatch button is still a stub; this
   remains the milestone that makes the editor more than a curiosity.

## 5. Honest non-goals (declare, don't drift into)

- **LSP / IntelliSense / extensions** — an extension host is a product
  in itself. This project's thesis is that *the agent is the
  intelligence*; completions come from dispatching work, not from
  building a language server client in IMGUI.
- **Multi-cursor** — beloved, but the cost lands in every edit op,
  render path, and undo; revisit only after selection/undo are
  operation-based (C5).
- **IME composition** (Chinese/Japanese/Korean input) — `onTextInput`
  cannot render preedit text; a real fix needs deeper platform work.
- **Minimap, breadcrumbs, sticky scroll** — polish that buys little
  here.
- **Accessibility / screen readers** — IMGUI offers no path; noted as
  a real limitation of the approach, not a TODO.

## 6. The architectural ceiling

IMGUI has carried the editor much further than expected, and the
manual-input layer (Input System-only project) is already written. It
remains the right choice through sections 1–3. The honest trigger
points for a UI Toolkit migration are: rich text composition (diff
viewer with inline coloring), virtualized lists beyond simple
line-slicing (global search results), and text shaping (C3's proper
fix). Recommendation: build the diff viewer as the pilot UI Toolkit
panel when it comes, rather than migrating wholesale.

## 7. Suggested order

1. **Correctness sweep** — C1–C4 in one pass (EOL preservation,
   external-change guard, tab/wide-char rendering, desired column).
2. **Feel pass** — word ops, ⌘/, replace, line ops, go-to-line,
   scrollbars, auto-close brackets.
3. **Flexibility pass** — splitters, collapsible panels + live rail,
   settings panel, session restore, tab strip scaling.
4. **Navigation pass** — Quick Open, global search, context menus with
   rename.
5. **Thesis pass** — interactive terminal, git badges + diff viewer,
   then agent dispatch lands on top of all of it.
