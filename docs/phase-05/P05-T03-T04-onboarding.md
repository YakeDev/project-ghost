# GHOST-P05-T03/T04 — Mission onboarding and terminal usability
2026-12-14

## Baseline evidence
Player screenshots from Windows showed .NET SDK 10.0.402, successful Debug solution and native client builds, 215/215 checks passed, Godot 4.8.stable.mono, GHOST_ALPHA_READY, visible campaign and terminal command response. Player also observed a successful local save message. This does not verify backup restore, full gameplay, release packaging, Android, runtime isolation or performance. The player's initial experience revealed unclear objectives and a command field below the terminal scroll area.

## Changes
- Bilingual French/English scenario introductions and goals for all five missions. French default for guidance; language selectable in Settings. Navigation and key GEN-01 report/evidence actions localized. Remaining narrative, document content, other report fields, statuses and engine feedback are still English. Not complete localization. Language preference is in memory only.
- Guided workflow milestones projected from actual campaign state. Persistent next-objective bar links to the active mandate. Mandate view displays the next action and opens its tool. Standard and Expert do not expose detailed active workflow steps. The checklist is a workflow aid, not a grading or answer-key display. Completed mandates mark the workflow complete, even if optional steps were skipped.
- First report selects recorded evidence by ID rather than requiring transcription. No rubric change.
- Terminal uses a separate non-scrolling outer container, expandable log with its own scroll, fixed input row and Run button, prompt on recorded commands, focus and history retained. Desktop dock buttons reduced in height; no icon redesign yet. Validate 916x600 and smaller sizes, especially mobile keyboard and narrow widths.
- No change to checkpoint schema, app name, storage path, mission rules or scenario data. Existing campaign saves should remain readable. Unsubmitted drafts and language preference are not persisted; changing language can change draft field keys. Save committed progress first.
- Ten additional written checks (225 total); new code not compiled or executed in this environment. The preceding build's 215 passes are evidence for the preceding revision only.

## Player retest
Save, stop Godot (F8), close editor if needed, git status --short; if clean, git pull --ff-only on feat/p03-genesis-core, dotnet build Ghost.slnx, dotnet run --project tests/Ghost.Core.Checks --no-build, dotnet build prototypes/Ghost.Desktop/Ghost.Desktop.csproj. Reopen project in Mono editor, F5, Load existing checkpoint and confirm. Verify the next objective reflects current progress, terminal input remains accessible, recorded evidence can be selected in Report, and the player can complete GEN-01 without external instructions. Check language toggle, save/load and Expert suppression. Do not discard local changes or replace existing save without confirmation.

Remaining: guided tutorial depth, complete localization, visual dock redesign, deeper narrative, device acceptance and gates. No hosted CI, merge or release.
