param([switch]$CoreOnly)
. "$PSScriptRoot/common.ps1"
Build-GhostCore
if (!$CoreOnly) { Build-GhostClient }
