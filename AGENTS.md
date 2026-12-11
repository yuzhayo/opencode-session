# opencode session launcher Agent Rules

## Scope

These rules apply to this repository. Preserve user instructions and keep the tool as a small, standalone Windows desktop application.

**Latest change:** Read the live OpenCode database and add separate Open CLI and Open Desktop row actions.

## Project shape

```text
src/Features/Sessions/ # Session UI, browsing, launching, confirmed writes, and manual backups
src/Infrastructure/    # OpenCode CLI and database discovery, launcher paths, and saved layout
assets/            # Application icon source and Windows icon
data/              # Generated launcher settings and optional manual backup files
opencode-session-launcher.csproj # Build and publish configuration
build.ps1          # Reproducible release build
refresh-opencode-snapshot.bat # Independent manual backup entrypoint
dist/              # Generated standalone executable
```

## Architecture

- Keep `src/Program.cs` limited to application startup.
- Keep window presentation and interaction in its owning window class.
- Add feature folders only when real features are introduced.
- Prefer Windows and .NET platform APIs over third-party dependencies.
- `SessionRepository` reads the live database using read-only connections. All database actions use the target resolved for the loaded list. **Reload** reads fresh data. The headless backup command is independent of the GUI.
- Conversation content can be embedded in `session_message.data.content` or stored in `session_part` (one row per `text`/`reasoning`/`tool` item, ordered by `ordinal`). Read both layouts in one read transaction for a consistent transcript on the live database.
- `OpenCodeCliLocator` owns installed CLI discovery. `OpenCodeSessionLauncher` opens the clicked session using the CLI or Windows' registered Desktop session link.
- Operator-approved exceptions are the two session writers:
  - `SessionDeleteService` — the confirmed right-click / Del-key delete. It removes the chosen sessions and their messages from the live database in one transaction, only after a confirmation dialog.
  - `SessionRenameService` — the per-row Rename button. It updates only `session_v2.title` for the chosen session in the live database after the new title is confirmed in a dialog.
- Do not add other persistence, networking, or background services without approval.

## Change discipline

- Make focused changes and avoid speculative abstractions.
- Keep generated files out of source control.
- Build the release executable after application changes.
- Test destructive actions against isolated sample data. Launch the verified release executable with the saved layout and leave it open.
- Report any validation that could not be run.

## Version, commit, and push (every completed change)

Every completed change to this repository must end with all four steps below,
before it is reported as done. Do not leave a finished change uncommitted.

1. **Bump the version** in `version.props` — the single source of version truth.
   Advance the `AppVersion` counter `X.Y.Z` by one step: increment `Z`; at `9`
   carry into `Y`, and from `Y.9` carry into `X` (`1.0.9` → `1.1.0`, `1.9.9` →
   `2.0.0`). `Y` and `Z` stay single digits; `X` has no upper bound. See the
   global completed-change rule for the full scheme.
2. **Rebuild** with `build.ps1` so `dist\opencode-session.exe` carries the new
   version. If an `opencode-session` process is running it locks the published
   executable, so terminate it first: close it gracefully, and force-kill it
   only if it does not exit within a short wait. Never start a rebuild while the
   running instance is still holding `dist\opencode-session.exe`.
3. **Commit** the change with a concise, descriptive message.
4. **Push** the commit to `origin` (`main`).

Rules:

- Never commit a change that has not passed its build and verification; fix it
  first.
- Never commit `data\`, `dist\`, `bin\`, or `obj\`; they stay gitignored.
- Do not skip the bump, commit, or push because a change is small.
- If any step fails, complete all four before reporting; otherwise stop and
  report the exact blocked step instead of claiming the change is done.
- Report the bumped version, the commit, and the push result.
