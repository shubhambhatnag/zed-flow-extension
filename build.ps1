$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot/tests/Test-Upgrade.ps1"
    dotnet run --project tests/ParityTests.csproj -c Release
    if ($LASTEXITCODE) { throw "Parity tests failed ($LASTEXITCODE)" }

    $artifacts = New-Item -ItemType Directory -Force -Path artifacts
    $stage = Join-Path $artifacts ([guid]::NewGuid().ToString())
    try {
        dotnet publish ZedWorkspaces.csproj -c Release -o $stage
        if ($LASTEXITCODE) { throw "Publish failed ($LASTEXITCODE)" }
        $metadata = Get-Content -Raw (Join-Path $stage 'plugin.json') | ConvertFrom-Json
        $required = @($metadata.ExecuteFileName, $metadata.IcoPath) + @(
            foreach ($rid in 'win-x64', 'win-x86', 'win-arm64') { "runtimes/$rid/native/e_sqlite3.dll" }
        )
        foreach ($file in $required) {
            if (!(Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) {
                throw "Missing package file: $file"
            }
        }
        $zip = Join-Path $artifacts 'Flow.Launcher.Plugin.ZedWorkspaces.zip'
        Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
        Write-Output $zip
    } finally {
        if (Test-Path -LiteralPath $stage) {
            $target = (Resolve-Path -LiteralPath $stage).Path
            if ((Split-Path $target) -ne $artifacts.FullName) { throw "Invalid staging directory" }
            Remove-Item -LiteralPath $target -Recurse -Force
        }
    }
} finally {
    Pop-Location
}
