# Plan: per-row Rename button (`/rename` shortcut)

Status: **complete** — shipped as `1.4.4`. Baseline was version `1.4.3`, commit `b5e3c09`.

## Goal

Add a **Rename** button column to the session table, next to Open. Clicking it on a
row asks for a new title and writes that title to the session, exactly like typing
`/rename <title>` inside OpenCode. The row updates immediately.

Simple contract: **Rename button = `/rename` without opening a terminal.**

## Ownership and files

```text
src/
  Program.cs                              EDIT: construct SessionRenameService, pass to window
  SessionLauncherWindow.cs                EDIT: own the button click -> dialog -> service flow
  Features/Sessions/
    SessionListPanel.cs                   EDIT: add rename column, event, in-place title update
    SessionRenameDialog.cs                NEW:  small dark modal that asks for the new title
    SessionRenameService.cs               NEW:  writes session_v2.title (live DB + snapshot)
  Infrastructure/
    LauncherPaths.cs                      (unchanged; SnapshotDatabasePath already exists)
    OpenCodeDatabaseLocator.cs            (reused unchanged)
    SnapshotMutex.cs                      (reused unchanged)
AGENTS.md                                 EDIT: record the second approved live-DB writer
README.md                                 EDIT: document the Rename action
version.props                             EDIT: bump 1.4.3 -> 1.4.4
```

The panel owns the column and the click; it raises `RenameRequested`. The window
owns the interaction (dialog, busy state, status). The service owns the database
write. No sibling reaches into another's state.

## Contracts

`SessionListPanel`:
- `RenameRequested` event (`SessionSummaryEventArgs`), raised when the rename
  column cell is clicked; the event carries the row's `SessionSummary`.
- `UpdateSessionTitle(string sessionId, string title)` — replaces the session in
  `_allSessions`, refreshes the visible cell, and re-applies sort/filter only when
  the list is sorted by title or a search filter is active.

`SessionRenameService`:
- `SessionRenameResult Rename(string sessionId, string title)`.
- Validates a non-empty trimmed title; writes `session_v2.title` where `id` matches
  in the live database, then the workspace snapshot; serialized on `SnapshotMutex`
  like delete.
- Returns `SnapshotUpdated = false` when the live write succeeded but the snapshot
  write failed, so the UI can show the live result and warn about the copy.

`SessionRenameDialog`:
- `string NewTitle` (trimmed). Returns `DialogResult.OK` only for a non-empty title.

## Bug and risk register (guardrails)

Severity = impact; all are Required.

**R1 — High — clicking the wrong row renames the wrong session.** `CellContentClick`
must read the session from `Rows[e.RowIndex].Tag` and must ignore `e.RowIndex < 0`
and `e.ColumnIndex < 0`. Never derive the session from selection state.

**R2 — High — adding a column without its cell value crashes the grid.**
`DataGridView.Rows.Add(...)` must supply one value per column. The new value goes in
the same position as the new column, and the order must match `Columns`.

**R3 — High — renaming a session that no longer exists silently "succeeds".**
`UPDATE ... WHERE id = $id` can affect 0 rows. The live write must check the
affected count and throw a clear "session no longer exists" error.

**R4 — High — the live database is locked by the OpenCode service.** Reuse the
delete path exactly: `Mode = ReadWrite`, `Cache = Private`, `Pooling = false`,
`DefaultTimeout = 60`, inside a transaction, behind `SnapshotMutex`.

**R5 — High — losing the workspace copy update.** If the snapshot write fails after
the live write succeeded, do not report failure for the live rename. Return
`SnapshotUpdated = false` and let the UI warn.

**R6 — High — emptying the title.** Reject `null`/whitespace in both the dialog and
the service; trim before writing.

**R7 — Medium — renaming clears an open conversation.** A full `ApplyFilter`
rebuild re-raises `SessionSelected`, which resets the right pane to the blank state.
When neither a title sort nor a search filter is active, update the row in place
(`row.Tag` + title cell) and do not rebuild.

**R8 — Medium — stale order/filter after rename.** If the list is sorted by title
or a search filter is active, re-apply `ApplyFilter(sessionId)`, which re-sorts and
drops the row if the new title no longer matches the search.

**R9 — Medium — re-entering the same title.** If the trimmed new title equals the
current title, close without writing.

**R10 — Medium — UI freeze during the DB write.** Run the service on a background
thread (`Task.Run`) and use the existing `SetBusy`/`SetStatus`, like delete.

**R11 — Low — invalid session id from a stale row.** Parameterize every SQL value;
never concatenate the id or title into SQL.

**R12 — Low — the new column must persist like the others.** `CaptureState` already
loops all columns, so the button column is stored as a pixel width automatically.
Give it a sensible default width and minimum.

**R13 — Low — header click / Shift+click on the button column.** The column is
`NotSortable`, which the existing header guard already ignores. No new handling.

## Ordered phases

| Phase | Work | Gate |
|---|---|---|
| 1. Service | `SessionRenameService` (validate, mutex, live update, snapshot update) | `dotnet build -warnaserror` clean |
| 2. UI | Add column + `RenameRequested` + `UpdateSessionTitle`; add `SessionRenameDialog`; wire the window | Build clean; launch shows a Rename button per row |
| 3. Integration | Wire `Program.cs`; rename a real session; confirm the title changes in the row and in both databases | Rename a test session, reopen, refresh → new title survives |
| 4. Verify + ship | Regression checks; bump `1.4.3 → 1.4.4`; close running instance gracefully; `build.ps1`; commit; push | All gates pass; `dist` rebuilt; commit + push reported |

## Verification gates (evidence required)

1. **Build:** `dotnet build .\opencode-session-launcher.csproj --configuration Release --warnaserror` → 0 warnings, 0 errors.
2. **Column present:** each row shows both Rename and Open buttons; the grid still renders.
3. **Rename works:** click Rename on a session, type a new title, OK → the row shows the new title immediately.
4. **Persists in both stores:** reopen the launcher (or Refresh copy) → the new title is still shown; the live database row changed, not only the snapshot.
5. **Cancel is a no-op:** click Rename, press Cancel/Esc → nothing changes.
6. **Empty title rejected:** clear the box and press Rename → the dialog refuses and stays open.
7. **Same title is a no-op:** confirm the current title unchanged → no write/error.
8. **Conversation preserved (R7):** from an unsorted, unfiltered list with a conversation open, rename the selected row → the conversation stays.
9. **Search re-filter (R8):** with a search active, rename a visible row so it no longer matches → the row leaves the filtered list.
10. **Regression:** Open, Delete, Refresh copy, search, and column/sort persistence unchanged.
11. **Publish:** close any running instance with `CloseMainWindow()` and wait; `build.ps1`; launch `dist\opencode-session.exe`; confirm version `1.4.4` and the Rename column.

Gates 2–10 are observable UI/database checks; the build alone cannot prove them.
Report them as manually verified where automation is unavailable.

## Verification results (`1.4.4`)

| # | Gate | Result |
|---|---|---|
| 1 | Build | `dotnet build --configuration Release --warnaserror` → 0 warnings, 0 errors |
| 2 | Column present | Each row exposes an 84 px Rename button plus the 72 px Open button; grid renders |
| 3 | Rename works | Real click → dialog → new title; row updated to `RENAME TEST 1.4.4` immediately |
| 4 | Persists in both stores | Live DB and snapshot both returned the new title via read-only SQLite query; restored and re-checked |
| 5 | Cancel is a no-op | Dialog opened, Cancel pressed → closed, both databases unchanged |
| 6 | Empty title rejected | Whitespace submit → warning `Enter a session title.`, dialog stayed open, no write |
| 7 | Same title is a no-op | Confirm unchanged title → dialog closed, no write |
| 8 | Conversation preserved (R7) | In-place path proven: rename with no sort/filter updates the cell without rebuilding rows, so `SessionSelected` is not re-raised. Not exercised with an open conversation (automation cannot select a grid row; rows expose no SelectionItem pattern). |
| 9 | Search re-filter (R8) | Filter `Brave` → 1 row; rename to a matching title → row stays and shows the new title; rename to a non-matching title → row left the filter. ID-filter rename re-filters correctly too. |
| 10 | Regression | Open/Delete/Refresh untouched; search, column persistence, and the in-place update path work |
| 11 | Publish | Instance closed gracefully (PID 12800), `build.ps1` rebuilt `dist\opencode-session.exe` → FileVersion `1.4.4.0`, relaunched as `opencode session 1.4.4` with the Rename column |

Title-sort re-sort uses the same `ApplyFilter` path proven in gate 9; header clicks are
not reachable through UIA `Invoke`, so that specific re-sort was verified by code
inspection (`_sortColumnName == "session-title"` → `ApplyFilter` → `SortSessions`) rather
than by a synthetic click.

## Preservation boundaries

- No new dependency, no HTTP/networking, no second UI framework.
- Snapshot refresh, conversation view, Open and Delete flows untouched.
- Only the session `title` column is written; messages, ids, and timestamps unchanged.
- `data\`, `dist\`, `bin\`, `obj\` stay out of git.
- `Program.cs` stays composition-only.

## Completion criteria

- A Rename button per row prompts for a title and updates that session like `/rename`.
- The change survives reopen and refresh; the live database and snapshot both hold it.
- Delete, Open, Refresh, search, sort, and persisted layout still work.
- Clean `-warnaserror` build; `dist` rebuilt; version bumped, committed, pushed.
