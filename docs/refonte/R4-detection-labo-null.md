# R4 · Règles de détection, labo évolutif, tableau d'enquête

Jalon R4 de la refonte, côté défense uniquement. Branche `claude/r4-detection-lab-null`, empilée sur R3.

## 1. Règles de détection personnalisées

- Format inspiré de Sigma, volontairement simple : `title`, `keywords` (tous présents), `exclude` (aucun présent), `threshold` (lignes par adresse source).
- Écran **Règles de détection** (hub, ou atelier du labo) : éditeur, test sur une nuit d'OP-01, enregistrement, modification, suppression. 32 règles au maximum.
- Notation (`RuleEngine.Grade`) : la règle attrape-t-elle l'attaquant ou son relais, et combien de sources légitimes lève-t-elle aussi (faux positifs) ?
- Compétence **def.rules** : Découverte si la règle attrape l'attaquant, Pratiquée si elle le fait sans faux positif.
- Les règles enregistrées tournent seules au début de chaque mission : leurs résultats s'affichent sous l'alerte.

## 2. Laboratoire libre évolutif

- Chaque mission terminée laisse son environnement dans le labo (sélecteur dès qu'il y en a plusieurs), graine au choix.
- **Équipement du poste** : 9 outils, débloqués mission après mission (règles et tableau après OP-01 ; e-mails, web, VPN, EDR Linux, journal Windows, proxy avec OP-02 à OP-07).
- Atelier : accès direct aux règles et au tableau depuis le labo.

## 3. Tableau d'enquête et mystère de NULL

- Dans chaque mission, un détail n'a rien à faire là. Rien ne le signale. Dans OP-01, il dort dans `/var/log/auth.log.1` (la nuit d'avant).
- Pendant l'enquête, le panneau « Tableau d'enquête » permet d'épingler une ligne ou une valeur. Bonne trouvaille : +100 points (« Détail anormal ») et l'indice rejoint le tableau, même si la mission échoue.
- Le tableau montre les 8 emplacements (OP-01 à OP-08) et des déductions qui apparaissent à 1, 2, 4, 6 et 8 indices. Que des observations : rien ne dit qui est NULL.

## Compatibilité et tests

- `auth.log` est inchangé : l'empreinte SHA-256 de la graine 20261219 reste celle du test de compatibilité. Les anciennes sauvegardes se chargent (fixture `profile-v1.json`).
- Nouveaux tests : `ProgressionTests` (notation des règles, plafond et sauvegarde, signature et épinglage, tableau après échec, déductions, équipement). 365 tests passent.
- Auto-test Godot : il épingle la signature, vérifie le tableau et ouvre les trois nouveaux écrans sur un profil jetable. Résultat : `GHOST_STATION_SELFTEST S 1770/1770`, profil réel inchangé.

## Captures (1366 × 768)

| Hub après OP-01 | Règles | Tableau |
|---|---|---|
| ![](captures/r4-hub-done-1366.png) | ![](captures/r4-rules-1366.png) | ![](captures/r4-board-1366.png) |

| Règles sous l'alerte | Labo (1366) | Labo (1920) |
|---|---|---|
| ![](captures/r4-alert-rules-1366.png) | ![](captures/r4-lab-1366.png) | ![](captures/r4-lab-1920.png) |
