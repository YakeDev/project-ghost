# Refonte GHOST · R3 Tension et Miroir

Jalon GitHub « R3 — Tension et Miroir » (#19, #20). Base : PR #23.

## Tension (déjà livrée dans la PR #23)
- **Horloge de l'incident** : l'attaquant avance dans la kill chain pendant l'enquête (reconnaissance interne à 8 min, root à 16 min, exfiltration à 25 min de temps de mission). En pause pendant les explications en Recrue, arrêtée dès que la menace est contenue. Le débrief montre ce qui est arrivé et ce que ta vitesse a empêché.
- **Adversaire qui réagit** : une fois son adresse bloquée, l'attaquant revient depuis une autre, visible dans le journal en direct ; il faut la bloquer aussi.

## Le Miroir : reconstitution interactive
Décision de Yake (20 décembre) : le Miroir est, pour l'instant, une **reconstitution fictive et interactive** de l'incident, vue depuis les traces, avec une chronologie pour comprendre les événements.

![Miroir](captures/miroir.png)

- Accessible depuis le débrief (« Miroir : revoir la nuit pas à pas ») et depuis le hub (carte Miroir, une entrée par mission réussie, sur la graine de ta dernière partie).
- Six étapes pour OP-01 : le bruit normal d'une nuit, la rafale, le volume, l'essai qui réussit, la tentative sudo, l'intervention du SOC.
- Chaque étape montre : ce qui s'est passé, la technique ATT&CK, **les vraies lignes du journal généré** pour cette partie, et comment un défenseur la repère (avec la commande).
- Navigation : piste cliquable, ‹ ›, flèches ← →, Espace pour la lecture automatique.

## Données et compatibilité
- `MissionBlueprint.Reconstruction` (liste de `ReplayStep`) : chaque mission défensive future fournit la sienne.
- `MissionRecord.LastSeed` (nouveau champ, 0 par défaut) : les profils existants se chargent sans changement (test de non-régression).
