#requires -Version 7.0
param([string]$Godot = "",
    [ValidateSet("windows","android")][string]$Platform = "windows",
    [switch]$VerifyOnly)
. "$PSScriptRoot/common.ps1"
$exe = Resolve-GhostGodot -Godot $Godot
$stamp = (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + ([Guid]::NewGuid().ToString("N").Substring(0,8))
$logDir = Join-Path $script:GhostRoot "artifacts/logs/alpha-$stamp"
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$projectConfig = Get-Content -LiteralPath (Join-Path $script:GhostProject "project.godot") -Raw
if ($projectConfig -notmatch '(?m)^run/main_scene="res://CampaignWorkspace.tscn"\s*$') {
    throw "Genesis campaign must be the main scene before exporting."
}
function Invoke-AlphaGodot {
    param([string]$Name, [string[]]$Arguments, [switch]$RequireReady)
    $log = Join-Path $logDir "$Name.txt"
    & $exe @Arguments 2>&1 | Tee-Object -FilePath $log | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Godot $Name failed. See $log" }
    $output = Get-Content -LiteralPath $log -Raw
    if ($output -match '(?im)^\s*(SCRIPT ERROR:|ERROR:|Unhandled exception)') {
        throw "Godot reported an error during $Name. See $log"
    }
    if ($RequireReady -and $output -notmatch '(?m)^GHOST_ALPHA_READY\s*$') {
        throw "Campaign did not emit its ready marker. See $log"
    }
}
Start-Transcript -Path (Join-Path $logDir "session.txt") | Out-Null
try {
    Assert-GhostSdk
    Invoke-GhostNative -Program dotnet -Arguments @("--info")
    Test-GhostCore
    Build-GhostClient
    Invoke-AlphaGodot -Name "import" -Arguments @("--headless","--editor","--path",$script:GhostProject,"--import")
    Invoke-AlphaGodot -Name "startup" -Arguments @("--headless","--path",$script:GhostProject,"--quit-after","60") -RequireReady
    if ($VerifyOnly) {
        Write-Host "Core and headless startup commands completed. Manual device acceptance remains pending."
        return
    }
    $folder = Join-Path $script:GhostRoot "artifacts/alpha/$Platform/$stamp"
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    if ($Platform -eq "windows") { $preset = "Windows Alpha"; $name = "Ghost.exe" }
    else { $preset = "Android Alpha"; $name = "Ghost.apk" }
    $target = Join-Path $folder $name
    Invoke-AlphaGodot -Name "export" -Arguments @("--headless","--path",$script:GhostProject,"--export-debug",$preset,$target)
    if (!(Test-Path -LiteralPath $target -PathType Leaf) -or (Get-Item -LiteralPath $target).Length -eq 0) {
        throw "Expected export missing or empty: $target"
    }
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
        configuration = "debug-alpha-preview"
        scene = "CampaignWorkspace.tscn"
        coreChecksCompleted = $true
        headlessReadyMarker = $true
        deviceValidated = $false
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $folder "export-info.json") -Encoding UTF8
    $packageDir = Join-Path $script:GhostRoot "artifacts/releases"
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    $archiveName = "ghost-alpha-preview-$Platform-$stamp.zip"
    $archive = Join-Path $packageDir $archiveName
    Compress-Archive -Path (Join-Path $folder "*") -DestinationPath $archive -ErrorAction Stop
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $archiveName" | Set-Content -LiteralPath "$archive.sha256" -Encoding ASCII
    Write-Host "Local preview package: $archive"
    Write-Host "Device validation is pending. No upload or release was created."
}
finally {
    Stop-Transcript | Out-Null
    Write-Host "Logs: $logDir"
}
