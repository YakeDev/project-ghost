# Refonte GHOST · R1 Fondations du poste et R2 OP-01 jouable

Jalons GitHub : « R1 — Fondations du poste » (#8 à #13) et « R2 — OP-01 Night Shift jouable » (#14 à #18).
Référence de design : la proposition validée par Yake le 20 décembre 2026 (hub + poste unique, boucle en six étapes, Miroir).

## Ce qui change pour le joueur

- **Un seul chemin.** Démarrage → hub → poste de mission. Plus d'onglets HQ, OPS, POSTE, de menu déroulant ni de dock.
- **Séquence de démarrage.** Vérifications du poste, logo, transmission canonique d'Echo. Une touche accélère, une deuxième passe.
- **Une question au premier lancement** : « As-tu déjà utilisé un terminal Linux ? » → Recrue, Opérateur ou Expert. Modifiable dans Réglages.
- **Le hub** : Continuer (la prochaine mission en grand), Opérations, Parcours (compétences), Labo libre (après OP-01), Messages.
- **Le poste** garde toujours la même disposition :
  - en haut, la barre de mission : étapes (Alerte › Contrat › Enquête › Confinement › Rapport › Débrief), horloge de l'incident, score ;
  - à gauche, « Maintenant » (l'objectif en cours, en grand, avec le champ de réponse), les questions, le contrat ;
  - au centre, l'outil de l'étape : file d'alertes SIEM avec graphique, contrat, terminal + actions, rapport, débrief ;
  - à droite, Echo (pas à pas en Recrue, questions sinon), le carnet de preuves, les messages de Mira, Sam et Echo.
- **100 % français** pour tout le texte du jeu. Les commandes et la sortie des outils Unix restent réelles (`grep`, `Failed password`).
- **Sauvegarde automatique** du profil et de la mission en cours (`user://ghost-operator.json`). Plus de boutons Sauvegarder / Charger.

## Captures (1600×900)

| | |
|---|---|
| ![Démarrage](captures/boot.png) | ![Hub](captures/hub.png) |
| ![Alerte](captures/alert.png) | ![Contrat](captures/contract.png) |
| ![Enquête en Recrue](captures/enquete-recrue.png) | ![Confinement](captures/action.png) |
| ![Rapport](captures/report.png) | ![Débrief](captures/debrief.png) |

Résolutions vérifiées (la base de mise en page est 1366×768 ; au-delà, tout s'agrandit proportionnellement) :

| 1366×768 | 1920×1080 |
|---|---|
| ![1366](captures/enquete-1366x768.png) | ![1920](captures/enquete-1920x1080.png) |

## Corrections après la revue de Néo

- `--station-selftest` et `--shot` utilisent un profil jetable : le profil du joueur n'est ni lu ni écrit (l'auto-test le vérifie).
- Tab appartient à l'autocomplétion dans le terminal et ne fait plus sortir le focus (vérifié par l'auto-test) ; Maj+Tab et Échap sortent du terminal.
- Les cases cochées du rapport sont enregistrées à chaque clic et survivent à une interruption ou un changement d'affichage.
- Les journaux ne coupent plus jamais une adresse ou un nombre : retour à la ligne seulement aux espaces ; colonnes latérales plus étroites pour élargir le terminal.
- Non-régression : un profil enregistré par cette version (`tests/Ghost.Core.Tests/Fixtures/profile-v1.json`) doit toujours se charger avec sa mission en cours, et OP-01 doit générer le même monde pour une même graine.

## OP-01 Night Shift, de l'alerte au débrief

1. **Alerte** : l'alerte critique SSH-BF-01 arrive. Le graphique compte les échecs SSH de la nuit par tranche de 30 min, calculés sur le vrai journal généré.
2. **Contrat** : mandat de Kivu Systems, périmètre autorisé / interdit, ce qu'on attend.
3. **Enquête** : quatre questions vérifiées par le moteur. Chaque bonne réponse devient une fiche avec la ligne de log qui la prouve.
   - Recrue : neuf étapes guidées, une commande à la fois, expliquée au moment où elle sert ; un clic met la commande dans le terminal ; l'horloge est en pause pendant les explications.
   - Opérateur : indices en trois paliers (rappel, piste, démonstration), −50 points chacun.
   - Expert : aucun indice ; Echo n'explique que les commandes.
4. **Confinement** : bloquer l'adresse sur le pare-feu, verrouiller le compte. Une mauvaise cible (IP du bureau, scanner de fond, root, un collègue) est refusée avec l'explication et coûte 50 points. **L'adversaire réagit** : une fois bloqué, il revient depuis une autre adresse, visible dans le journal en direct.
5. **Rapport** : constat pré-rempli par les preuves, techniques ATT&CK à cocher (avec des pièges), recommandations à cocher (avec des pièges).
6. **Débrief** : note (S, A, B, C), détail du score, la nuit minute par minute, ce que ta vitesse a empêché, ton rapport corrigé, ce qu'un analyste expérimenté aurait tapé, compétences gagnées, ressources (MITRE, Sherlock « Brutus », TryHackMe), et l'entrée vers le Miroir.

**Horloge de l'incident** : pendant l'enquête, l'attaquant avance (reconnaissance interne à 8 min, root à 16 min, exfiltration à 25 min de temps de mission). Elle s'arrête quand la menace est contenue. Les phases atteintes apparaissent comme dégâts dans le débrief ; le bonus de rapidité dépend des phases évitées.

**Compétences** : Découverte (réussie en Recrue), Pratiquée (Opérateur avec au plus un indice, ou Expert), Maîtrisée (Expert sans indice sur deux graines différentes).

## Commandes du terminal

Tab complète commandes et chemins (deux Tab listent les possibilités), ↑/↓ l'historique, Ctrl+L efface, Ctrl+C abandonne la ligne, `clear` efface.
Ctrl + / Ctrl − change la taille du texte partout. Échap ferme une fenêtre de réglages.

## Tester sous Windows

```powershell
./scripts/run.ps1            # build, import, lance le jeu
./scripts/test.ps1           # tests du cœur
```

Pour repartir de zéro (revoir la question du premier lancement) : Réglages › Réinitialiser le profil.

Sous Linux, `GODOT=/chemin/godot-mono scripts/verify.sh` joue en plus OP-01 de bout en bout sans écran (`--station-selftest`).
Captures d'écran d'un état précis : `godot --path prototypes/Ghost.Desktop -- --shot=/tmp/x.png --scene=alert|contract|enquete|enquete-recrue|action|report|debrief|hub|boot`.

## Revue proposée pour Néo

- Lisibilité à 1366×768 et à 1920×1080, taille du texte 14 à 24.
- Parcours Recrue complet sans aide extérieure, en chronométrant (cible : moins de 30 min).
- Clavier seul : Tab entre les champs, Entrée valide, focus visible.
- Textes : ton, longueur, cohérence du vocabulaire (preuve, contrat, confinement).
- Son : volume par défaut, ambiance, coupure.

## Architecture

- `src/Ghost.Core/Station/` : `MissionRun` (moteur d'une mission, étapes, actions, horloge, rapport, résultat, sauvegarde rejouable), `MissionBlueprint` (données d'une mission), `NightShiftMission`, `OperatorProfile`, `DetectionRule`.
- `src/Ghost.Core/Shell/ShellCompletion.cs` : autocomplétion.
- `prototypes/Ghost.Desktop/Station/` : `StationApp` (scène principale `Station.tscn`), `StationTheme` (système de design), `StationAudio` (sons synthétisés), `BootScreen`, `HubScreen`, `Workstation`, `TerminalView`, `MissionViews` (rapport, débrief, labo, réglages), `Widgets`.
- Police : JetBrains Mono (licence OFL 1.1, `assets/fonts/OFL-JetBrainsMono.txt`).
- L'ancienne interface (`CampaignWorkspace.tscn`) reste dans le dépôt mais n'est plus la scène de démarrage.
