param([Parameter(Mandatory)][string]$ExportDirectory)
. "$PSScriptRoot/common.ps1"
$folder = (Get-Item -LiteralPath $ExportDirectory -ErrorAction Stop).FullName
$base = [IO.Path]::GetFullPath((Join-Path $script:GhostRoot "artifacts/spike")).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (!$folder.StartsWith($base,[StringComparison]::OrdinalIgnoreCase)) {
    throw "Select an export folder under artifacts/spike."
}
$info = Get-Content -LiteralPath (Join-Path $folder "export-info.json") -Raw | ConvertFrom-Json
if ($info.platform -notin @("windows","android") -or $info.configuration -ne "debug-spike") {
    throw "Invalid spike metadata."
}
$expected = if ($info.platform -eq "windows") { "Ghost.exe" } else { "Ghost.apk" }
$artifact = Join-Path $folder $expected
if (!(Test-Path -LiteralPath $artifact -PathType Leaf) -or (Get-Item -LiteralPath $artifact).Length -eq 0) {
    throw "Expected artifact missing."
}
$releaseDir = Join-Path $script:GhostRoot "artifacts/releases"
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null
$name = "ghost-spike-$($info.platform)-$((Get-Item -LiteralPath $folder).Name).zip"
$archive = Join-Path $releaseDir $name
if (Test-Path -LiteralPath $archive) { throw "Archive already exists; existing package not overwritten." }
Compress-Archive -Path (Join-Path $folder "*") -DestinationPath $archive -ErrorAction Stop
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name" | Set-Content -LiteralPath "$archive.sha256" -Encoding ASCII
Write-Host "Local debug package: $archive"
Write-Host "SHA256: $hash"
Write-Host "No upload or GitHub Release created. Device validation and approval are required first."
