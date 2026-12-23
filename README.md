# Zed Workspaces for Flow Launcher

Type **z** to list your Zed workspaces or **z** followed by part of a path to filter them. Press Enter to open a result. Shift+Enter or right-click offers **Open in Zed**. The most recently opened workspaces appear first, followed by the remaining projects in name order.

![Zed workspace search in Flow Launcher](./assets/search-example-fix.png)

## Requirements and installation

The C# plugin runs inside Flow Launcher 2.0 or later on Windows. Flow provides the .NET runtime. The plugin includes SQLite for Windows x64, x86, and ARM64 so it can read the strict tables in Zed's database on older Windows installations.

For local Windows and SSH projects, the plugin finds the Zed CLI in this order: the optional **Zed Executable Path** setting, `zed` on PATH (including the user and machine PATH stored in the registry, which covers Flow processes started before the installer updated PATH), then the default install folders `%LOCALAPPDATA%\Programs\Zed\bin\zed.exe`, `%LOCALAPPDATA%\Programs\Zed\Zed.exe`, `%ProgramFiles%\Zed\bin\zed.exe`, and `%ProgramFiles%\Zed\Zed.exe`. If Zed still cannot be found, opening a workspace shows a clear error with the paths that were checked instead of crashing. For WSL projects, `zed` must be available inside the default WSL distribution.

**Upgrading from Python with existing recents:** Run `./Save-LegacyHistory.ps1` in PowerShell before updating. The Python build kept `last_opened.json` inside the versioned plugin folder, which Flow deletes during an update. The script copies it into the plugin settings folder and keeps any history already there. For portable Flow, pass `-UserData 'C:\path\to\UserData'`. The existing database path and customized keyword carry over automatically.

Install a local build by entering `pm install C:\path\to\Flow.Launcher.Plugin.ZedWorkspaces.zip` in Flow. After publication, install **Zed Workspaces** from the Plugin Store, or use `pm update` for an installed copy.

## Workspace behavior

Each query reads Zed's SQLite database in read-only mode. Go to **Settings → Plugins → Zed Workspaces** to change **Zed Database File Path** or the optional **Zed Executable Path**. The database path defaults to `AppData/Local/Zed/db/0-stable/db.sqlite` relative to your home directory; absolute paths and the `0-preview` and `0-nightly` directories also work. Leave the executable path empty unless Zed is installed in a custom location and is not on PATH.

- Windows projects open in Zed. For a missing local path, Enter opens the file browser root. The context menu still passes the original path to Zed.
- Paths starting with `/home/` or `/mnt/` open in the default WSL distribution. SSH metadata takes precedence and supplies the host, optional user and optional port.
- Search ignores case. Normalization collapses slash, case, and trailing-separator variants. The shortest original spelling supplies the result. Duplicate paths across SSH hosts follow the same rule as v1.7.
- The plugin remembers the last 100 distinct openings from either action. History lives in Flow's settings directory under `Plugins/Zed Workspaces/last_opened.json` and survives subsequent upgrades.

## Build and release

On Windows with the .NET 9 SDK, run `./build.ps1` from PowerShell. It runs the parity checks and writes the installable ZIP to `artifacts/Flow.Launcher.Plugin.ZedWorkspaces.zip`.

Pull requests and pushes to main run the same checks and produce a downloadable workflow artifact. Set a new numeric `Version` in `plugin.json` for each distributed build so Flow offers it to earlier testers. Update `RELEASE_NOTES.md` and push the matching tag (for example, `v2.0.1`). The workflow publishes the tested ZIP and optional history helper. Flow's store checks GitHub's latest stable release about every three hours and follows the existing plugin ID and ZIP filename. CDN propagation can take longer. [Flow Launcher store and update guide](https://github.com/Flow-Launcher/Flow.Launcher.PluginsManifest#plugin-updates)
