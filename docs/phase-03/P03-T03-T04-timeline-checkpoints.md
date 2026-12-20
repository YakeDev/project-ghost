# GHOST-P03-T03/T04 — Timeline and checkpoint experiment
2026-12-14 | Source implemented, execution pending.

## Timeline
One logical tick per committed mission transition; repeated reads and rejected actions do not advance the clock. Events expose tick, attempt, kind and neutral summary. No physical clock, background scheduler or external event sources. The append-only journal is bounded to 256 state-changing actions, including replay attempts; at capacity, mutations are refused and the checkpoint can still be saved. This provisional limit needs refinement before release. This is not yet a general event simulation engine.

## Persistence
Version 1 checkpoint identifies GEN-01 and scenario version 1, plus typed action journal. Recovery constructs a fresh session and replays the same domain rules; malformed, unsupported, impossible or non-state-changing journal entries are refused. XP, assessments and evidence are recomputed, not trusted from arbitrary persisted score fields. This is validation, not cryptographic integrity or anti-tamper protection: a deliberately rewritten but valid sequence can still be accepted. JSON codec is bounded to 2 MiB, depth 16, disallows unmapped members. No host path in core.
Console adapter uses a fixed file under Windows LocalApplicationData/GHOST/GenesisConsole. Explicit Save/Load confirmation; temporary file, previous valid backup, bounded read and replay validation. A failed load preserves in-memory state. Single-instance assumption; crash recovery/atomicity not verified on target filesystem. No autosave or desktop UI integration yet. Notes are local plaintext; use synthetic data only.

## Tests
16 timeline/codec checks and four local storage checks added to the 56 previous checks (76 written total). None executed in .NET. Tests are available through the existing local scripts on this branch; no hosted workflow requested. Real build, Windows/Android runtime tests, security isolation and performance validation remain pending.
Next: scenario catalog, extensible virtual file system, logical network/service representations, desktop mission integration and acceptance. G1 remains pending. No merge or release.
