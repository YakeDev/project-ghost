# GEX-05 — Genesis continuity (first integration)
2026-12-14

Canon: GEX-05-canon-the-invisible-war.md. No plot resolution or concealed identity is specified here.

Implemented in SIGNAL: the HQ identifies chapter I of The Invisible War and projects five dossiers from actual campaign progression. Locked dossiers hide their titles and hooks; their identifiers remain visible. Opening communications use the same bilingual transmission as the mission briefing. Closing communications become available only when the underlying campaign grants them. The debrief displays the relevant closing message, permits acknowledgement using the existing ReadMessage action and links to the next operation or the existing final follow-up decision. Follow-up choice labels and feedback are localized. This is a presentation layer over the existing campaign, not new scenario logic.

Existing message IDs, action journal, scores, XP, unlocking rules, checkpoint schema and original save files are unchanged. The same message is read in both languages. This layer does not grant extra privileges. No new character or secret is disclosed. Full localization of engine outputs is pending.

Seven new written checks cover locked dossiers, opening and closing message availability, identifier and read-state invariants, journal immutability and checkpoint reconstruction. 240 checks written in total; none rerun here. Native Godot compilation and player testing pending.

Acceptance: fresh campaign shows only the first available dossier and no closing message. Read a communication, change language, verify receipt. Complete a mission, confirm next dossier opens, closing transmission appears and acknowledgement persists after save/load. Repeat from imported Genesis save. Failure must not unlock a new dossier. Verify end-of-chapter follow-up decision only appears when authorized by the existing campaign.

Next: design richer actual mission actions, consequences and meaningful choices under the canon. Do not claim a new playable chapter, expanded terminal or multiple endings yet. No merge, CI or release.
