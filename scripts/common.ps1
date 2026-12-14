Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$script:GhostRoot = Split-Path -Parent $PSScriptRoot
$script:GhostProject = Join-Path $script:GhostRoot "prototypes/Ghost.Desktop"

function Invoke-GhostNative {
    param([Parameter(Mandatory)][string]$Program, [string[]]$Arguments = @())
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed (exit code $LASTEXITCODE)." }
}

function Assert-GhostSdk {
    $null = Get-Command dotnet -ErrorAction Stop
    $sdks = & dotnet --list-sdks
    if ($LASTEXITCODE -ne 0 -or -not ($sdks -match '^10\.0\.')) {
        throw "Install the .NET 10 SDK (not only the runtime), then run setup again."
    }
}

function Resolve-GhostGodot {
    param([string]$Godot = "")
    if ([string]::IsNullOrWhiteSpace($Godot)) { $Godot = $env:GHOST_GODOT }
    if ([string]::IsNullOrWhiteSpace($Godot)) {
        throw "Provide -Godot with the path of the Godot 4.8 .NET console executable, or set GHOST_GODOT for this session."
    }
    $exe = (Get-Item -LiteralPath $Godot -ErrorAction Stop).FullName
    $version = & $exe --version
    if ($LASTEXITCODE -ne 0 -or "$version" -notmatch '^4\.8\.stable\.mono') {
        throw "Expected Godot 4.8 stable .NET; got $version. Check the executable."
    }
    return $exe
}

function Build-GhostCore {
    Assert-GhostSdk
    Push-Location $script:GhostRoot
    try { Invoke-GhostNative -Program dotnet -Arguments @("build","Ghost.slnx","--configuration","Release") }
    finally { Pop-Location }
}

function Test-GhostCore {
    Build-GhostCore
    Push-Location $script:GhostRoot
    try { Invoke-GhostNative -Program dotnet -Arguments @("run","--project","tests/Ghost.Core.Checks","--configuration","Release","--no-build") }
    finally { Pop-Location }
}

function Build-GhostClient {
    Assert-GhostSdk
    Invoke-GhostNative -Program dotnet -Arguments @("build",(Join-Path $script:GhostProject "Ghost.Desktop.csproj"),"--configuration","Debug")
}

function Export-GhostSpike {
    throw "Spike exports are retired on this branch. Use scripts/publish-alpha.ps1 for campaign previews, or the P01 branch for the old spike."
}
