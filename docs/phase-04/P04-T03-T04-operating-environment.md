# GHOST-P04-T03/T04 — Operating Environment v0.1
2026-12-14 | Native graphical prototype source implemented; compilation and device validation pending.

## Integration
CampaignWorkspace.tscn is an independent Godot scene with twelve navigable tool surfaces: mission board, workspace, inbox, terminal, files, network atlas, event viewer, evidence journal, report desk, debrief, settings and recovery. The existing Main.tscn terminal spike remains the default startup and existing export scripts still target it. No production release or switch of the default scene.
All campaign mutations use GenesisCampaign; GEN-01 document reads from the terminal are committed through the same typed action as file inspection. Pure command preview handles read-only commands, rejected input is not echoed, and only successful commands enter bounded in-memory history. The terminal is available in GEN-01 only and keeps the initial command subset. GEN-02 uses live simulated service projections and explicit logical time; GEN-03–05 use structured artifacts and reports. Network visualization is a list, not a graphical topology; inbox is a static briefing. No real network, shell, host path input or untrusted rich text.
Style follows Quiet Intelligence with dark surfaces, three terminal palettes and candidate monospace system fonts. Single-column scroll layout and compact navigation are provisional; the high-fidelity multi-panel desktop and mobile-specific navigation remain to implement. No bundled fonts. Text size preferences, unsubmitted notes/report fields and history are in memory only. Report fields/choices survive page navigation, clear on successful mission completion or replay, and are discarded on explicit checkpoint load. The saved checkpoint contains committed campaign actions only, not drafts, preferences or terminal scrollback. Save/load use the existing validated campaign storage adapter in a separate Godot user://genesis-campaign directory with explicit confirmation and backup recovery.

## Local verification
Clone the private repository, check out feat/p03-genesis-core, prepare the inherited .NET/Godot toolchain (version assumptions unchanged and unverified).
```powershell
.\scripts\setup.ps1
.\scripts\test.ps1
.\scripts\run-campaign.ps1 -Godot "C:\path\to\Godot-console.exe" -Headless
.\scripts\run-campaign.ps1 -Godot "C:\path\to\Godot-console.exe"
```
The path is an example; use the actual executable. Headless command checks launch only, not visual correctness. Test all five mandates, save/load/backup, report drafts across navigation, history, theme and text scale, keyboard, mobile virtual keyboard and layout. Inspect logs even if exit code is zero. Keep scenario solutions out of player-facing reports.
Five new written core checks for campaign terminal provenance bring the total to 161. No .NET, Godot or PowerShell executable was found in the current container; no compilation, test execution or hosted CI requested. G1 remains pending. Existing unresolved active-attempt restart, journal limits, deeper scenarios and export integration must be addressed. No merge/release.
