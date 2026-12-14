# GHOST-P02-T02 — Design System v0.1
2026-12-14 | Statut : spécification et tokens proposés
## Source of truth
design/tokens/ghost.tokens.json contient les couleurs, typographies, espacements, rayons, tailles de cible, motion, thèmes terminal et paires de contraste. Les valeurs sont logiques; le rendu final adaptera DPI, zoom, police et plateforme. Aucun framework UI de production imposé avant G1.
Le nouveau token controlBorder sert aux contours essentiels de champs/boutons; border est un séparateur non essentiel. onAccent s'utilise sur fond accent; ne pas employer texte clair sur accent cyan. Les paires texte/surfaces visées ont un seuil de 4,5:1, contours essentiels 3:1. Calcul numérique WCAG sRGB sur couleurs pleines; ne prouve pas conformité UI.
## Composition
Atomes : texte, icône, séparateur, focus, couleur, badge de statut, bouton, champ. Molécules : prompt, ligne d'événement, onglet, ligne fichier, item inbox, preuve. Organismes : dock, shell terminal, panneau de mission, journal, rapport, graphe/inspecteur, boîte de dialogue. Templates : bureau desktop à panneaux, shell mobile à une surface active, accueil et reprise. Pages : UX-01 à UX-13 de T07.
## Contrats de composants
| ID | Composant | Variantes et états | Comportement |
|---|---|---|---|
| DS-01 | Button | primary/secondary/quiet/danger; default/hover/focus/pressed/disabled/busy | Libellé ou nom accessible; confirmation pour reset |
| DS-02 | Input | text/search/terminal; empty/focus/invalid/disabled | Label, erreur, limite explicite; ne pas masquer la saisie au clavier |
| DS-03 | Status | info/success/warning/error | Texte + icône; ne pas coder uniquement par couleur |
| DS-04 | Dock/tab | active/inactive/focus/disabled | Focus stable, sélection visible, labels; tactile |
| DS-05 | Panel/window | normal/active/collapsed/empty/error | Titre, action de retour, scroll local et zone de contenu |
| DS-06 | Terminal line | prompt/input/output/error/system | Monospace, texte brut, sélection et historique; aucun markup non fiable |
| DS-07 | File/tree | file/folder/denied/selected | Chemin logique, actions autorisées uniquement |
| DS-08 | Message | unread/read/selected/empty | Provenance, date fictive, détail et retour |
| DS-09 | Evidence | observation/hypothesis/reference/missing | Source stable, édition de note, pas de preuve fictive inventée |
| DS-10 | Event row | normal/anomaly/selected | Tick logique, origine, détail; filtre local |
| DS-11 | Network node | host/service/unavailable/selected | Graphe + alternative liste accessible |
| DS-12 | Dialog | confirm/recover/error | Action sûre, focus initial/restauration, retour visible |
| DS-13 | Report field | required/optional/valid/invalid | Erreur près du champ, preuves référencées, soumission explicite |
| DS-14 | Progress/debrief | locked/available/active/completed/replayable | Replayable capacité dérivée; score motivé, aucune réponse prématurée |
| DS-15 | Empty/recovery | empty/unavailable/error/recovered | Explication, action de reprise, pas de faux succès |
## Layout
Desktop référence 1440x900 et contrôle 1280x720; grille flexible, dock et contexte stables, panneaux redimensionnables si rendu le permet. Mobile référence 360x800, tablette 800x1280, une surface active, cibles tactiles 48 unités logiques et saisie visible. Breakpoint 768 proposé, à adapter aux capacités réelles et non aux seuls pixels physiques. Zoom du texte sans débordement bloquant.
## Accessibilité et QA
Focus visible de 2 unités, bordure essentielle, états non couleur-seule, taille de texte ajustable, mouvement réduit, ordre clavier et alternative tactile. Le contraste des paires répertoriées a été calculé; le test réel des composants, DPI, typographie et lecteurs d'écran reste à exécuter. Les valeurs ne constituent pas une certification WCAG.
## Livrables suivants
T03 parcours et wireframes desktop (13 surfaces); T04 adaptations téléphone/tablette; T05 maquettes haute fidélité des surfaces critiques + bibliothèque de composants; T06 prototype interactif du flux GEN-01 et revue UX. Travail de conception indépendant de G1; aucune intégration UI de production avant ADR de rendu. Les noms et IDs de tâches P02 sont proposés pour organiser les cycles de deux missions.
