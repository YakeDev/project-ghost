# R5a · Missions défensives OP-02 à OP-04

Premier lot du jalon R5, côté défense uniquement. Branche `claude/r5-defense-missions`, empilée sur R4.
Chaque mission suit la boucle du poste : alerte, contrat, enquête au terminal, confinement (avec la réaction de l'adversaire), rapport, débrief et Miroir (reconstitution fictive, vue du défenseur).
Tout est généré depuis la graine : noms fictifs, adresses des plages de documentation (RFC 5737) ou privées.

| Mission | Client fictif | Ce que le joueur apprend | Journaux | Confinement | Réaction de l'adversaire |
|---|---|---|---|---|---|
| OP-02 Hameçon | Lumen Santé (clinique) | Lire les en-têtes d'un e-mail, repérer un domaine sosie, mesurer une campagne, distinguer clic (GET) et mot de passe envoyé (POST) | e-mail signalé, `mail.log`, `proxy.log` | bloquer le domaine du lien, réinitialiser le compte | seconde vague avec un nouveau lien |
| OP-03 Vitrine | Baobab Market (boutique en ligne) | Lire un journal Apache, repérer un balayage (rafale de 404, agent utilisateur d'outil), trouver la réponse 200 qui compte | `apache2/access.log` | bloquer l'adresse (WAF), retirer le fichier exposé | même outil depuis une autre adresse |
| OP-04 Pont | Ndovu Logistique | Repérer une connexion VPN anormale (pays, heure, sans MFA), suivre l'adresse interne d'une session jusqu'au serveur de fichiers | `vpn.log`, `fileserver.log` | couper la session, verrouiller le compte | second compte volé, même adresse |

Chaque mission a aussi : tutoriel Recrue pas à pas, indices en trois paliers (Rappel, Piste, Démonstration), pièges dans le rapport (dont « sanctionner la personne »), techniques MITRE ATT&CK, horloge d'incident, trois compétences, et sa trace de NULL (indice du tableau d'enquête).

## Changements du poste
- Graphique d'alerte, alertes secondaires, titre du panneau d'actions, texte des champs et boutons d'action, heure du journal en direct : décrits par la mission, plus codés pour OP-01.
- Débrief : boutons qui passent à la ligne, titres « L'incident, minute par minute » et « revoir l'incident ».
- Hub : messages de suite pour chaque mission terminée.

## Tests
- `CatalogTests` vérifie chaque mission du catalogue (OP-01 compris) sur 4 graines : partie complète avec réaction et reprise de sauvegarde, chaque indice « Démonstration » mène à la réponse, chaque exemple du tutoriel fonctionne, mauvaises cibles refusées, Miroir construit sur de vraies lignes, signature NULL présente et épinglable, génération déterministe, adresses uniquement privées ou de documentation, chaîne de campagne.
- 462 tests passent. Auto-test Godot : il affiche chaque mission à chaque étape, puis son Miroir. Résultat : `GHOST_STATION_SELFTEST S 1770/1770`.
- OP-01 n'a pas changé (empreinte de compatibilité conservée).

## Captures (1366 × 768)
| OP-02 alerte | OP-02 enquête | OP-03 enquête |
|---|---|---|
| ![](captures/r5-op02-alert-1366.png) | ![](captures/r5-op02-enquete-1366.png) | ![](captures/r5-op03-enquete-1366.png) |

| OP-04 alerte | OP-04 confinement | OP-04 débrief |
|---|---|---|
| ![](captures/r5-op04-alert-1366.png) | ![](captures/r5-op04-action-1366.png) | ![](captures/r5-op04-debrief-1366.png) |

## Suite
R5b : OP-05 (élévation de privilèges Linux), OP-06 (mouvement latéral Windows), OP-07 (fuite via le proxy), OP-08 (examen).
