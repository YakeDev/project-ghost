# GHOST-P03-T01/T02 — GEN-01 experimental core
2026-12-14 | Source implemented; compilation and execution pending.
Stacked on feat/p01-terminal-spike (f8e0bb2118b08ac933787365f7fd23ad71907079). This is a reversible engine experiment, not authorization to begin production UI or bypass G1. PR #3 remains the independent UX reference.

## Scope
First Contact has a mandate, available/active/completed states, one active attempt, verified document provenance, bounded journal entries, typed report fields, 50/30/20 evaluation and mandatory conditions. First successful attempt awards XP; replay resets attempt resources and preserves historical score/XP. Expert has no hints; Standard/Guided currently share on-demand hints. The terminal and file inspection share the same interpreter. Source IDs originate from successful synthetic document reads only. Refusals do not change mission progress. Snapshots copy collections and provide a read-only projection.
The console adapter is accessible with:
```powershell
dotnet build Ghost.slnx
dotnet run --project tests/Ghost.Core.Checks --no-build
dotnet run --project prototypes/Ghost.Console --no-build -- --genesis
```
Run from the branch feat/p03-genesis-core after cloning. Use only synthetic notes. No real network or host shell. No actual mission save/recovery integration yet, no production graphical integration, no full file tree, no campaign unlock beyond GEN-01. The report evaluates structured choices and source references, not semantic quality of free text. These training fixtures and exact evaluator rules may contain spoilers; do not expose them in player-facing status reports.

## Validation
24 mission checks were added to the inherited 32 core/storage checks (56 total written). Tests include refusal, mandate activation, source provenance, note bounds, duplicate evidence, failed evaluation despite high score, first success, replay, XP idempotence and hint modes. None have been executed in .NET here. SDK and Godot unavailable; no verified binary. No hosted CI requested. Independent runtime isolation and device verification still required.
Next work: scenario data and versioned snapshot/recovery contract, events and UI integration after G1/renderer decision. Mission core may be revised or discarded if prototype validation fails. No merge or release without evidence and applicable approval.
