param([string]$Godot = "", [switch]$ExportWindows, [switch]$ExportAndroid)
. "$PSScriptRoot/common.ps1"
$logDir = Join-Path $script:GhostRoot "artifacts/logs"
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$log = Join-Path $logDir ("verify-" + (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + [Guid]::NewGuid().ToString("N").Substring(0,8) + ".txt")
Start-Transcript -Path $log | Out-Null
try {
    Assert-GhostSdk
    Invoke-GhostNative -Program dotnet -Arguments @("--info")
    Test-GhostCore
    if (!$Godot -and !$env:GHOST_GODOT) {
        if ($ExportWindows -or $ExportAndroid) { throw "Specify the Godot .NET console executable." }
        Write-Host "Core checks complete. Godot build/export NOT attempted."
        return
    }
    $exe = Resolve-GhostGodot -Godot $Godot
    Build-GhostClient
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--editor","--path",$script:GhostProject,"--import")
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--path",$script:GhostProject,"--quit-after","30")
    if ($ExportWindows) { Export-GhostSpike -Platform windows -Godot $exe }
    if ($ExportAndroid) { Export-GhostSpike -Platform android -Godot $exe }
    Write-Host "Commands completed. Inspect logs and test manually on the target device."
}
finally {
    Stop-Transcript | Out-Null
    Write-Host "Transcript: $log"
}
