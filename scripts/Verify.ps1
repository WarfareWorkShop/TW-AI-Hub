param(
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $lockFile = Join-Path $root "tests\TWAIHub.Tests\packages.lock.json"
    $restoreArgs = @("restore", "TWAIHub.slnx", "-m:1", "--disable-build-servers", "-p:UseSharedCompilation=false")
    if (Test-Path -LiteralPath $lockFile) {
        $restoreArgs += "--locked-mode"
    }
    if (-not [string]::IsNullOrWhiteSpace($env:NUGET_PACKAGES)) {
        $restoreArgs += @("--source", $env:NUGET_PACKAGES)
    }

    & $Dotnet @restoreArgs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $Dotnet build TWAIHub.slnx -c Release --no-restore -m:1 --disable-build-servers -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $Dotnet test TWAIHub.slnx -c Release --no-build -m:1 --verbosity normal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $Dotnet src/TWAIHub.Companion/bin/Release/net10.0/TWAIHub.Companion.dll --lang es --self-test
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $Dotnet src/TWAIHub.Companion/bin/Release/net10.0/TWAIHub.Companion.dll --lang en --self-test
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $Dotnet src/TWAIHub.Companion/bin/Release/net10.0/TWAIHub.Companion.dll --lang en --list-personas
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not (Test-Path -LiteralPath "src/TWAIHub.Studio/bin/Release/net10.0-windows/TWAIHub.Studio.dll")) {
        throw "TWAIHub.Studio.dll not found after Release build."
    }
    Write-Host "TWAIHub.Studio Release artifact verified."
}
finally {
    Pop-Location
}
