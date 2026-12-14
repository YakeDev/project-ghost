# GHOST-P03-T07/T08 — Dynamic World v0.2 and GEN-02
2026-12-14 | Experimental source, compilation pending.

## Dynamic world
The built-in versioned scenario catalog supplies a finite logical timeline and scheduled service-state transitions. A fresh instance starts at tick zero. Advance is explicit; pause blocks advancement. Service changes emit stable synthetic event IDs and record previous and current state. Scoped inventory, topology, services, and observations are separate projections. Observations are immutable snapshots with tick and source; duplicate observations at the same tick reuse the ID. No physical network, socket, host process, real clock or background activity is involved.

## Genesis campaign
GEN-02 Network Atlas is accessible from the experimental Genesis console once GEN-01 is completed. The second mandate evaluates structured temporal evidence from the simulated world; no free-text semantic grading. Failed assessments keep the mission active. Replay resets the attempt and preserves XP. Expert has no hint. The console refuses replay of GEN-01 while GEN-02 is active. GEN-01 checkpoints remain compatible; loading one explicitly discards in-memory GEN-02 progress. GEN-02 persistence, common campaign state, dynamic desktop UI and full difficulty differentiation remain to implement. Exact scenario schedules and evaluator tests may contain spoilers.

## Local modes
The --world console exposes the dynamic laboratory with :advance, :events, :pause and :resume. The --genesis console exposes the two-mandate flow. Both remain synthetic and local. The original basic terminal remains available.

## Verification
23 additional C# checks (124 total written) cover logical clock, pause, deterministic transitions, immutable observations, scope, assessment and replay. No C# build or test execution is attested. No hosted CI requested. Console interaction, campaign persistence, performance and graphical/device verification remain pending. G1 is still pending; this work is experimental and must not be merged or released before verification.
