param([string]$Godot = "", [switch]$Headless)
. "$PSScriptRoot/common.ps1"
$exe = Resolve-GhostGodot -Godot $Godot
Test-GhostCore
Build-GhostClient
Invoke-GhostNative -Program $exe -Arguments @("--headless","--editor","--path",$script:GhostProject,"--import")
if ($Headless) {
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--path",$script:GhostProject,"--quit-after","30","res://CampaignWorkspace.tscn")
} else {
    Invoke-GhostNative -Program $exe -Arguments @("--path",$script:GhostProject,"res://CampaignWorkspace.tscn")
}
