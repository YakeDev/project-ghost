# GHOST-P04-T01/T02 — Genesis campaign experiment
2026-12-14 | Code implemented; compilation and playtest pending.

## Campaign
GEN-01 First Contact and GEN-02 Network Atlas retain their existing engines. GEN-03 Echoes in the Logs, GEN-04 The Missing Permission and GEN-05 Silent Signal use a shared structured investigation engine with synthetic artifacts, reference verification and evidence-based choices. These three cases are initial finite evidence exercises, not yet fully dynamic machines or complex multi-stage investigations. No real target, shell or network. Do not disclose solution fixtures or test inputs in player-facing communications.

GenesisCampaign exposes read-only projections, sequential unlocks from historical successful completion, at most one active mandate, typed actions, and cumulative XP capped at 500 for the five current cases. Replay preserves earned XP. A failed assessment does not unlock the next mission. The common controller provides a distinct experimental --campaign console adapter; the old --genesis and --world modes are unchanged. The campaign console uses document inspection for GEN-01, not the full terminal UI.

## Save
Version 1 campaign checkpoint is an action journal of at most 512 accepted actions. Replays the same rules in a fresh campaign, including the existing GEN-01 sub-journal limit of 256 transitions. Score and evidence are recomputed. A valid but deliberately altered sequence can still be accepted; this is not cryptographic integrity. Codec bounds JSON to 4 MiB and 16 levels. Fixed local directory GHOST/GenesisCampaign under LocalApplicationData; explicit save/load, staged writes, previous valid backup. No migration from prior GEN-01-only checkpoint; separate file. Notes are plaintext synthetic data; single instance assumed. Recovery on real device not verified.
Known limitation: GEN-02 can reach the end of its clock without obtaining sufficient chronological evidence. Active-attempt restart/recovery and journal compaction need to be designed before final acceptance. Difficulty-specific guidance is still partial. No real-time events or background activity.

## Local use
Clone the private repository, use feat/p03-genesis-core:
```powershell
dotnet build Ghost.slnx
dotnet run --project tests/Ghost.Core.Checks --no-build
dotnet run --project prototypes/Ghost.Console --no-build -- --campaign
```
No hosted CI required. Use :save / :load at campaign menu; no autosave yet.

## Checks and gate
32 new cases (28 campaign/rules/codec and four disk checks), 156 written total (22 terminal checks, 122 literal StorageCheck calls, and four loop checks repeated across three fixtures). No .NET execution evidence. The five mandates' source code is present; full campaign completion is not a verified gameplay result. G1 remains pending. Graphical integration, scenario depth, recovery, difficulty, performance, accessibility and isolation/device tests remain open. This experimental P04 work does not imply P03 or G1 acceptance. No merge or release.
