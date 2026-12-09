# Run before upgrading a Python installation. For portable Flow, pass -UserData <UserData folder>.
param([string]$UserData = (Join-Path $env:APPDATA 'FlowLauncher'))
$ErrorActionPreference = 'Stop'
$destination = Join-Path $UserData 'Settings/Plugins/Zed Workspaces/last_opened.json'
if (Test-Path -LiteralPath $destination) { Write-Output 'History is already in the settings folder.'; return }

$plugins = Join-Path $UserData 'Plugins'
$history = Get-ChildItem -LiteralPath $plugins -Directory -Filter 'Zed Workspaces*' |
    ForEach-Object {
        $metadata = Join-Path $_.FullName 'plugin.json'
        $file = Join-Path $_.FullName 'last_opened.json'
        if ((Test-Path -LiteralPath $metadata) -and (Test-Path -LiteralPath $file)) {
            $plugin = Get-Content -LiteralPath $metadata -Raw | ConvertFrom-Json
            if ($plugin.ID -eq '91a89d52b8bd4a1ebfde9d09b7b5803b' -and $plugin.Language -eq 'python') {
                Get-Item -LiteralPath $file
            }
        }
    } | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if ($history) {
    [IO.Directory]::CreateDirectory((Split-Path $destination)) | Out-Null
    [IO.File]::Copy($history.FullName, $destination, $false)
    Write-Output "Saved workspace history to $destination"
} else {
    Write-Output 'No Python workspace history found.'
}
