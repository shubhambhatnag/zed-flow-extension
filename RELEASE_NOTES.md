## Finding Zed on Windows

Windows and SSH workspaces can now open even if Flow started before Zed updated your PATH. The plugin checks the current Windows PATH entries and default installation folders. If you use a custom installation, set **Settings → Plugins → Zed Workspaces → Zed Executable Path** to your preferred `.exe`.

Flow stays responsive while the plugin searches. Each candidate is checked once per launch, and an extensionless shell script named `zed` can no longer take precedence over `zed.exe`. WSL workspaces still use the CLI inside WSL.

Thanks to @yixxus18 for the fix in #5.

## Upgrading from the Python plugin

Your Zed projects, custom database path, and Flow action keyword carry over. To keep the order of your recently opened workspaces, download **Save-LegacyHistory.ps1** from the release assets and run it in PowerShell **before updating**. For portable Flow, supply `-UserData 'C:\path\to\UserData'`. Flow deletes the old plugin folder on restart. Skipping this step resets the plugin's recent-workspace ranking.

## Installation

Use `z` to search Windows, WSL, and SSH projects. Enter opens a project, and Shift+Enter opens its context menu. For a manual upgrade, download **Flow.Launcher.Plugin.ZedWorkspaces.zip**, enter `pm update C:\path\to\Flow.Launcher.Plugin.ZedWorkspaces.zip` in Flow, and select the update result. For a first installation, use `pm install` with the same ZIP path. Restart Flow and check the version under **Settings → Plugins → Zed Workspaces**.
