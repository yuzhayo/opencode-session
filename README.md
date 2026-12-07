# opencode session launcher

A standalone Windows desktop browser for OpenCode session data, with permanent cleanup of unwanted sessions.

## What it does

- Lists each session's title, ID, project path, and latest conversation log date and time in a table on the left.
- Wraps long titles instead of shortening them with an ellipsis.
- Searches sessions by title, ID, or project path.
- Shows the selected conversation as chat bubbles in a panel on the right. The panel starts blank with an **OPEN CONVERSATION** button; selecting a row only arms that button, it never auto-loads, including after refresh or while searching. Pressing the button shows a loading state, then the conversation opens scrolled to the newest message (user messages on the right, assistant on the left, and tool, reasoning, and system entries in their own colours).
- Hides tool, reasoning, or system entries with three independent toggles; all three are on by default, so only user and assistant messages show until a toggle is turned off.
- Opens a session in a new terminal at its project path.
- Renames a session in place from its row **Rename** button, like OpenCode's `/rename`, and updates the title in the live database and the workspace copy.
- Selects rows like Explorer: left-click selects one, Ctrl+left-click toggles rows, Shift+left-click selects a range, Ctrl+A selects all.
- Deletes sessions permanently from the right-click menu or with the Del key.
- Remembers your column widths and sort order in `data\launcher-state.json`, saved once when the window closes; the sort is re-applied after every refresh, delete, or search.

Column sizes are stored as proportions for the title and path columns and as pixel widths for the ID and Open columns, so they survive a window resize. Pixel widths are not re-scaled when the display scaling (DPI) changes.

## Permanent delete

Right-click one or more selected rows and choose **Delete session(s) permanently**, or press Del. A confirmation dialog shows how many sessions and messages will be removed, with the option defaulting to No.

Deletion runs in one transaction per database: the live OpenCode database first, then the workspace copy. Sessions and their messages are removed from both, so a later refresh does not bring them back. The change also applies in OpenCode itself and cannot be undone.

Do not delete a session you are actively using in OpenCode. There is no automatic active-session protection; the confirmation dialog is the safeguard.

## Rename a session

Click the **Rename** button on a row, type the new title, and confirm. This is the same result as the `/rename` command inside OpenCode: only the session title changes. The new title is written to the live OpenCode database and to the workspace copy, so it survives a refresh and appears in OpenCode itself.

Rename changes no messages, ids, or timestamps. Cancelling the dialog leaves the session untouched.

## Browsing data

Browsing reads only `data\opencode-snapshot.db`, a copied workspace database. The table and conversation view never query the live OpenCode database, and browsing connections are read-only.

Conversations render whichever layout OpenCode used to store them: older versions keep assistant text in the message row, OpenCode 2.4.x keeps it in the `session_part` table, and both are shown the same way.

## Refresh the copy

Inside the application, click **Refresh copy**.

Alternatively, run:

```text
refresh-opencode-snapshot.bat
```

The refresh discovers the source path with `opencode debug paths db`, opens it read-only, creates a consistent SQLite online backup, validates the new file, and only then replaces the previous workspace copy. The live database is never modified by a refresh.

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
