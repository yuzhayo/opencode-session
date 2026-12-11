# opencode session launcher

A standalone Windows desktop browser for OpenCode session data, with permanent cleanup of unwanted sessions.

## What it does

- Lists each session's title, ID, project path, and latest conversation log date and time in a table on the left.
- Wraps long titles instead of shortening them with an ellipsis.
- Searches sessions by title, ID, or project path.
- Shows the selected conversation as chat bubbles in a panel on the right. Selecting a row enables **OPEN CONVERSATION**. Pressing it reads the latest saved messages and opens the conversation at the newest message (user messages on the right, assistant on the left, and tool, reasoning, and system entries in their own colours).
- Hides tool, reasoning, or system entries with three independent toggles; all three are on by default, so only user and assistant messages show until a toggle is turned off.
- **Open CLI** opens the row's session in a terminal at its project path. The launcher uses the installed CLI's full path and prefers the Desktop CLI binary if it is already running, so it can reuse that OpenCode service.
- **Open Desktop** opens the row's session through the installed OpenCode Desktop app's registered session link.
- Renames a session in place with its row's **Rename** button, like OpenCode's `/rename`.
- Selects rows like Explorer: left-click selects one, Ctrl+left-click toggles rows, Shift+left-click selects a range, Ctrl+A selects all.
- Deletes sessions permanently from the right-click menu or with the Del key.
- Remembers your layout, column widths, and sort order in `data\launcher-state.json` when the window closes.

Column sizes are stored as proportions for the title and path columns and as pixel widths for the other columns. Pixel widths are not re-scaled when the display scaling (DPI) changes.

## Permanent delete

Right-click one or more selected rows and choose **Delete session(s) permanently**, or press Del. A confirmation dialog shows how many sessions and messages will be removed, with the option defaulting to No.

Deletion removes the sessions and their messages from the live OpenCode database in one transaction. The launcher removes the deleted rows in place to preserve scroll position. Any manual backups stay as they were when created.

Do not delete a session you are actively using in OpenCode. There is no automatic active-session protection; the confirmation dialog is the safeguard.

## Rename a session

Click the **Rename** button on a row, type the new title, and confirm. The new title is saved directly in the live OpenCode database and appears in OpenCode itself.

Rename changes no messages, ids, or timestamps. Cancelling the dialog leaves the session untouched.

## Browsing data

The launcher reads the live OpenCode database on startup. Click **Reload** to reread the list and dates from OpenCode. Browsing is read-only and needs no workspace copy.

Conversations render whichever layout OpenCode used to store them: older versions keep assistant text in the message row, OpenCode 2.4.x keeps it in the `session_part` table, and both are shown the same way.

## Manual backup

To make or replace a point-in-time backup at `data\opencode-snapshot.db`, run:

```text
refresh-opencode-snapshot.bat
```

The backup uses the live database as a read-only source. It validates the new copy before replacing the previous one. Backup files are independent of the launcher view and its Rename and Delete actions.

Generated private data lives in `data\` and is excluded by `.gitignore`.

## Build

```powershell
.\build.ps1
```

The single-file application is created at:

```text
dist\opencode-session.exe
```

The version is defined once in `version.props` and stamped into the executable's assembly, file, and product metadata.

## Run

```powershell
.\dist\opencode-session.exe
```

The executable includes its .NET runtime and SQLite native library. The target Windows PC does not need a separate .NET installation.

The application icon source is `assets\app-icon.png`; Windows uses the packaged `assets\app-icon.ico`.

See [`TEMPLATE_GUIDE.md`](TEMPLATE_GUIDE.md) for the folder structure and standalone Windows template details.
