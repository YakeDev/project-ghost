# GHOST-P00-T07 — Direction artistique et UI/UX
2026-12-14 | v0.1 | Proposition de préproduction | Genesis

## 1. Intention : une station de travail qui raconte une histoire
GHOST doit évoquer un poste d'investigation professionnel, pas un décor de film hollywoodien. La beauté provient de la précision typographique, du rythme, du contraste, du soin des états et de la cohérence du monde. Le joueur doit vouloir rester dans cet univers même lorsqu'il ne reçoit pas de mission. Priorité : lisibilité, autonomie, découverte, immersion, puis spectacle. L'interface ne prétend jamais être l'OS hôte. Le contexte SIMULATION / OFFLINE et le périmètre de mission restent identifiables.

## 2. Signature visuelle — Quiet Intelligence
Direction provisoire : graphite, acier, lumière froide et accent cyan désaturé. Un second accent ambre signale l'attention, jamais un embellissement arbitraire. Pas de pluie de caractères, glitch permanent, néon envahissant, faux scan ou animation de progression sans opération réelle. Utiliser une grille technique, des surfaces mates, des séparations discrètes et une identité GHOST abstraite (signal, trace, espace négatif) à explorer dans les maquettes; aucun logo final n'est produit ici.
Les époques conservent la même grammaire d'interaction; 2030–2050 pourront faire évoluer matériaux, densité et représentations selon les technologies plausibles, sans transformer chaque écran en interface illisible de science-fiction.

## 3. Tokens proposés
| Token | Valeur de départ | Usage |
|---|---|---|
| background | #101318 | Fond principal |
| surface | #171C24 | Panneaux |
| surface-raised | #202733 | Fenêtres actives |
| border | #35404D | Séparateurs et contours |
| text-primary | #E8EDF2 | Texte courant |
| text-secondary | #AAB6C5 | Métadonnées |
| accent | #79D4DF | Sélection, focus et action primaire |
| success | #82D6A2 | Validation |
| warning | #F5C879 | Attention |
| danger | #FF9B9B | Erreur |
Couleurs à vérifier sur les paires effectivement utilisées; jamais la couleur seule pour un statut. Typographie : sans-serif de système ou police embarquable licenciée, monospace pour terminal, identifiants et journaux. Échelle indicative 12/14/16/20/24/32 px en équivalents logiques, tailles adaptables; le corps courant vise 16, les métadonnées 12–14, le terminal 14–16. Espacements 4/8/12/16/24/32/48; rayons 4/8/12; icônes 16/20/24. Pas de texte minuscule imposé. Vérifier licences avant intégration d'actifs.

## 4. Architecture d'information
Menu principal : Continue, New operation, Mission archive, Settings, Quit (si plateforme pertinente). Une nouvelle partie confirme la conservation ou réinitialisation du profil.
Bureau : barre de contexte (GHOST, époque, opération, statut simulé, sauvegarde), dock d'applications, espace de travail, panneau mission repliable. Applications : Mission Board, Inbox, Terminal, File Explorer, Network Atlas, Event Viewer, Evidence Journal, Report Desk. Archive et profil accessibles depuis le bureau; Help et paramètres sans perdre la session.
Le bureau n'est pas une copie de Windows. Les panneaux affichent des projections du moteur et chaque action passe par les contrats T04/T05. Les messages n'exécutent pas de contenu actif.
 
## 5. Écrans et états à concevoir
| ID | Surface | Contenu et comportement essentiels |
|---|---|---|
| UX-01 | Boot/menu | Identité, version, continue si sauvegarde valide, erreur de reprise explicite |
| UX-02 | Desktop | Dock, contexte, fenêtre active, panneau mission repliable |
| UX-03 | Mission board / brief | Mandat, limites, objectifs, accepter, reprendre, rejouer |
| UX-04 | Inbox | Liste de messages, détail, provenance et date fictive, état lu |
| UX-05 | Terminal | Historique, prompt virtuel, saisie, aide, erreurs typées, sélection/copier local |
| UX-06 | File Explorer | Arborescence virtuelle, fil d'Ariane, aperçu texte, permission refusée |
| UX-07 | Network Atlas | Graphe logique, légende, sélection, inspecteur et liste alternative |
| UX-08 | Event Viewer | Liste filtrable, chronologie, détails de source et références |
| UX-09 | Evidence Journal | Ajouter référence, observation, hypothèse, édition de note |
| UX-10 | Report Desk | Constat, preuves, hypothèse, confiance, recommandations, soumission |
| UX-11 | Debrief / progression | Objectifs, score motivé, erreurs, replay, prochain mandat |
| UX-12 | Settings / Help | Langue, texte, contraste, mouvement, audio, raccourcis, données locales |
| UX-13 | Recovery | Sauvegarde invalide, copie précédente, reset confirmé, aucun écran bloquant |
Chaque écran doit avoir états initial, vide, actif, erreur, indisponible et, le cas échéant, chargement et succès. Les erreurs exposent un motif et une action de reprise sans jargon inutile. Aucune information de solution n'est affichée prématurément.

## 6. Desktop et mobile
Desktop : fenêtre de travail redimensionnable, dock stable, onglets/panneaux pour éviter les fenêtres perdues, focus explicite; au moins deux panneaux côte à côte lorsque l'espace le permet. Référence de conception 1440×900, vérifier aussi 1280×720 et zoom de texte. Raccourcis proposés : Ctrl+K recherche locale de commandes d'interface (pas un shell), Ctrl+L focus terminal dans son contexte, Esc ferme le panneau/menu non critique; vérifier collisions et fournir une alternative visible.
Mobile : une application active au premier plan, navigation compacte par dock ou sélecteur, panneau mission en feuille ou écran dédié, aucun défilement horizontal imposé hors graphe/texte technique choisi. Concevoir pour téléphone et tablette, portrait et paysage; clavier logiciel ne masque pas la ligne de saisie. Cibles tactiles visées 48×48 unités logiques; zones de sécurité système et retour Android testés. Références 360×800 et 800×1280, dimensions logiques à adapter. Pas de miniature du bureau desktop.
Le graphe propose zoom/pan, sélection par liste et légende non dépendante des couleurs. Le terminal conserve l'historique et la sélection; aucune copie automatique depuis l'hôte. Les opérations locales doivent rendre la main à l'interface.

## 7. Design system et ergonomie cognitive
Composants : boutons primaire/secondaire/texte, champs, menus, onglets, dock, fenêtres, listes, arbre, badges de statut, alertes, modal de confirmation, panneau de détail, cartes de preuve, ligne de terminal, journal, graphe et légende. Contrats : variantes, états, focus, libellés, largeur minimale, comportement tactile et clavier. Favoriser reconnaissance plutôt que mémorisation, cohérence des termes, feedback immédiat, récupération d'erreur, divulgation progressive, proximité des actions et conséquences. Références méthodologiques à approfondir lors de la conception détaillée : design centré utilisateur, heuristiques de Nielsen, principes de Norman, Atomic Design, Pixel Perfect Precision et Refactoring UI. Ne pas présenter ces références comme une revue documentaire effectuée ici.
Accessibilité : contraste texte normal visé >=4,5:1 et texte large >=3:1, focus visible, navigation clavier, ordre logique, labels accessibles selon capacités du moteur choisi, taille de texte ajustable, réduction des mouvements, absence de clignotement. Les cibles sont vérifiées au prototype, pas déclarées conformes par ce document.

## 8. Motion et audio
Transitions discrètes 120–220 ms proposées, désactivables; aucun effet ne retarde une interaction critique. Feedback sonore facultatif, ambiance sobre non répétitive, volume indépendant et mute. Aucun signal uniquement sonore. Son, police et iconographie originaux ou sous licence vérifiée. Pas d'utilisation d'actifs tiers non autorisés.

## 9. Livrables et gates
Avant UI de production : inventaire des parcours, wireframes des 13 surfaces, variantes responsive, tokens/composants, maquettes haute fidélité des surfaces critiques et prototype interactif du flux GEN-01 (brief -> investigation -> preuve -> rapport -> débrief). Vérifier ensuite les états d'erreur, la navigation tactile et clavier, la lisibilité sur matériel cible. Ne pas bloquer le spike technique indépendant par l'achèvement des maquettes.
Critères d'acceptation provisoires : aucun débordement bloquant aux formats cibles; tous les parcours critiques sans souris et sur tactile selon plateforme; aucune erreur sans reprise proposée; contraste mesuré sur paires utilisées; état de simulation visible; flux GEN-01 terminé sans aide obligatoire lors du playtest et feedback qualitatif du joueur. Prévoir une revue pixel-level (alignements, densité, typographie, cohérence des états) et revue UX (compréhension, charge cognitive, autonomie). Aucun score d'utilisabilité ou résultat de test inventé.
Décisions ouvertes : logo, polices, iconographie, sons, choix du rendu, comportement final des fenêtres, détails des thèmes. Ce document est une spécification de direction artistique, pas une maquette ou interface implémentée.

## 10. Ghost Terminal — identité approuvée le 14 décembre 2026
L'interface globale conserve Quiet Intelligence. Le terminal reçoit une identité cyber plus affirmée, indépendante du thème global. Ghost Terminal est le thème de référence; Classic Hacker et Elite Cyber Ops sont des variantes à prototyper. La sélection et les préférences sont locales et ne modifient ni les commandes ni les résultats du moteur.

| Thème | Fond | Texte | Prompt / accent | Caractère |
|---|---|---|---|---|
| Ghost Terminal (défaut) | #0B111A | #E8EDF2 | #79D4DF | Noir bleuté, cyan, ambre pour les avertissements |
| Classic Hacker | #080D09 | #A9E6AC | #6BDC83 | Monochrome vert, évocation des terminaux historiques |
| Elite Cyber Ops | #15191F | #DCE3EA | #9AC7EE | Graphite, acier, bleu discret |

Typographie : JetBrains Mono en premier candidat, IBM Plex Mono en alternative; comparer la distinction 0/O, 1/l/I, la lisibilité des symboles et des caractères accentués, la couverture Unicode et le rendu sur téléphone. Utiliser une police réellement monospace, embarquée uniquement après vérification de licence; fallback monospace local. Ligatures désactivables, de préférence désactivées par défaut afin de conserver la représentation explicite des caractères de commande. Taille ajustable, hauteur de ligne adaptée, alignement des colonnes, curseur bloc ou barre configurable, clignotement désactivable. Prompt contextuel authentique, par exemple operator@ghost:~$, calculé à partir de la session virtuelle. Séparer clairement prompt, saisie, sortie, erreurs et avertissements; états identifiables autrement que par la couleur.

Ergonomie : historique, navigation clavier, sélection du texte, retour tactile et maintien visible de la saisie au-dessus du clavier mobile. Effets scanline et grain uniquement décoratifs, facultatifs et désactivés par défaut; aucune animation ne simule une action technique inexistante. Respecter réduction des mouvements. Le terminal reste explicitement virtuel, sans shell hôte ni modification des frontières T05/T06.

Validation : réaliser trois maquettes avec le même contenu fictif et les comparer à taille réelle sur Windows et Android. Mesurer le contraste, contrôler lisibilité et alignement, confort de saisie, zoom et performances. L'orientation Ghost Terminal est approuvée; les valeurs exactes des tokens, la police finale et la disponibilité des thèmes secondaires dans Genesis restent à confirmer au prototype. Ce complément est une spécification, pas une implémentation.
