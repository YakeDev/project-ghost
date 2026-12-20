param([string]$Godot = "")
. "$PSScriptRoot/common.ps1"
Assert-GhostSdk
Invoke-GhostNative -Program dotnet -Arguments @("--info")
if ($Godot -or $env:GHOST_GODOT) {
    $exe = Resolve-GhostGodot -Godot $Godot
    Write-Host "Godot .NET version verified: $exe"
} else {
    Write-Host "Godot not checked. Provide -Godot when ready to use the graphical client."
}
Write-Host "SDK preflight complete. No packages, templates or system settings were installed or changed."
