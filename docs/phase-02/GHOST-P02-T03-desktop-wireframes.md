# GHOST-P02-T03 — Parcours et wireframes desktop
2026-12-14 | v0.1 | Conception basse fidélité, non implémentée
## Parcours
F01 onboarding : UX-01 -> UX-03 -> UX-02 -> UX-04 -> UX-05 ou UX-06 -> UX-09 -> UX-10 -> UX-11 -> UX-03. Les étapes d'investigation ne forcent pas une séquence unique : les preuves valides peuvent être obtenues via les ressources autorisées. La soumission insuffisante retourne vers UX-09/10 sans XP ni révélation des réponses obligatoires manquantes.
F02 reprise : UX-01 -> UX-02 si sauvegarde valide, sinon UX-13 -> copie précédente ou nouvelle session après confirmation.
F03 exploration : UX-02 -> UX-07/08/06 -> UX-09, puis retour au contexte précédent. F04 personnalisation : UX-02 -> UX-12 -> retour sans perdre l'état de mission. F05 replay : UX-11 -> UX-03 -> session distincte, meilleur score conservé et XP non cumulable. Un seul mandat actif; replay est une capacité dérivée de Completed.
## Shell desktop
Référence 1440x900, contrôle 1280x720. Barre de contexte 56 unités, dock vertical 64, zone de travail flexible, panneau mission 280 repliable; marges 16, séparation 12. Le panneau secondaire se replie avant de réduire la zone principale sous 640 unités. Les valeurs sont des cibles de conception, pas des contraintes physiques. Aucun défilement global du bureau; scroll local. Focus visible, ordre dock -> titre -> contenu -> actions, Ctrl+K recherche d'interface, Ctrl+L focus terminal, Esc retour non destructif; vérifier les collisions.
## Inventaire de 13 surfaces
| ID | Surface | Structure | Contenu et action | États et récupération spécifiques |
|---|---|---|---|---|
| UX-01 | Boot / Menu | Title, era, local profile | Continue; New operation; Archive; Settings; Quit (desktop only) | Resume validity; confirm reset; no save -> New operation |
| UX-02 | Workspace | Context / dock / mission panel | Active app; secondary panel; mission summary; save state | No active mission -> Mission Board; restore panel focus |
| UX-03 | Mission Board | Available mandates / selected brief | Scope; objectives; difficulty; Accept or Resume; Replay after completion | Locked reason; confirmation; one active operation |
| UX-04 | Inbox | Message list / reader | Sender; virtual timestamp; subject; body; linked authorized document | Empty inbox; unread marker + text; denied reference |
| UX-05 | Terminal | Session header / output / prompt | Virtual host and scope; history; input; Run; help; copy selection | Empty input; unsupported command; permission denied; visible prompt |
| UX-06 | File Explorer | Tree / file list / preview | Breadcrumb; file metadata; text preview; reference to journal | Empty folder; denied file; missing resource |
| UX-07 | Network Atlas | Topology / legend / inspector | Synthetic graph; list alternative; selected host and service state | No inventory; unavailable node; no real connection |
| UX-08 | Event Viewer | Filter / event list / detail | Logical timestamp; source; event category; evidence reference | No matches; invalid filter; unavailable source |
| UX-09 | Evidence Journal | Evidence list / note editor | Source ID; observation; hypothesis; note; save | No evidence; missing reference; dirty note; save failure |
| UX-10 | Report Desk | Sections / validation summary | Finding; evidence; hypothesis; confidence; recommendation; submit | Missing fields; insufficient result; preserve draft |
| UX-11 | Debrief / Progression | Score / objective list / progression | 50/30/20 breakdown; mandatory objectives; first-success XP; replay | Insufficient -> active; no XP or unlock; no premature answers |
| UX-12 | Settings / Help | Categories / settings panel | Language; terminal theme; font scale; reduced motion; audio; shortcuts | Unsupported option; restore defaults with confirmation |
| UX-13 | Recovery | Recovery status / safe actions | Previous valid save; return; new session; explicit reset confirmation | No valid save; preserve corrupt data until confirmed; no fake success |
## États transversaux
Initial: titre et orientation; vide: raison + prochaine action; actif: contenu réel du scénario; indisponible: raison et retour; erreur: message explicite + récupération; chargement uniquement si opération effective; succès uniquement confirmé par le moteur. Ne jamais afficher un résultat fictif comme succès réel. Les contrôles de scope et permissions restent côté moteur; le design ne les remplace pas. Données synthétiques uniquement.
## Livrable visuel
design/wireframes/index.html : galerie autonome de 13 surfaces avec sélecteur desktop/tablette/téléphone et variantes de contexte. Les boutons de navigation changent la planche, pas l'état de jeu. Il s'agit d'une galerie basse fidélité, pas d'un prototype de parcours GEN-01 validé. Les dimensions et l'accessibilité devront être contrôlées dans le moteur retenu.
