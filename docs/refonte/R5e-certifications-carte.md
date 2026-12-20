# R5e · Certifications internes et carte d'opérateur

Jalon 7, côté défense. Les certifications sont **internes au jeu GHOST** et n'ont aucune valeur officielle (c'est écrit sur la carte et dans l'export texte).

## Les cinq certifications

| Code | Nom | Conditions |
| --- | --- | --- |
| GHOST-T1 | Analyste de triage | OP-01, OP-02, 1000 points en une Garde de nuit |
| GHOST-I2 | Analyste d'investigation | OP-03, OP-04, une règle de détection active, deux compétences « pratiquées » |
| GHOST-R3 | Réponse à incident | OP-05, OP-06, OP-07, trois dilemmes tranchés |
| GHOST-H4 | Chasseur de menaces | une Chasse terminée, 4 indices au tableau d'enquête |
| GHOST-O5 | Opérateur confirmé | OP-08 avec A ou S, trois compétences « maîtrisées », les quatre autres certifications |

- Attribuées au retour au hub (son + message), datées, et **jamais retirées** une fois obtenues.
- Chaque condition s'affiche cochée ou non : le joueur sait exactement ce qui lui manque.
- Moteur : `src/Ghost.Core/Station/Certifications.cs`.

## Carte d'opérateur (carte 12 du hub, après OP-01)

- Indicatif modifiable (lettres, chiffres, `-`, `_`, 20 caractères), matricule stable dérivé de l'indicatif (`GH-XXXX-XXXX`), grade.
- Missions réussies, compétences maîtrisées et pratiquées, records de Garde de nuit et de Chasse, tableau d'enquête, faction qui te fait le plus confiance.
- Badges des cinq certifications et bouton « Copier la carte (texte) ».

## Sauvegardes

Deux champs optionnels : `Certificates` (id → date) et `Callsign`. Une ancienne sauvegarde se charge avec des valeurs vides ; les valeurs trop longues ou invalides sont nettoyées au chargement.

## Vérifications

- `dotnet test` : 574 tests au vert (dont `CertificationTests` : profil vierge, vétéran qui obtient les cinq en une passe, chaque condition vérifiée, certification conservée après perte d'une condition, carte, aller-retour de sauvegarde, ancienne sauvegarde).
- `--station-selftest` : vérifie que toute certification méritée est attribuée au hub, ouvre la carte, profil réel intact → `S 1770/1770`.
- Captures 1366 × 768 et 1920 × 1080 : scène `card`.

![Carte d'opérateur](captures/r5e-carte-1366.png)
