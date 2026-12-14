param([string]$Godot = "")
. "$PSScriptRoot/common.ps1"
Export-GhostSpike -Platform android -Godot $Godot
