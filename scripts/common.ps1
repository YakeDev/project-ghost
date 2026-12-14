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
    param([ValidateSet("windows","android")][string]$Platform, [string]$Godot = "")
    $exe = Resolve-GhostGodot -Godot $Godot
    Test-GhostCore
    Build-GhostClient
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--editor","--path",$script:GhostProject,"--import")
    $stamp = (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + ([Guid]::NewGuid().ToString("N").Substring(0,8))
    $folder = Join-Path $script:GhostRoot "artifacts/spike/$Platform/$stamp"
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    if ($Platform -eq "windows") { $preset = "Windows Spike"; $name = "Ghost.exe" }
    else { $preset = "Android Spike"; $name = "Ghost.apk" }
    $target = Join-Path $folder $name
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--path",$script:GhostProject,"--export-debug",$preset,$target)
    if (!(Test-Path -LiteralPath $target -PathType Leaf) -or (Get-Item -LiteralPath $target).Length -eq 0) {
        throw "Expected export missing or empty: $target"
    }
    # This marker records the command result only, not device acceptance.
    $commit = "unknown"
    $dirty = $true
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $revision = & git -C $script:GhostRoot rev-parse HEAD
        if ($LASTEXITCODE -eq 0) { $commit = "$revision" }
        $changes = & git -C $script:GhostRoot status --porcelain
        if ($LASTEXITCODE -eq 0) { $dirty = [bool]$changes }
    }
    @{
        platform = $Platform
        artifact = $name
        commit = $commit
        workingTreeDirty = $dirty
        createdUtc = [DateTime]::UtcNow.ToString("o")
        configuration = "debug-spike"
        deviceValidated = $false
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $folder "export-info.json") -Encoding UTF8
    Write-Host "Export exists: $target"
    Write-Host "Install and test on the target device before validation."
}
