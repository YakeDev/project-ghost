# GHOST-P00-T08 — Feuille de route de production et politique qualité
2026-12-14 | v0.1 | Proposition de préproduction | Genesis 0.1.0

## 1. Objectif et méthode
Livrer d'abord une expérience jouable, cohérente, hors ligne et testée, puis étendre le monde par incréments. Cible technique 96 % sur périmètre pré-enregistré, pas une mesure acquise. Le jeu est privé, solo, 2026 pour Genesis; évolution prospective 2030–2050 après validation des fondations. Regrouper deux missions de travail par cycle lorsque leurs dépendances le permettent. Un gate critique n'est jamais contourné pour respecter ce rythme.
Pas de calendrier ni de pourcentage de produit achevé avant le spike. Les pourcentages de P00 ne mesurent que les documents rédigés. Chaque tâche reçoit un statut : prévue, en cours, rédigée/implémentée, vérifiée, acceptée ou bloquée, accompagné de preuves.

## 2. Roadmap
| Phase | Livrable | Gate de sortie |
|---|---|---|
| P00 Préproduction | T01–T08 et Technology Evolution | Revue intégrale, cohérence et approbation documentaire |
| P01 Spike technique | Core minimal, UI de test, persistance, essais Windows et Android | ADR moteur, preuves de build et d'exécution Windows, confinement des capacités disponibles, décision Android documentée |
| P02 Design et fondations | Design system, wireframes, maquettes et prototype UX; solution C# et tests | Parcours GEN-01 validé en conception, dépendances et contrats revus |
| P03 Vertical slice | GEN-01 jouable de bout en bout, terminal, inbox, fichiers, preuves, rapport, débrief | Playtest, reprise, sécurité, feedback utilisateur; go/no-go avant expansion |
| P04 Simulation et campagne | Graphe réseau, identités, événements, quatre autres missions, progression | Cinq missions jouables et rejouables; tests déterministes et critères de réussite |
| P05 Polish et accessibilité | États d'erreur, navigation, performance, son optionnel, UX et QA | Contrôles sur appareils, corrections des défauts bloquants, cohérence graphique |
| P06 Packaging et release Windows | Installateur ou paquet local, notes de version, sauvegarde, procédure de mise à jour | Gate release complet, test installation/démarrage hors ligne, décision explicite |
| P07 Android | Adaptation tactile, packaging APK signé, tests téléphone/tablette | Même campagne, sauvegarde, isolation et critères applicables sur Android |
| P08 Extensions | Monde plus riche, économie, scénarios, agents narratifs locaux, laboratoires pédagogiques séparés si validés | Revue dédiée du périmètre, sécurité et performance de chaque capacité |
| P09 Technology Evolution | Profils 2030, 2035, 2040, 2050 | Hypothèses sourcées, plausibilité, cohérence, tests de migration et de régression |
P02 UX peut avancer en parallèle du spike P01, mais le rendu de production attend l'ADR. P07 bénéficie des essais Android de P01; ne pas annoncer un APK avant validation réelle. P08 et P09 ne sont pas des dépendances de Genesis.

## 3. Backlog immédiat
Après revue et fusion explicite de la PR P00 :
- P01-T01 : définir le protocole de spike, inventorier SDK et outils locaux, préparer solution et projet de tests C# minimal, documenter commandes et contraintes.
- P01-T02 : prototype déterministe de fichiers et terminal interne (pwd/ls/cat, refus d'entrée inconnue), tests d'invariants et absence d'accès externe.
- P01-T03 : candidat de rendu et premier bureau intégré, sauvegarde/reprise.
- P01-T04 : export/exécution Windows, essai Android sur téléphone et tablette, instrumentation et relevé des limites.
- P01-T05 : évaluation comparative et ADR (choix/repli), correctifs et contrôle des frontières.
- P01-T06 : revue du spike et décision de lancement de la tranche verticale, avec tâches UX P02 dépendantes identifiées.
T01/T02 sont le prochain cycle prévu. Les prototypes sont jetables si le choix de rendu échoue; conserver les tests utiles et éviter toute promesse de code de production prématuré.

## 4. Qualité : definition of done
Pour chaque tâche : périmètre clair, lien vers exigence, implémentation ou document versionné, revue de cohérence, critères vérifiés ou explicitement non exécutés, preuves reproductibles, risques/écarts documentés, aucun secret réel et aucune donnée externe. Les changements métier possèdent des tests positifs, négatifs et de non-régression pertinents. Les tests ne sont jamais déclarés réussis uniquement parce qu'ils sont écrits. L'UI couvre les états critiques, focus, récupération d'erreur et tailles cibles. La documentation évolue avec le code.
Les pull requests doivent rester petites et révisables; utiliser branches nommées, commits cohérents et notes de validation. Pas de fusion silencieuse; l'approbation du propriétaire est requise aux gates. Aucun déploiement public. Ne pas dépendre exclusivement de la CI hébergée : builds locaux reproductibles et instructions de dépannage. Les secrets de signature restent hors Git.

## 5. Tableau des gates
| Gate | Conditions minimales | Preuves |
|---|---|---|
| G0 — P00 | 9 documents revus; contradictions résolues; décisions ouvertes inventoriées; périmètre et risque acceptés | Rapport de revue, PR approuvée |
| G1 — P01 | Core et UI minimale fonctionnels; build et exécution Windows vérifiés; reprise; tests ISO pertinents; choix de rendu justifié; résultat Android documenté (blocage Android reportable, non assimilé à une validation) | Logs, résultats tests, ADR, observations matériel |
| G2 — P03 | GEN-01 de bout en bout, pas de blocage critique; autonomie et lisibilité évaluées | Playtest, vidéo/captures facultatives, tests et retours |
| G3 — P04/P05 | Cinq missions complètes, sauvegarde/reset, UX contrôlée, fidélité mesurée sur matrice approuvée | Matrice de tests, couverture, écarts, rapport qualité |
| G4 — Release | Contrôles d'isolation obligatoires T06 réussis sur chaque plateforme livrée; packaging vérifié; aucune anomalie critique ouverte | Artefact, checksum, résultats d'installation, release notes |
Le seuil 96 % est visé sur le périmètre évalué. Si le seuil n'est pas atteint, documenter et corriger; une réduction de périmètre exige décision explicite et publication des exclusions, jamais modification opportuniste des tests. Une fuite d'isolation bloque toujours la release. L'acceptation Windows ne vaut pas acceptation Android.

## 6. Mesures de pilotage
Suivre : tâches acceptées vs planifiées; tests exécutés et réussis par catégorie; fidélité pondérée T01/T05 et couverture; défauts critiques/majeurs ouverts; démarrage, latence et mémoire mesurés sur matériel; durée et réussite des parcours; qualité perçue (retour qualitatif du joueur); régressions de sauvegarde. Les seuils de performance du spike T04 sont provisoires; consigner appareils, versions et méthode. Ne pas inventer de score de plaisir, de sécurité absolue ni de date de livraison.
Priorité des anomalies : P0 confinement ou perte majeure de données (bloque), P1 impossibilité de terminer parcours critique (bloque), P2 dégradation significative (décision motivée avant release), P3 amélioration mineure (backlog).

## 7. Risques et arbitrages
- Export Android C# et capacités UI : spike et alternative avant investissement de production.
- Ambition trop large : protéger la tranche GEN-01, reporter systèmes futurs et économie complexe.
- Fidélité surestimée : matrice fixée à l'avance, comportement de référence, exclusions explicites.
- Isolation : contrôles de dépendances et observations runtime indépendantes; pas d'exception narrative.
- Fatigue de développement et limites CI : cadence par petits incréments, outils locaux, pas de surarchitecture.
- Spoilers : séparer briefs et réponses, ne pas afficher solutions dans les résumés; propriétaire du dépôt peut néanmoins les lire.
- Qualité artistique : maquettes et design system, états complets, playtest, revue pixel-level, licences vérifiées.
- Futur 2050 : registre des hypothèses et sources; science-fiction identifiée, pas de prévision garantie.

## 8. Clôture de préproduction
Inventaire attendu : T01 benchmark, T02 GDD, T03 narration, T04 architecture, T05 moteur, T06 isolation, T07 UI/UX, T08 roadmap, technology-evolution.md. Vérifier l'ensemble de la PR #1, rechercher notamment divergence des scores, des versions, des états de mission, du périmètre Android, des contraintes Expert et des règles de confidentialité. Distinguer propositions et décisions confirmées. Cette mission documentaire ne vaut ni revue intégrale ni fusion, ni compilation, ni test de sécurité. Le prochain acte est la revue G0, puis fusion uniquement après autorisation.
