# R5d · Garde de nuit et Chasse

Deux modes rejouables à l'infini, côté défense uniquement.

## Garde de nuit (débloquée après OP-02)

- Des alertes s'enchaînent ; le joueur **escalade** (E) un vrai incident ou **clôt** (C) un faux positif.
- Chaque motif existe en deux jumeaux qui portent **le même titre** : seuls les lignes de journal et le contexte permettent de trancher (ex. échecs SSH en rafale après un remplacement de clés annoncé).
- 100 points par bonne réponse, +20 par alerte de série ; trois erreurs terminent la garde.
- Après chaque verdict, l'explication s'affiche : chaque alerte enseigne quelque chose.
- Le record est conservé dans le profil (`NightWatchBest`).
- Moteur : `src/Ghost.Core/Station/NightWatch.cs` (génération déterministe par graine).

## Chasse (débloquée après OP-05)

- Aucune alerte : une journée de journaux bruts (`/var/log/chasse/auth.log`, `proxy.log`, `edr.log`) et trois hypothèses à prouver dans le terminal ou via le panneau :
  1. un compte de service qui ouvre des sessions par mot de passe ;
  2. un poste qui contacte un domaine à intervalle fixe (balise) ;
  3. un programme exécuté depuis `/tmp`.
- Mode Expert : les indices coûtent des points. Une ligne signée NULL se cache dans les journaux.
- Le meilleur score est conservé (`HuntBest`) ; « Nouvelle chasse » tire une autre graine.
- Moteur : `src/Ghost.Core/Station/Hunt.cs` (réutilise `OperationSession`).

## Sauvegardes

`HuntBest` est un nouveau champ optionnel : une sauvegarde existante se charge avec 0 (test `ProfileKeepsBestScoresAndOldSavesLoad`). Les valeurs négatives sont ramenées à 0.

## Vérifications

- `dotnet test` : 569 tests au vert (dont `WatchHuntTests` : déterminisme, équilibre vrai/faux, jumeaux de même titre, fin après trois erreurs, chaque indice de chasse mène à la réponse).
- `--station-selftest` : joue une garde complète et une chasse complète sur le profil isolé, vérifie les records, et confirme que le profil réel n'a pas bougé. Résultat : `S 1770/1770`.
- Captures 1366 × 768 et 1920 × 1080 : scènes `watch`, `watch-end`, `hunt`.

![Garde de nuit](captures/r5d-garde-1366.png)
![Relève](captures/r5d-releve-1920.png)
![Chasse](captures/r5d-chasse-1366.png)
