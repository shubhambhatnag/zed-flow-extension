# Zed Workspaces for Flow Launcher

Type **z** to list your Zed workspaces or **z** followed by part of a path to filter them. Press Enter to open a result. Shift+Enter or right-click offers **Open in Zed**. The most recently opened workspaces appear first, followed by the remaining projects in name order.

![Zed workspace search in Flow Launcher](./assets/search-example-fix.png)

## Requirements and installation

The C# plugin runs inside Flow Launcher 2.0 or later on Windows. Flow provides the .NET runtime. The plugin includes SQLite for Windows x64, x86, and ARM64 so it can read the strict tables in Zed's database on older Windows installations.

For Windows and SSH projects, the plugin looks for `zed.exe` on Flow's PATH, then in the user and machine PATH entries saved in Windows. This lets Flow find Zed even if you installed it after starting Flow. The plugin then checks the `bin` and root folders under `%LOCALAPPDATA%\Programs\Zed` and `%ProgramFiles%\Zed`. WSL projects use `zed` inside the default WSL distribution.

**Upgrading from Python with existing recents:** Run `./Save-LegacyHistory.ps1` in PowerShell before updating. The Python build kept `last_opened.json` inside the versioned plugin folder, which Flow deletes during an update. The script copies it into the plugin settings folder and keeps any history already there. For portable Flow, pass `-UserData 'C:\path\to\UserData'`. The existing database path and customized keyword carry over automatically.

Install a local build by entering `pm install C:\path\to\Flow.Launcher.Plugin.ZedWorkspaces.zip` in Flow. After publication, install **Zed Workspaces** from the Plugin Store, or use `pm update` for an installed copy.

## Workspace behavior

Each query reads Zed's SQLite database in read-only mode. Go to **Settings → Plugins → Zed Workspaces** to configure the plugin.

- **Zed Database File Path** defaults to `AppData/Local/Zed/db/0-stable/db.sqlite` relative to your home directory. Absolute paths and the `0-preview` and `0-nightly` directories also work.
- **Zed Executable Path** is optional. Set it to a specific Windows `.exe` to override automatic discovery. If the file moves, update the path or clear the field to resume automatic discovery.

- Windows projects open in Zed. For a missing local path, Enter opens the file browser root. The context menu still passes the original path to Zed.
- Paths starting with `/home/` or `/mnt/` open in the default WSL distribution. SSH metadata takes precedence and supplies the host, optional user and optional port.
- Search ignores case. Normalization collapses slash, case, and trailing-separator variants. The shortest original spelling supplies the result. Duplicate paths across SSH hosts follow the same rule as v1.7.
- The plugin remembers the last 100 distinct openings from either action. History lives in Flow's settings directory under `Plugins/Zed Workspaces/last_opened.json` and survives subsequent upgrades.

## Build and release

On Windows with the .NET 9 SDK, run `./build.ps1` from PowerShell. It runs the parity checks and writes the installable ZIP to `artifacts/Flow.Launcher.Plugin.ZedWorkspaces.zip`.

Pull requests and pushes to main run the same checks and produce a downloadable workflow artifact. Set a new numeric `Version` in `plugin.json` for each distributed build so Flow offers it to earlier testers. Update `RELEASE_NOTES.md` and push the matching tag (for example, `v2.0.1`). The workflow publishes the tested ZIP and optional history helper. Flow's store checks GitHub's latest stable release about every three hours and follows the existing plugin ID and ZIP filename. CDN propagation can take longer. [Flow Launcher store and update guide](https://github.com/Flow-Launcher/Flow.Launcher.PluginsManifest#plugin-updates)
