# R5b · Missions défensives OP-05 à OP-08

Second lot du jalon R5, côté défense uniquement. Branche `claude/r5b-defense-missions`, empilée sur R5a.
Avec ce lot, le chapitre Genesis compte 8 missions, toutes jouables de l'alerte au Miroir.

| Mission | Client fictif | Ce que le joueur apprend | Journaux | Confinement | Réaction de l'adversaire |
|---|---|---|---|---|---|
| OP-05 Racine | Kasai Énergie | Lire un arbre de processus (EDR : user, auid, parent), relier un shell root à une règle sudo trop large, repérer un compte créé pour revenir | `auth.log`, `edr/process.log`, `/etc/sudoers.d/` | verrouiller le compte, retirer la règle sudo | connexion avec le compte créé |
| OP-06 Domaine | Tanganyika Port | Lire les événements Windows (4624, 4672, 7045, 4769), repérer NTLM dans un domaine Kerberos, mesurer une propagation | `windows/security.log` | isoler le poste (EDR), désactiver le compte | propagation depuis un second poste |
| OP-07 Fuite | Mwangaza Média | Lire un proxy (bytes_out), distinguer les gros envois légitimes d'une exfiltration par morceaux, penser à l'impact humain | `proxy.log` | bloquer le domaine, isoler le poste | bascule vers un autre site |
| OP-08 Examen | Kivu Systems (retour) | Relier hameçonnage, VPN, propagation et fuite sur quatre journaux, sans tutoriel | `mail.log`, `proxy.log`, `vpn.log`, `security.log` | couper la session, réinitialiser, bloquer | nouvelle destination |

OP-05 montre la télémétrie (quel programme a lancé quel shell), jamais la manière de détourner un programme : c'est un exercice de détection.
Réussir OP-08 donne le grade **Opérateur** (en haut à droite du poste). Les 8 indices du tableau d'enquête et les 9 outils du labo sont alors débloqués.

## Tests
- `CatalogTests` couvre les 8 missions sur 4 graines. Un nouveau test joue tout le chapitre sur un profil : chaque mission doit être débloquée à son tour, le grade final est Opérateur, le tableau est complet et les 5 déductions sont visibles.
- 559 tests passent. Auto-test Godot : S 1770/1770, avec les 8 missions affichées à chaque étape.

## Captures (1366 × 768)
| Hub, chapitre terminé | OP-05 enquête | OP-06 alerte |
|---|---|---|
| ![](captures/r5-hub-all-1366.png) | ![](captures/r5-op05-enquete-1366.png) | ![](captures/r5-op06-alert-1366.png) |

| OP-07 confinement | OP-08 enquête | OP-08 débrief |
|---|---|---|
| ![](captures/r5-op07-action-1366.png) | ![](captures/r5-op08-enquete-1366.png) | ![](captures/r5-op08-debrief-1366.png) |

## Suite
Choix moraux et conséquences, puis Garde de nuit et Chasse, puis certifications et carte d'opérateur.
