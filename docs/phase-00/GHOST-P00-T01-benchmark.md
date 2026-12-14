# GHOST-P00-T01 — Benchmark et cadrage initial
Date : 2026-12-14 | Statut : proposition à valider | Cible : Genesis 0.1.0

## Vision
PROJECT GHOST est un jeu solo privé de simulation informatique, privilégiant la liberté d'exploration, la cohérence des systèmes, la résolution de problèmes et la progression réelle des compétences. Le monde est fictif, les missions autorisées et les environnements isolés. Windows d'abord; Android autonome ensuite, avec un mode connecté facultatif pour les laboratoires locaux.

## Benchmark
| Référence | Apport documenté | Décision proposée |
|---|---|---|
| Grey Hack | Monde persistant procédural, commandes et scripts modifiables | État du monde persistant, terminal interactif et scénarios reproductibles |
| OWASP Juice Shop | Application volontairement vulnérable à but pédagogique | Envisager des exercices dédiés dans un laboratoire isolé ultérieur; aucun accès externe depuis le jeu |
| Godot .NET | Moteur multiplateforme avec C#; export Android expérimental | Tester un prototype tactile et un export avant de retenir définitivement le moteur |

Sources consultées le 14 décembre 2026 :
- https://store.steampowered.com/app/605230/Grey_Hack/
- https://owasp.org/projects/juice-shop/
- https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_android.html
- https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/

Limites : benchmark documentaire, sans test pratique comparatif ni mesure de performance. Aucun score de fidélité mesuré.

## Boucle de jeu
Recevoir un mandat fictif -> examiner le contexte -> explorer les ressources autorisées -> formuler et tester une hypothèse -> recueillir des preuves -> soumettre un rapport -> recevoir une évaluation et une progression.
Les conséquences découlent de l'état du moteur, jamais d'une décision arbitraire de l'IA. Les erreurs peuvent être examinées et rejouées. Le joueur peut ignorer les indices, mais pas les règles de périmètre.

## Genesis — périmètre minimal
- Bureau 2D avec fenêtres, terminal simulé, messagerie, fichiers et journal.
- Une organisation fictive avec postes et services virtuels, données synthétiques, état persistant.
- Cinq missions : prise en main, inventaire réseau fictif, analyse de journaux, enquête de permissions de fichiers et diagnostic d'un incident.
- Terminal compatible avec un sous-ensemble documenté de commandes usuelles de navigation et consultation (pwd, ls, cd, cat, grep, help). Entrées interprétées par le moteur interne et jamais transmises au shell hôte.
- Sauvegarde locale, reprise, réinitialisation et débriefing; interface anglaise, aide française.
- Pas de dépendance LLM, de compte distant ni de réseau public pour la première version.

## Deux niveaux de simulation
A. Moteur purement virtuel et déterministe : modèle du système de fichiers, réseau fictif, identité, permissions, événements, missions. Utilisable hors ligne sur les deux plateformes.
B. Laboratoires dédiés futurs : services pédagogiques volontairement vulnérables, séparés du moteur et accessibles exclusivement dans un périmètre local autorisé. Validation indépendante de l'isolation avant intégration. Pas de pont vers le réseau public, pas de données ni d'identifiants réels; arrêt d'urgence, réinitialisation et contrôle d'accès.
Les agents IA futurs ne disposent ni d'un shell hôte ni d'un accès réseau arbitraire; leurs actions passent par une API simulée à permissions minimales. Les résultats techniques restent vérifiables sans IA.

## Mesurer la fidélité
La cible de fidélité technique est fixée à 96 % sur le périmètre de référence validé. Elle est une ambition de conception et non un résultat acquis, ni une promesse de reproduction exhaustive du monde réel. Les capacités non implémentées doivent être comptabilisées comme écarts si elles relèvent du périmètre évalué. Le périmètre et les cas de test sont définis avant l'évaluation. Évaluer les comportements par tests comparatifs documentés avec un environnement de référence autorisé et avec données fictives. Grille provisoire :
- Système de fichiers et terminal : 25 points.
- Réseau et services : 25 points.
- Identités et permissions : 15 points.
- Événements, journaux et persistance : 15 points.
- Missions et conséquences cohérentes : 15 points.
- Ergonomie opérationnelle : 5 points.
Pour chaque domaine, mesurer la proportion de cas de test réussis et appliquer sa pondération. Publier couverture, écarts, limitations et résultats. Toute fuite hors du périmètre est un échec bloquant indépendamment du score.

## Critères d'acceptation de Genesis
- Une installation locale permet de démarrer sans Internet.
- Les cinq missions sont jouables de bout en bout et disposent de critères de réussite déterministes.
- Les fichiers, permissions et événements restent cohérents après sauvegarde/reprise.
- Les entrées terminal ne déclenchent aucun processus hôte ni aucune connexion arbitraire.
- Les tests démontrent que les sorties du moteur sont confinées au monde virtuel.
- Aucun secret réel dans le dépôt ni dans les scénarios.
- Windows testé sur matériel cible; Android évalué par un prototype séparé avant engagement.

## Gouvernance
Travail par branches et PR, validation explicite avant fusion. Pas de code de production avant approbation du GDD et du prototype technique.
P00-T02 : GDD; P00-T03 : univers et gameplay; P00-T04 : architecture et prototype multiplateforme; P00-T05 : spécification du moteur; P00-T06 : modèle de menace et plan de validation d'isolation; P00-T07 : direction artistique; P00-T08 : roadmap et gates.
