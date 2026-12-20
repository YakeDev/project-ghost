# EVO-02 — Méthode de mesure de la fidélité du terminal simulé
2026-12-20 | Proposition, non exécutée | Remplace « cible 96 % » (T01) par une mesure définie

## Pourquoi
La cible de 96 % de fidélité technique (T01, T02) n'avait pas de méthode. Le test actuel `CorpusCoverageIsAtLeastEightyFivePercent` mesure autre chose : la part d'un corpus de commandes d'analyste que le shell simulé accepte. C'est un indicateur de couverture, pas de fidélité, et le corpus est écrit par l'équipe elle-même.

## Définition
**Fidélité d'une commande** = la sortie simulée est identique à celle d'une référence réelle (GNU coreutils/bash sur Linux) pour la même entrée et les mêmes fichiers, après normalisation. **Fidélité du terminal** = commandes fidèles / commandes du corpus, sur le périmètre déclaré. Une commande du corpus que le jeu n'implémente pas compte comme un écart, pas comme exclue (T01).

## Périmètre de référence
Le périmètre est la liste des outils et options annoncés par `help` et `man` du jeu (aujourd'hui : cat, ls, find, grep, head, tail, sort, uniq, wc, cut, awk, sed, tr, column, tee, sha256sum, base64, etc.). Tout outil ajouté au jeu entre dans le périmètre et dans le corpus avant d'être annoncé.

## Protocole
1. **Corpus de cas** : un fichier versionné de cas `{id, outil, commande, fichiers d'entrée, sortie attendue}`. Au moins 5 cas par outil, couvrant les options annoncées, les cas limites (fichier vide, ligne sans fin, caractères non ASCII) et les erreurs (fichier absent, permission refusée, option inconnue).
2. **Références** : la sortie attendue est produite une fois par la vraie commande, dans un environnement de référence autorisé et isolé (conteneur Linux jetable, données synthétiques), puis figée dans le corpus avec la version de l'outil. Le jeu n'exécute jamais la vraie commande.
3. **Comparaison** : le banc de test exécute chaque cas dans le shell simulé et compare à la sortie figée. Normalisations autorisées et listées : dates, identifiants de processus, ordre non spécifié. Toute autre différence est un écart.
4. **Rapport** : fidélité par outil et globale, liste des écarts (ID de cas, attendu, obtenu), version du jeu et des références. Un écart non corrigé est classé : bug, limite connue documentée dans `man`, ou hors périmètre retiré de `help`.
5. **Seuil** : la cible de 96 % s'applique à ce rapport, sur le périmètre déclaré, et non au monde réel. Les messages d'erreur comptent, puisqu'ils guident l'apprentissage.

## Ce que cette mesure ne dit pas
Elle ne mesure pas la fidélité des scénarios (journaux, réseaux, incidents) ni celle de l'OS simulé. Pour les journaux, une mesure séparée est à définir : comparaison de formats avec des échantillons réels anonymisés ou publics (ex. format `auth.log`, Apache combined, événements Windows). Les technologies futures (2030 et après) n'ont pas de score de fidélité (technology-evolution.md).

## Premier pas réalisable
Transformer le corpus existant (`AnalystCorpus` dans `TerminalTests`) en cas avec sorties de référence figées, outil par outil, en commençant par grep, sort, uniq, cut, wc, head, tail. Aucune mesure n'a été exécutée à ce jour.
