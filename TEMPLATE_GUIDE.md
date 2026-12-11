# opencode session launcher template

This project began as a reusable shell for small standalone Windows tools. Think of its foundation as an empty workshop: Windows, sizing, color, icon, and packaging are installed before feature-specific panels are added.

## Folder map

```text
opencode-session/
├─ assets/
│  ├─ app-icon.png          # Editable source image
│  └─ app-icon.ico          # Icon embedded into Windows and the executable
├─ src/
│  ├─ Program.cs            # Starts the application
│  ├─ SessionLauncherWindow.cs # Composes the two main panels
│  ├─ Features/Sessions/    # Session UI, live database reader, launch actions, and manual backup
│  ├─ Infrastructure/       # OpenCode discovery, workspace paths, and saved layout
│  ├─ UI/                   # Shared native UI theme
│  └─ WindowsDarkTitleBar.cs # Makes the native Windows title bar dark
├─ data/                    # Saved launcher settings and optional backup
├─ opencode-session-launcher.csproj # Application name and packaging settings
├─ build.ps1                # Creates the standalone executable
├─ refresh-opencode-snapshot.bat # Makes a manual backup without opening the UI
└─ dist/                    # Generated output; do not edit
```

`Program.cs` is the power switch. `SessionLauncherWindow.cs` connects the feature panels. `WindowsDarkTitleBar.cs` asks Windows to paint its own header black. The project file is the packing list that turns these pieces into one executable.

## Requirements

- Windows 10 version 1809 or newer
- x64 processor
- .NET 10 SDK on the build computer
- PowerShell

The finished executable is self-contained. Computers running it do not need a separate .NET installation.

## Create another opencode session launcher

1. Copy this folder to the new tool's location.
2. Do not copy generated `bin`, `obj`, `dist`, or `data` folders.
3. Open `opencode-session-launcher.csproj` and change:

   ```xml
   <AssemblyName>opencode-session</AssemblyName>
   ```

   The value becomes the executable's filename. For example, `PhotoTool` produces `PhotoTool.exe`.

4. Open `build.ps1` and update the executable name in its final `Write-Host` line.
5. Open `src/SessionLauncherWindow.cs` and change the window title:

   ```csharp
   Text = "opencode session launcher";
   ```

6. Keep the existing icons or replace both files in `assets`:
   - `app-icon.png` is the editable source image.
   - `app-icon.ico` is the actual Windows icon. It should contain common sizes such as 16, 32, 48, and 256 pixels.
7. Build the new tool:

   ```powershell
   .\build.ps1
   ```

8. Run the executable from `dist`.

## Current window settings

The native window is configured in `src/SessionLauncherWindow.cs`:

```csharp
Text = "opencode session launcher";
StartPosition = FormStartPosition.CenterScreen;
ClientSize = new Size(1500, 850);
MinimumSize = new Size(1000, 600);
BackColor = LauncherTheme.WindowBackground;
```

Change these values to adjust its title, opening position, size, minimum size, or background color.

## How the black Windows header works

The white area above a normal form belongs to Windows, not to the app's content. `WindowsDarkTitleBar.cs` calls the native Desktop Window Manager and enables `DWMWA_USE_IMMERSIVE_DARK_MODE` when the window handle is created.

This keeps standard Windows behavior—including dragging, minimizing, maximizing, closing, and system accessibility—without drawing a replacement header manually.

## How standalone packaging works

`opencode-session-launcher.csproj` contains the release settings:

```xml
<RuntimeIdentifier>win-x64</RuntimeIdentifier>
<SelfContained>true</SelfContained>
<PublishSingleFile>true</PublishSingleFile>
<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
<EnableCompressionInSingleFile>true</EnableCompressionInSingleFile>
```

- `win-x64` targets 64-bit Windows.
- `SelfContained` packs the .NET runtime with the application.
- `PublishSingleFile` bundles the application into one `.exe`.
- `IncludeNativeLibrariesForSelfExtract` keeps native dependencies such as SQLite inside that executable.
- Compression reduces the final file size.

The executable is larger than a framework-dependent app because it carries its own runtime, like a toolbox that includes its own tools instead of borrowing them from the target computer.

## Feature structure

Keep `Program.cs` as startup code only. Keep `SessionLauncherWindow.cs` focused on connecting panels and user actions. Put feature UI, application logic, and data readers in descriptive files under `src\Features`.

Example future shape:

```text
src/
├─ Features/
│  └─ Sessions/
│     ├─ SessionListPanel.cs
│     ├─ ConversationPanel.cs
│     ├─ SessionSnapshotService.cs
│     └─ SessionRepository.cs
├─ SessionLauncherWindow.cs
├─ Program.cs
└─ WindowsDarkTitleBar.cs
```

Each feature should act like a Lego block: it owns one job and plugs into the main window without turning `SessionLauncherWindow.cs` into one large file.

## Validate a change

Build with compiler warnings treated as errors:

```powershell
dotnet build .\opencode-session-launcher.csproj --configuration Release --warnaserror
```

Create the distributable executable:

```powershell
.\build.ps1
```

Then launch the generated file and confirm that the window opens, resizes, minimizes, maximizes, and closes normally.
