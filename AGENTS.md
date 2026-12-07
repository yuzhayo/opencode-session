# opencode session launcher Agent Rules

## Scope

These rules apply to this repository. Preserve user instructions and keep the tool as a small, standalone Windows desktop application.

## Project shape

```text
src/               # Application source
assets/            # Application icon source and Windows icon
data/              # Generated read-only OpenCode database snapshot
opencode-session-launcher.csproj # Build and publish configuration
build.ps1          # Reproducible release build
refresh-opencode-snapshot.bat # Independent snapshot refresh entrypoint
dist/              # Generated standalone executable
```

## Architecture

- Keep `src/Program.cs` limited to application startup.
- Keep window presentation and interaction in its owning window class.
- Add feature folders only when real features are introduced.
- Prefer Windows and .NET platform APIs over third-party dependencies.
- The approved persistence is a workspace SQLite snapshot; session browsing must never write to the live OpenCode database.
- Conversation content has two layouts in OpenCode's data: pre-2.4 versions embed assistant items in `session_message.data.content`, and 2.4.x stores the same items in `session_part` (one row per `text`/`reasoning`/`tool` item, ordered by `ordinal`). `SessionSnapshotRepository` must read both; removing the `session_part` fallback makes 2.4.x conversations render prompts with no agent bubbles.
- Operator-approved exceptions are the two session writers:
  - `SessionDeleteService` — the confirmed right-click / Del-key delete. It removes the chosen sessions and their messages from the live database and the workspace snapshot in one transaction per database, only after a confirmation dialog.
  - `SessionRenameService` — the per-row Rename button. It updates only `session_v2.title` for the chosen session in the live database and the workspace snapshot, after the new title is confirmed in a dialog. It changes no messages, ids, or timestamps.
- Do not add other persistence, networking, or background services without approval.

## Change discipline

- Make focused changes and avoid speculative abstractions.
- Keep generated files out of source control.
- Build the release executable after application changes.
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
