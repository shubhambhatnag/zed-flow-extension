## Upgrading from the Python plugin

Your Zed projects, custom database path, and Flow action keyword carry over. To keep the order of your recently opened workspaces, download **Save-LegacyHistory.ps1** from the release assets and run it in PowerShell **before updating**. For portable Flow, supply `-UserData 'C:\path\to\UserData'`. Flow deletes the old plugin folder on restart. Skipping this step resets the plugin's recent-workspace ranking.

## What changed

Zed Workspaces now runs inside Flow Launcher 2.0 or later using C#. The ZIP includes SQLite for Windows x64, x86, and ARM64. Python and a separate .NET SDK installation are unnecessary.

Use `z` to search Windows, WSL, and SSH projects. Enter opens a project, and Shift+Enter opens its context menu. For a manual upgrade, download **Flow.Launcher.Plugin.ZedWorkspaces.zip**, enter `pm update C:\path\to\Flow.Launcher.Plugin.ZedWorkspaces.zip` in Flow, and select the update result. For a first installation, use `pm install` with the same ZIP path. Restart Flow and check the version under **Settings → Plugins → Zed Workspaces**.
