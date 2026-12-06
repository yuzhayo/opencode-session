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
- Operator-approved exception: the confirmed right-click / Del-key session delete (`SessionDeleteService`) is the single approved writer to the live OpenCode database. It removes the chosen sessions and their messages from the live database and the workspace snapshot in one transaction per database, only after a confirmation dialog.
- Do not add other persistence, networking, or background services without approval.

## Change discipline

- Make focused changes and avoid speculative abstractions.
- Keep generated files out of source control.
- Build the release executable after application changes.
- Report any validation that could not be run.
