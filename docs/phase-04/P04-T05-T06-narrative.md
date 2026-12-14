# P04-T05/T06 — Narrative and operator progression

## Implemented source
- Deterministic fictional correspondence from Echo, Mira and Sam. Briefings follow campaign unlocks; acknowledgements follow first completion.
- Persistent read receipts through typed campaign actions; at most 12 messages in Genesis.
- Operator profile derived from completed mandates and XP. Rank and training tier are fictional game labels, not professional credentials.
- Two mutually exclusive post-campaign follow-up priorities. Selection changes the follow-up correspondence and recorded profile, not XP or current mission mechanics. No subsequent campaign branch is implemented yet.
- Confirmed restart of an active GEN-02 Atlas attempt: reset logical clock, observations and assessment; preserve historical XP and difficulty.
- Integration in CampaignWorkspace and --campaign console. Older console mode remains unchanged.

## Persistence
New action kinds are appended to the campaign enum. The checkpoint schema remains v1; existing action histories can be replayed by the new implementation. Older builds cannot necessarily replay histories containing the added kinds. Journal capacity remains 512 campaign actions.

## Verification
16 new C# checks cover narrative unlocks, scope, read receipts, profile, decision guards, persistence and Atlas restart. Total written checks: 177. Execution and graphical validation are pending: no .NET SDK or Godot runtime available in the current development environment.

No external messaging, network access, generated executable content, AI dialogue or real organization is used. Further scenario depth, accessible responsive UI, compilation and device validation remain pending. Do not merge or release until the local verification gates pass.
