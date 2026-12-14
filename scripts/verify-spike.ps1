param([string]$Godot = "", [switch]$ExportWindows, [switch]$ExportAndroid)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    function Invoke-Checked([string]$Program, [string[]]$Arguments) {
        & $Program @Arguments
        if ($LASTEXITCODE -ne 0) { throw "$Program failed with exit code $LASTEXITCODE" }
    }
    Invoke-Checked -Program "dotnet" -Arguments @("--info")
    Invoke-Checked -Program "dotnet" -Arguments @("build", "Ghost.slnx")
    Invoke-Checked -Program "dotnet" -Arguments @("run", "--project", "tests/Ghost.Core.Checks", "--no-build")
    if (!$Godot) {
        if ($ExportWindows -or $ExportAndroid) { throw "Specify the Godot .NET console executable with -Godot." }
        Write-Host "Core checks complete. Godot build/export NOT attempted."
        return
    }
    $exe = (Get-Item -LiteralPath $Godot).FullName
    $project = Join-Path $root "prototypes/Ghost.Desktop"
    $version = & $exe --version
    if ($LASTEXITCODE -ne 0 -or "$version" -notmatch '^4\.8\.stable\.mono') {
        throw "Expected Godot 4.8 stable .NET; found $version. Use the console executable."
    }
    Invoke-Checked -Program "dotnet" -Arguments @("build", "prototypes/Ghost.Desktop/Ghost.Desktop.csproj")
    Invoke-Checked -Program $exe -Arguments @("--headless", "--editor", "--path", $project, "--import")
    Invoke-Checked -Program $exe -Arguments @("--headless", "--path", $project, "--quit-after", "30")
    $out = Join-Path $root "artifacts/spike"
    if ($ExportWindows) {
        New-Item -ItemType Directory -Force (Join-Path $out "windows") | Out-Null
        Invoke-Checked -Program $exe -Arguments @("--headless", "--path", $project, "--export-debug", "Windows Spike", (Join-Path $out "windows/Ghost.exe"))
    }
    if ($ExportAndroid) {
        New-Item -ItemType Directory -Force (Join-Path $out "android") | Out-Null
        Invoke-Checked -Program $exe -Arguments @("--headless", "--path", $project, "--export-debug", "Android Spike", (Join-Path $out "android/Ghost.apk"))
    }
    Write-Host "Requested commands completed. Inspect logs, install artifacts and perform manual acceptance; no device validation is implied."
}
finally { Pop-Location }
