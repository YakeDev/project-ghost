# GHOST — Local-first build
2026-12-14 | Owner decision: local compilation on Windows because hosted GitHub Actions monthly quota is exhausted. This is a workflow change, not proof of the cause of run #1's failure (logs unavailable).
Status: scripts written, not executed in the current environment.

## Prerequisites
Git, .NET 10 SDK, PowerShell on Windows. For graphical work: Godot 4.8 stable .NET console executable and matching export templates; Android SDK/JDK and a local debug keystore configured in Godot for Android. Follow the official installation guides and verify versions; setup.ps1 only checks, never installs or changes system settings. NuGet restore and tool downloads may need internet; local build means no hosted Actions minutes, not necessarily offline setup. Runtime target remains offline.
Use the branch feat/p01-terminal-spike, not main before PR #2 is approved and merged. If already cloned and no local changes, from the repository:
```powershell
git fetch origin
git switch feat/p01-terminal-spike
git pull --ff-only
.\scripts\setup.ps1
.\scripts\verify-spike.ps1
```
If the local branch does not exist, use git switch --track origin/feat/p01-terminal-spike instead of git switch. If uncommitted changes or divergence exist, stop and inspect; do not reset. If no clone, git clone --branch feat/p01-terminal-spike https://github.com/YakeDev/project-ghost.git (private repo: authenticate as needed), then cd project-ghost.

## Graphical client and exports
When Godot is installed, provide its actual console executable path:
```powershell
$env:GHOST_GODOT = "C:\Tools\Godot\Godot_v4.8-stable_mono_win64_console.exe"
.\scripts\setup.ps1
.\scripts\verify-spike.ps1
.\scripts\run.ps1
# after confirming export templates and platform settings in Godot:
.\scripts\publish-windows.ps1
.\scripts\publish-android.ps1
```
The path above is an example. No persistent environment variable is required. Build flags: build.ps1 -CoreOnly for .NET only; run.ps1 -Console for the console prototype. test.ps1 builds then executes the 32 checks. verify-spike.ps1 logs to artifacts/logs and can also take -Godot, -ExportWindows and -ExportAndroid. Its headless launch is not a visual test. Inspect logs, including Godot warnings/errors even if exit code is zero.

Exports are debug spikes, saved in unique directories under artifacts/spike/windows or artifacts/spike/android, with export-info.json reporting source revision, dirty-tree flag and deviceValidated=false. Keep all Windows export companion files. To package one result, run release.ps1 -ExportDirectory "<the actual unique export folder>". This produces a ZIP and SHA256 sidecar under artifacts/releases; no upload, GitHub release, production signing or tag is performed. The metadata is diagnostic, not a cryptographic proof of successful validation.

## Governance
spike-checks.yml is manual (workflow_dispatch) only in the proposed PR; do not launch hosted CI while quota is unavailable. GitHub normally requires workflow_dispatch definition on the default branch before manual triggering; it is not yet merged. No automatic hosted build is needed.
Artifacts, logs and credentials are ignored by Git. Check local logs for secrets/private paths before sharing; never send signing keys or credentials. Review scripts before execution; do not bypass organizational execution policies.
Gate G1 stays blocked until build, 32 checks, Windows graphical execution, applicable ISO checks and performance/recovery evidence exist. Android can be deferred explicitly, not marked validated. Test logs and actual device observations must be supplied by the owner. Scripts and debug exports are not equivalent to a release. PR #2 remains open.
