$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot | Split-Path
$metadata = Get-Content -Raw -LiteralPath (Join-Path $root 'plugin.json') | ConvertFrom-Json
if ($metadata.ID -cne '91a89d52b8bd4a1ebfde9d09b7b5803b' -or $metadata.ActionKeyword -cne 'z') {
    throw 'The upgrade must keep the original plugin ID and default keyword.'
}
$scratch = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('zed-upgrade-' + [guid]::NewGuid()))
try {
    foreach ($portable in $false, $true) {
        $appData = Join-Path $scratch.FullName 'Roaming'
        $profile = if ($portable) { Join-Path $scratch.FullName 'Portable/UserData' } else { Join-Path $appData 'FlowLauncher' }
        $old = [IO.Directory]::CreateDirectory((Join-Path $profile 'Plugins/Zed Workspaces-1.7'))
        $settings = [IO.Directory]::CreateDirectory((Join-Path $profile 'Settings/Plugins/Zed Workspaces'))
        $oldHistory = Join-Path $old.FullName 'last_opened.json'
        $newHistory = Join-Path $settings.FullName 'last_opened.json'
        $customPath = Join-Path $settings.FullName 'Settings.json'
        $history = '["c:/first|false|||","/home/me/second|true|box|me|22"]'
        [IO.File]::WriteAllText($oldHistory, $history)
        [IO.File]::WriteAllText((Join-Path $old.FullName 'plugin.json'), (@{ID=$metadata.ID;Language='python'} | ConvertTo-Json))
        [IO.File]::WriteAllText($customPath, '{"dbFilePath":"AppData/Local/Zed/db/0-preview/db.sqlite"}')
        $originalSettings = (Get-FileHash -LiteralPath $customPath).Hash

        $before = $env:APPDATA
        try {
            $env:APPDATA = $appData
            $params = if ($portable) { @{ UserData = $profile } } else { @{} }
            & (Join-Path $root 'Save-LegacyHistory.ps1') @params | Out-Null
            & (Join-Path $root 'Save-LegacyHistory.ps1') @params | Out-Null
        } finally {
            $env:APPDATA = $before
        }
        if ([IO.File]::ReadAllText($newHistory) -cne $history -or [IO.File]::ReadAllText($oldHistory) -cne $history) {
            throw 'Recent order changed during migration.'
        }
        if ((Get-FileHash -LiteralPath $customPath).Hash -ne $originalSettings) {
            throw 'Existing database setting changed during migration.'
        }
    }
    Write-Output 'Verified history migration for standard and portable Flow profiles.'
} finally {
    $base = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd('\')
    $target = (Resolve-Path -LiteralPath $scratch.FullName).Path
    if ((Split-Path $target) -ne $base -or $scratch.Name -notlike 'zed-upgrade-*') { throw 'Invalid test directory' }
    Remove-Item -LiteralPath $target -Recurse -Force
}
