# GHOST-P05-T01/T02 — Genesis Alpha preparation
2026-12-14 | Source candidate only. Gate G1 is not validated.

## Changes
- Default Godot scene now CampaignWorkspace.tscn. The old Main.tscn remains available explicitly through the legacy smoke script.
- Windows Alpha x86_64 and Android Alpha arm64 debug export presets. Android uses a separate package ID dev.yakedev.ghost.alpha and requests no Internet permission in the preset. Inspect the actual manifest before device acceptance. Renaming the Godot application may select a different user data directory; no prior-save migration was implemented.
- Legacy spike export function refuses to run on this branch. Use the old P01 branch for those exports.
- publish-alpha.ps1 requires PowerShell 7, checks SDK and Godot, builds core and executes core checks, builds Godot C#, imports resources and starts the default scene headlessly. Requires GHOST_ALPHA_READY emitted after workspace initialization and rejects recognized engine errors. This is a startup smoke check, not a full UI test. Export only after these steps succeed. Stores logs and a uniquely named debug package with commit/dirty metadata and SHA256 archive digest. No remote upload, release, signing for production, or device acceptance claim.
- Duplicate document reads, same-tick service observations and repeated artifact inspections no longer consume campaign journal capacity. Older valid checkpoints with redundant inspections still restore. Limits of 512 campaign actions and 256 GEN-01 transitions remain; reaching capacity still refuses actions. Full compaction and long-session handling are not implemented.

## Toolchain
Official Godot archive confirms 4.8 stable released 2026-12-10: https://godotengine.org/download/archive/4.8-stable/
Use the .NET editor, matching .NET export templates and .NET 10 SDK; project compilation and template compatibility remain to verify. Android C# export remains experimental per https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_android.html and requires a compatible JDK/Android SDK configuration. Windows first. No runtime executable or compiler found in current container; dot.net DNS resolution failed when checking installation availability.

## Local workflow (new clone; private repository authentication required)
```powershell
git clone --branch feat/p03-genesis-core https://github.com/YakeDev/project-ghost.git
cd project-ghost
pwsh
.\scripts\publish-alpha.ps1 -Godot "C:\path\to\Godot-console.exe" -VerifyOnly
.\scripts\run-campaign.ps1 -Godot "C:\path\to\Godot-console.exe"
.\scripts\publish-alpha.ps1 -Godot "C:\path\to\Godot-console.exe" -Platform windows
```
Replace the example path. Initial SDK/package/template downloads need Internet. If Windows validation succeeds, optionally run the same publish command with -Platform android after configuring Android tooling. Output is a local debug preview, not a signed public release.

## Acceptance checklist (all pending)
| ID | Check | Evidence |
|---|---|---|
| A01 | Core build and all 215 written checks | Complete output and exit code |
| A02 | Native client compilation and headless readiness | Build/import/startup logs |
| A03 | Windows exported debug executable starts into campaign | Actual device launch |
| A04 | Complete GEN-01 through GEN-05 without developer assistance | Spoiler-free result log |
| A05 | Failed assessment, replay, Atlas restart, XP and mentor rules | Manual playtest |
| A06 | Save, close, restore, backup fallback, drafts and journal bounds | Recovery evidence |
| A07 | Desktop resize, focus, keyboard, text scale and tablet/mobile layouts | Screenshots and notes |
| A08 | No unintended host file/process or network operations | Isolation review and runtime observation |
| A09 | Startup <=5 s and action p95 <=100 ms on defined hardware | Measurement log (provisional target) |
| A10 | Android export/install/start and offline permission review | APK and target device test, may be deferred separately |

Five additional written regression checks, 215 total (22 terminal checks, 181 literal StorageCheck calls and four checks repeated for three fixtures). No executed C# tests, no binary created and no CI triggered. No measured fidelity. Freeze feature expansion until A01–A03 are actually exercised. G1 and subsequent gates are open. No merge/release.
