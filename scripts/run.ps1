param([string]$Godot = "", [switch]$Console)
. "$PSScriptRoot/common.ps1"
if ($Console) {
    Build-GhostCore
    Invoke-GhostNative -Program dotnet -Arguments @("run","--project",(Join-Path $script:GhostRoot "prototypes/Ghost.Console"),"--configuration","Release","--no-build")
} else {
    $exe = Resolve-GhostGodot -Godot $Godot
    Build-GhostClient
    Invoke-GhostNative -Program $exe -Arguments @("--headless","--editor","--path",$script:GhostProject,"--import")
    Invoke-GhostNative -Program $exe -Arguments @("--path",$script:GhostProject)
}
