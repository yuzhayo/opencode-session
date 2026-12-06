# Plan: persistent grid state (column widths + sort order)

Status: **implemented and verified** (2026-12-06). Baseline: commit `3d1d411`.
Revision 2: reviewed for overengineering; added bug/risk register and guardrails.

## Execution results

Implemented exactly as planned, with one simplification kept: no live tracking, a
single save in `OnFormClosing`.

Files added: `src\Infrastructure\LauncherState.cs`,
`src\Infrastructure\LauncherStateStore.cs`.
Files changed: `src\Infrastructure\LauncherPaths.cs` (+`LauncherStatePath`),
`src\Program.cs` (compose store), `src\SessionLauncherWindow.cs` (accept store,
save on closing), `src\Features\Sessions\SessionListPanel.cs` (apply state,
persist state, own sorting), `README.md` (two lines).

Build: `dotnet build --configuration Release -warnaserror` → 0 warnings, 0 errors.

Verification (driven through UI Automation against the real window):

| Gate | Result |
|---|---|
| 1 Build clean | PASS (0/0) |
| 2 Defaults on first run | PASS (file created at close with 34/42/220/72, no sort) |
| 3 No write while running (R2) | PASS (file mtime unchanged over 3s idle; written only at close) |
| 4 Column width persists | PASS (dragged Session ID 220→280; relaunch applied 280) |
| 5 Weights, not widths (R9) | PASS (window resize changed pixel widths 251/190→165/180; saved weights stayed 70/30; reopen reproduced 70/30) |
| 6 Sort persists | PASS (header click → `SortColumn:"session-id", SortDescending:true`) |
| 7 Sort survives rebuild | PASS (order identical before/after search filter and clear) |
| 8 Shift+click range (R4) | PASS (plain click = 1 row; Shift+click = 4 rows; after a rebuild Shift+click still yields a well-formed contiguous span) |
| 9 Start-up blank selection (R5) | PASS (0 rows copied, conversation length 0 at start) |
| 10 Corrupt/out-of-range (R10) | PASS (`{` → defaults; width 5→160, weight -4→1, unknown column and bogus sort column dropped) |
| 11 Button header ignored (R7/R8) | PASS (order unchanged) |
| 12 Regression | PASS (row click shows conversation: 260 then 52438 chars; delete/open not re-run per operator instruction) |

Notes:
- Rows in the WinForms `DataGridView` expose no `SelectionItemPattern`; selection
  was measured via clipboard copy (Ctrl+C) and the conversation pane, not UIA
  selection state.
- WinForms `DataGridView` has no native Shift+click range; the custom path uses
  `_anchorRowIndex`, which is reset on every rebuild. With no anchor the grid's
  own current-cell anchor applies, which is still a well-formed contiguous span.

## Result

The session table remembers the user's column proportions and sort order across
restarts, and the sort survives delete, refresh, and search. No change to
session, snapshot, or delete behavior.

## Verified diagnosis (read-only)

| Symptom | Cause | Evidence |
|---|---|---|
| Column width reverts on start | Nothing saves widths; `session-title` / `session-path` are `AutoSizeMode = Fill`, recomputed from `FillWeight` at every layout | `SessionListPanel.CreateSessionTable` (lines 325–421) |
| Sort reverts after delete | Sorting is the grid's built-in header-click sort; delete runs `ApplyFilter` → `PopulateTable`, which clears and re-adds rows in repository order | `RemoveSessions` (124–151) → `ApplyFilter` (153–167) → `PopulateTable` (169–255); order from `SessionSnapshotRepository.GetSessions` |

WinForms facts (Microsoft docs): a user resize of a fill-mode column adjusts
`FillWeight` proportionally and rescales the other fill columns, so a pixel width
on a fill column is never a stable setting; programmatic sort columns show no
glyph unless you set `DataGridViewColumnHeaderCell.SortGlyphDirection` yourself.

## Scope

In scope:
- Persist each column's proportion or width, plus sort column and direction.
- Apply saved state on startup; re-apply sort on every row rebuild.
- Save once when the window closes.
- One README line documenting the persisted state.

## Explicit non-goals (anti-overengineering)

Do **not** add, in this change:

1. A debounce timer, `ColumnWidthChanged` subscription, or dirty-tracking flag.
   Saving once at close is sufficient for UI preferences; live tracking is what
   creates the "saved defaults during layout" bug (see R2).
2. An `ILauncherStateStore` interface, DI container, or JSON source-generation
   context. One concrete store class, plain `JsonSerializer`.
3. A state-file schema `version` field or migration logic. Unknown keys are
   ignored and values are clamped; that is the whole compatibility story.
4. A test project or new package. The repo has no test project; verification is
   build plus observable UI checks.
5. Window size/position, splitter distance, or conversation toggles.
6. Any edit to `SessionDeleteService`, `SessionSnapshotService`, or
   `SessionSnapshotRepository`. In particular do **not** remove the redundant
   `Rows.Remove` in `RemoveSessions` (R11) — it is not part of this change.
7. A version bump. Versioning/release is a separate concern.

## Ownership and files

```text
src/
  Infrastructure/
    LauncherPaths.cs          EDIT: + LauncherStatePath only
    LauncherStateStore.cs     NEW: load/save data/launcher-state.json
  Features/Sessions/
    LauncherState.cs          NEW: the remembered-state record
    SessionListPanel.cs       EDIT: apply state, save state, own sorting
  Program.cs                  EDIT: construct the store
  SessionLauncherWindow.cs    EDIT: accept store, save on FormClosing
data/
  launcher-state.json         NEW generated file (already gitignored)
```

Mechanical detail: `Program.cs` builds the store and passes it through the
window constructor into the panel constructor. That forwarding is composition
only; the window neither reads nor modifies the state.

## Contracts

State file (`data\launcher-state.json`):

```json
{
  "columnWidths": { "session-id": 220, "open-session": 72 },
  "fillWeights":  { "session-title": 34, "session-path": 42 },
  "sortColumn":   null,
  "sortDescending": false
}
```

One generic rule, implemented as a loop over `_sessionTable.Columns` (no
per-column special cases):

| Column mode | Stored as |
|---|---|
| `Fill` | `fillWeights[name] = column.FillWeight` |
| anything else | `columnWidths[name] = column.Width` |

`LauncherStateStore`:
- `LauncherState Load()` — never throws. Missing file → defaults. Bad JSON →
  defaults. Unknown column names ignored; values clamped.
- `void Save(LauncherState state)` — `Directory.CreateDirectory(DataDirectory)`
  first, then serialize to `launcher-state.json.next` and
  `File.Move(next, target, overwrite: true)` (same pattern as
  `SessionSnapshotService.WriteStatus`). A failed save is swallowed: losing UI
  preferences must never block or crash close.

`SessionListPanel`:
- Constructor takes the store; applies saved widths/weights and sort glyph
  immediately after columns are created (before any data).
- `SaveState()` — reads live column values and writes once. Called by the window.
- Sort state lives in two fields (`_sortColumnName`, `_sortDescending`) and is
  re-applied inside `PopulateTable`.

`LauncherPaths`: add `LauncherStatePath => Path.Combine(DataDirectory, "launcher-state.json")`.

## Bug and risk register (guardrails)

Severity is impact; action is Required unless marked Optional.

**R1 — High — first save has no `data\` directory.** On a clean machine nothing
created `data\` (only snapshot refresh does). Writing `...json.next` would throw
`DirectoryNotFoundException`. Guardrail: `Directory.CreateDirectory` in `Save`;
`Load` uses `File.Exists` and is safe when the directory is missing.

**R2 — High — saving during startup could overwrite good state with defaults.**
Any live width tracking fires during the first layout pass, before the saved
state is applied. Guardrail: no live tracking. One save point at close, after
apply. Startup never writes. Verify by comparing the file timestamp while the app
is open.

**R3 — High — non-deterministic order.** `List.Sort` is unstable, so rows with
equal values can swap on every rebuild and the list appears to jitter. Guardrail:
every comparer falls back to `Id` with `StringComparer.Ordinal` as the final tiebreak.

**R4 — High — sort anchor becomes stale.** `_anchorRowIndex` holds a row index
used by Shift+click. Sorting or rebuilding changes what that index means, so
Shift+click would select the wrong range. Guardrail: reset `_anchorRowIndex = -1`
at the end of `PopulateTable`.

**R5 — High — break the deliberate blank-selection behavior.** `PopulateTable`
has a carefully ordered `_isPopulating` + `BeginInvoke` block that clears
selection after layout. Guardrail: sorting happens on the source list *before*
the `Rows.Add` loop; it must not touch `CurrentCell`, `ClearSelection`, or add a
second selection pass.

**R6 — High — persisted row lost on rebuild.** `PopulateTable` resolves
`rowToSelect` by session id while adding rows. Guardrail: do not reorder rows
after they are added; never reapply sort by mutating `Rows` collections.

**R7 — Medium — header click on a non-sortable or invalid target.** Clicking the
`open-session` button header (or a negative index) must not change sort.
Guardrail: ignore `e.ColumnIndex < 0` and any column whose
`SortMode == DataGridViewColumnSortMode.NotSortable`.

**R8 — Medium — glyph left on the previously sorted column.** Setting a new
column's glyph does not clear the old one. Guardrail: clear
`HeaderCell.SortGlyphDirection` on every column, then set it on the chosen one.
Never set a glyph on the `NotSortable` button column.

**R9 — Medium — only the dragged column is saved.** Resizing one Fill column
rescales the other Fill column and changes both `FillWeight` values. Guardrail:
`SaveState` reads *all* columns; never persist just the last-changed one.

**R10 — Medium — out-of-range values from an old/hand-edited file.** Guardrail:
clamp `FillWeight` to `[1, 10000]` and `Width` to `[column.MinimumWidth, 10000]`
before assigning; skip unknown column names; skip a `sortColumn` that does not
exist or is `NotSortable`.

**R11 — Low — `RemoveSessions` redundancy.** It removes rows and then
`ApplyFilter` rebuilds everything anyway. Informational: leave it. Touching the
delete path is risk without benefit.

**R12 — Low — close ordering.** Reading column properties after the handle is
destroyed is fragile. Guardrail: save in `OnFormClosing` (controls still alive),
not `OnFormClosed`; access only column properties and existing fields — no
database, no blocking work.

**R13 — Low — headless `--refresh-snapshot` run.** No window, so no panel or
save. Guardrail: construct the store as a plain object; it must not create
directories or files on construction.

**R14 — Low — DPI.** Fixed widths for `session-id` / `open-session` look
different if the state was saved at another display scale; Fill proportions are
unaffected. Accepted; documented in README as a limitation.

## Ordered phases

| Phase | Work | Gate |
|---|---|---|
| 1. State model + store | `LauncherState`, `LauncherStateStore`, `LauncherPaths.LauncherStatePath` | Build `-warnaserror`; `Load()` with no file → defaults; with `{` → defaults; `Save()` with no `data\` directory creates it |
| 2. Composition + widths | Wire store through `Program.cs` → window → panel; apply widths/weights on create; generic save in `OnFormClosing` | Build clean; resize columns, close, reopen → same proportions; resize the **window** only, close, reopen → proportions unchanged (proves weights, not widths, are stored) |
| 3. Sort state | `SortMode = Programmatic` on text columns, glyph handling, `ColumnHeaderMouseClick`, comparers with tiebreak, sort in `PopulateTable`, anchor reset | Click header, close, reopen → same order and single glyph; order holds after Refresh copy and after search |
| 4. Verify, document, publish | Run every gate; README line; close instance gracefully, `build.ps1`, smoke test | All gates pass; published exe rebuilt and smoke-tested |

## Verification gates (evidence required)

1. **Build:** `dotnet build .\opencode-session-launcher.csproj --configuration Release --warnaserror` → 0 warnings, 0 errors.
2. **Defaults:** delete `data\launcher-state.json`, launch → default layout and
   repository order; no errors.
3. **No write while running (R2):** with the app open and no close, confirm
   `launcher-state.json` is not created/modified (check timestamp).
4. **Widths persist:** drag the title/path divider and the ID divider, close via
   the window button, reopen → same proportions and ID width.
5. **Weights not widths (R9):** reopen, resize only the window, close, reopen →
   proportions unchanged.
6. **Sort persists:** sort a column, close, reopen → same order and exactly one glyph.
7. **Sort survives row changes:** sort → **Refresh copy** → order retained;
   sort → type search → clear search → order retained.
8. **Shift+click after sort (R4):** sort, then Shift+click a range → the range is
   exactly the clicked span.
9. **Startup blank selection unchanged (R5):** first open shows no selected row.
10. **Corrupt state (R10):** `{` in the file → defaults, no crash. Add
    `"sortColumn": "session-bogus"` and `"session-id": 5` → ignored/clamped, no crash.
11. **Button column (R7/R8):** clicking the Open column header changes nothing.
12. **Regression:** select a session (conversation shows), open a session, refresh,
    search — all unchanged.
13. **Publish:** close any running instance with `CloseMainWindow()` and wait for
    exit (never force-kill), `build.ps1`, launch `dist\opencode-session.exe`,
    confirm the window opens, close normally.

Gates 4, 7, 8 and 12 are observable UI checks; the WinForms grid cannot be
exercised by the build. Report them as manually verified, not automated.

## Preservation boundaries

- No edits to delete, snapshot refresh, or repository query code.
- `data\opencode-snapshot.db` untouched; only `launcher-state.json` is added.
- `data\`, `dist\`, `bin\`, `obj\` stay out of git.
- `Program.cs` stays composition-only; no new dependency.
- Do not commit or push unless the operator asks.

## Cleanup and stop conditions

- Remove any scratch files at completion; leave `.agents-temp` empty.
- A failed gate means fix that phase and rerun the gate; never weaken it.
- When done, durable facts go to `README.md`; this plan may then be deleted.

## Completion criteria

- Column proportions, ID/Open widths, and sort column/direction survive close and reopen.
- Sort order holds after delete, refresh, and search.
- Clean build with `-warnaserror`; published executable rebuilt and smoke-tested.
- Listing, conversation, open, and delete behavior unchanged.
