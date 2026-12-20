# Windows launcher preferences live outside the repository. Publishing stays non-interactive.
function Select-GhostEditorFile {
    Add-Type -AssemblyName System.Windows.Forms
    $picker = New-Object System.Windows.Forms.OpenFileDialog
    try {
        $picker.Title = "GHOST - Choisis Godot 4.8 .NET (mono), version console"
        $picker.Filter = "Godot 4.8 .NET console|Godot_v4.8-stable_mono_win*_console.exe|Godot 4.8 .NET|Godot_v4.8-stable_mono_win*.exe"
        $picker.CheckFileExists = $true
        $picker.RestoreDirectory = $true
        if ($picker.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) {
            throw "Selection annulee. Relance .\scripts\run.ps1 pour choisir Godot."
        }
        return $picker.FileName
    }
    finally { $picker.Dispose() }
}

function Resolve-GhostRunEditor {
    param([string]$Godot = "", [switch]$SelectGodot)
    if (-not [string]::IsNullOrWhiteSpace($Godot)) {
        return (Resolve-GhostGodot -Godot $Godot)
    }
    if (-not $SelectGodot -and -not [string]::IsNullOrWhiteSpace($env:GHOST_GODOT)) {
        return (Resolve-GhostGodot -Godot $env:GHOST_GODOT)
    }
    if ($env:OS -ne 'Windows_NT' -or $env:CI -or -not [Environment]::UserInteractive) {
        return (Resolve-GhostGodot)
    }

    $folder = Join-Path $env:LOCALAPPDATA "GHOST"
    $cache = Join-Path $folder "godot-4.8.txt"
    if (-not $SelectGodot -and (Test-Path -LiteralPath $cache -PathType Leaf)) {
        try {
            $saved = [IO.File]::ReadAllText($cache).Trim()
            if ($saved -and (Test-Path -LiteralPath $saved -PathType Leaf) -and
                [IO.Path]::GetFileName($saved) -match '^Godot_v4\.8-stable_mono_win(32|64|arm64)_console\.exe$') {
                return (Resolve-GhostGodot -Godot $saved)
            }
        }
        catch { Write-Warning "Godot enregistre indisponible. Choisis de nouveau le moteur." }
    }

    $chosen = Select-GhostEditorFile
    if ($chosen -match '_mono_win(32|64|arm64)\.exe$') {
        $chosen = $chosen -replace '\.exe$', '_console.exe'
    }
    if ([IO.Path]::GetFileName($chosen) -notmatch '^Godot_v4\.8-stable_mono_win(32|64|arm64)_console\.exe$' -or
        -not (Test-Path -LiteralPath $chosen -PathType Leaf)) {
        throw "Choisis Godot_v4.8-stable_mono_win64_console.exe dans le dossier extrait de Godot 4.8 .NET."
    }

    # Only remember a path after the existing --version check succeeds.
    $exe = Resolve-GhostGodot -Godot $chosen
    try {
        [void][IO.Directory]::CreateDirectory($folder)
        [IO.File]::WriteAllText($cache, $exe)
    }
    catch { Write-Warning "Impossible de memoriser le chemin de Godot. Le jeu va quand meme demarrer." }
    return $exe
}
