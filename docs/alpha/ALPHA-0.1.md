# GHOST OS — Alpha 0.1 : stabilisation
2026-12-20 | Statut : ouvert, aucun critère humain encore validé | Remplace la liste A01–A10 de P05-T01/T02, écrite pour les cinq missions Genesis

## Objectif
Obtenir une première version de GHOST OS qui se joue de bout en bout sans blocage, ne perd pas les sauvegardes et reste enfermée dans la simulation. Le jeu est fait d'abord pour son créateur : l'Alpha est atteinte quand lui-même peut s'en servir pour apprendre, sans friction ni doute sur la sécurité. Pas de nouveauté avant cela.

## Gel du périmètre
- **Autorisé** : corriger un bug, ajouter un test, réduire une friction constatée en jouant, mettre à jour la documentation.
- **Interdit** : nouvelle opération, nouvelle application du poste, nouvelle époque, nouveau système de progression. Toute idée est notée dans « Idées reportées » (fin de document), pas codée.
- Le gel dure jusqu'à la décision « Alpha 0.1 atteinte » (section Sortie).

## Critères

| ID | Critère | Preuve attendue | État |
|---|---|---|---|
| AL-01 | Le projet compile et tous les tests passent | `dotnet build Ghost.slnx`, `dotnet test`, 257 contrôles `Ghost.Core.Checks` | **Fait (Linux, CI)** : 685/686, 1 ignoré qui demande PowerShell; 257/257 |
| AL-02 | Le client Godot compile et démarre sans erreur, en headless | Job CI `game` : selftest de la station, test du bureau, audit des fenêtres | **Fait (CI, headless)** |
| AL-03 | Le jeu se lance et s'affiche sous Windows | `.\scripts\run.ps1` ; capture d'écran du bureau | À faire (joueur) |
| AL-04 | OP-01 à OP-08 se terminent à la main, sans aide du développeur | Journal de partie : une ligne par opération (résultat, durée, blocage éventuel) | À faire (joueur) |
| AL-05 | Fermer et rouvrir reprend au bon endroit; une sauvegarde plus ancienne se charge | Test manuel (liste ci-dessous) + fixture `profile-v1.json` | Partiel : fixture testée en CI; reprise réelle à faire |
| AL-06 | Fenêtres fiables : réduire, agrandir, plein écran (F11), fermer, Alt+Tab, ancrage | Audit automatique headless (fait) + 15 minutes de manipulation réelle | Partiel : audit CI fait; usage réel à faire |
| AL-07 | Le terminal tient les commandes annoncées par `aide` et `man` | Corpus du `TerminalTests` (couverture ≥ 85 %) + usage réel | Partiel : couverture testée; fidélité non mesurée (voir EVO-02) |
| AL-08 | Isolation du cœur : aucun processus, réseau ni disque hôte | `IsolationTests` (ISO-01/02/03), PR #42 | **Fait pour `Ghost.Core` et le terminal** ; client Godot et Windows non vérifiés |
| AL-09 | Le mentor en ligne est inactif par défaut et le jeu est complet sans lui | Lancer sans `GHOST_MENTOR`; relire `ClaudeMentor` (fait) | **Fait (lecture de code)** ; à confirmer en jeu |
| AL-10 | Aucune opération n'envoie de trafic réseau tant que le mentor est inactif | Observation réseau pendant une partie (ISO-04) | À faire |
| AL-11 | Lisibilité : texte redimensionnable, contraste, tailles 1366×768 et 1920×1080 | Captures et notes | Partiel : captures du dépôt; à confirmer en jeu |
| AL-12 | Démarrage ≤ 5 s et réponse d'une commande ≤ 100 ms sur le PC du joueur | Mesure chronométrée, matériel noté | À faire (cibles provisoires) |

Android (ancien A10) est **hors Alpha 0.1** : non vérifié, reporté après Windows (G0).

## Parcours de test pour le joueur (Windows)
À faire dans l'ordre; noter chaque anomalie dans le registre ci-dessous au moment où elle arrive.
1. **Récupérer et lancer** : `git pull` sur `main`, puis `.\scripts\run.ps1`. Noter la durée de démarrage et toute erreur.
2. **Premier lancement** : micrologiciel, installation en six étapes, connexion. Redémarrer, vérifier que l'installation n'est pas rejouée.
3. **Bureau** : ouvrir chaque application (Terminal, Messagerie, Fichiers, Alertes, Enquête, SIEM, Réseau, Cours, Paramètres, Intranet, Bloc-notes, Tâches). Pour chacune : réduire, agrandir, F11, fermer.
4. **OP-01** : de l'alerte au débrief. Fermer le jeu en cours de mission, rouvrir, reprendre.
5. **OP-02 à OP-08** : une à la fois. Noter les passages où l'on ne sait pas quoi faire, et ceux où un indice trahit la réponse.
6. **Choix moraux, Miroir, tableau d'enquête (NULL)** : vérifier qu'ils s'ouvrent depuis le débrief et le hub.
7. **Cours** : ouvrir deux fiches, lancer une commande « à essayer » dans le terminal, faire un quiz.
8. **Paramètres** : changer le fond d'écran, l'ambiance, le son, la taille du texte; redémarrer, vérifier que tout est retenu.
9. **Terminal** : `aide`, `man grep`, un enchaînement avec `|`, `>`, `&&`; une commande inconnue; une commande qui ne doit pas marcher (`curl`, `bash`).
10. **Fin** : Éteindre depuis le menu de session; rouvrir; vérifier la progression.

## Registre des anomalies
Une ligne par anomalie. Gravité : **B** bloquant (empêche de continuer ou perd des données), **M** majeur (gêne nette, contournement possible), **m** mineur.

| # | Date | Où (opération / appli) | Ce qui se passe | Attendu | Gravité | État |
|---|---|---|---|---|---|---|
| | | | | | | |

## Limites connues au 20 décembre 2026
- Le rendu Godot n'a pas été exécuté hors CI headless; aucune capture n'a été prise en jeu réel par l'auteur de ce document.
- Windows n'est vérifié par aucun test automatique (le seul test PowerShell est ignoré sur Linux).
- La fidélité du terminal est une couverture de corpus, pas une mesure comparée à de vraies sorties (EVO-02, non exécuté).
- L'isolation est prouvée pour `Ghost.Core`; le client Godot, le SDK du mentor embarqué et le comportement réseau à l'exécution (ISO-04) ne le sont pas.
- GDD §5, §6 et §7 d'origine décrivent encore la version initiale; §0 et §5 bis priment.
- Branche `feat/french-ui` non fusionnée (catalogue de traduction non branché); décision à prendre.
- Vingt et une branches redondantes subsistent sur GitHub (nettoyage manuel).

## Sortie : Alpha 0.1 atteinte quand
1. AL-01 à AL-12 sont à « Fait », ou reportés avec une raison écrite.
2. Aucune anomalie **B** ouverte; les **M** ouvertes sont listées avec leur contournement.
3. Le joueur a terminé OP-01 à OP-08 deux fois, dont une sur une sauvegarde créée avant une mise à jour.
4. Un tag `alpha-0.1` est posé sur un commit de `main` dont la CI est verte.
La décision est celle du créateur.

## Idées reportées (ne pas coder avant la sortie)
_À remplir en jouant._
