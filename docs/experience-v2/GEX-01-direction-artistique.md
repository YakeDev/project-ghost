# GHOST Experience 2.0 — GEX-01 direction artistique et architecture
2026-12-14 | Proposition de refonte, indépendante du moteur existant.

## Diagnostic
Le joueur a réussi GEN-01 (100/100 visible) après la mise à jour de guidage, mais juge la structure et l'identité visuelle insuffisantes. Les captures montrent un dock textuel volumineux, des cartes uniformes et une expérience proche d'un formulaire. Les 215 tests passés concernent la révision précédente au guidage; les 225 tests écrits après guidage n'ont pas de résultat fourni. Aucun remplacement du moteur ni changement des sauvegardes dans cette branche.

## Références et décisions
Sources de benchmark consultées lors du travail précédent, références à consulter pour leurs visuels; aucune copie de code, logo, écran, texte narratif ou asset.
- Hacknet https://store.steampowered.com/app/365450/Hacknet/ : narration par messages et terminal au centre; GHOST garde un univers original.
- NITE Team 4 https://store.steampowered.com/app/544390/NITE_Team_4/ : identité opérationnelle et missions contextualisées.
- Uplink https://store.steampowered.com/app/1510/Uplink/ : carrière, contrats, récompenses et choix; ne pas introduire une économie vide.
- Grey Hack https://store.steampowered.com/app/605230/GreyHack/ : autonomie et découverte; GHOST reste solo, hors ligne et simulé.
- Hack The Box https://www.hackthebox.com/hacker/hacking-labs : pratique et guidage progressif; ne pas transformer le jeu en LMS.
- eDEX-UI https://github.com/GitSquared/edex-ui : panneaux techniques et esthétique fonctionnelle futuriste; projet archivé, aucune dépendance.
- cool-retro-term https://github.com/Swordfish90/cool-retro-term : personnalité du terminal, effets désactivables, aucune dépendance.

## Identité: SIGNAL / Quiet Intelligence 2
Charbon #080D13, surface #101923, panneau #142230, bordure #344657 (décorative), texte #E8F0F5, texte secondaire #A6B8C8, cyan #63E6D4, ambre #F5C879, danger #FF8794, succès #83DEA5. Boutons primaires cyan avec texte sombre. Pas d'arc-en-ciel, pas de faux indicateurs animés. Grille 4/8/12/16/24/32. Angles 2–6 px, lignes fines, densité contrôlée. Typographie sans serif system/Inter candidat; monospace JetBrains Mono candidat, Consolas fallback, ligatures désactivées. Aucun téléchargement de police, validation de licence avant embarquement. Cartes de mission avec visuel abstrait original et identifiant. Son directionnel: brefs signaux de message, validation et alerte, ambiance réglable; pas de son implémenté dans la maquette. Animations 120–220 ms et mode réduit.
 
## Architecture
HQ: accueil, campagne, dossier opérateur, réglages. Un CTA Reprendre ou Lancer; progression et récompenses visibles sans exposer les solutions.
OPS: briefing narratif, objectifs et périmètre, niveau, préparation; débrief à la fin. Revenir au HQ sans perdre le mandat.
WORKSTATION: barre haute 48 px, dock 56 px, espace central dominant, panneau contextuel 280 px à partir de 1200 px. Terminal avec historique scrollable et saisie ancrée; réseau et événements liés aux actions réellement observées; fichiers liste/détail; preuve capturée avec source, pas de copier-coller d'ID. Outils contextuels selon mission, pas quinze boutons visibles en permanence. Retour au briefing toujours disponible. Pas d'ordinateur réel ou terminal hôte.
1280x720 et 1440x900: panneaux côte à côte; 916x600: panneau objectifs repliable, dock compact; mobile 360x800: un outil à la fois, navigation inférieure, clavier sans masquer la saisie. 48 px tactile; focus visible, texte redimensionnable, statuts non dépendants de la couleur. Localisation français/anglais à finaliser en production; identifiants et commandes inchangés.
 
## Portée de la maquette
HTML autonome de démonstration en français, sans requêtes externes, persistance, système réel ou dépendance. Parcours HQ → OPS → WORKSTATION → DEBRIEF. Données fictives de prévisualisation, distinctes des cinq missions existantes. Pas de note réelle, de déblocage ou de migration; état de démonstration en mémoire. On ne remplace pas la scène Godot avant validation. 
## Gate GEX
Joueur comprend le rôle et le but sans explication externe; peut commencer et retrouver ses objectifs; peut saisir une commande sans faire défiler la page; chaque état visible est relié à une action ou explicitement fictif; débrief explique la conséquence; aucune action de l'UI ne quitte le monde simulé. Tester au minimum 1440x900, 1280x720, 916x600, 800x1280, 360x800 et clavier. Aucun résultat de validation revendiqué avant test.
