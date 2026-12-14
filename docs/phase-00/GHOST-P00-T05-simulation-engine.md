# GHOST-P00-T05 — Spécification du moteur de simulation
2026-12-14 | v0.1 | Proposition de préproduction | Genesis 2026

## 1. Mission du moteur
Ghost.Core reproduit des comportements informatiques observables au sein d'un monde synthétique fermé. La cible est 96 % de fidélité sur le périmètre validé, non la reproduction exhaustive d'un OS ou d'Internet. Aucun accès réseau, processus ou système de fichiers hôte depuis les interactions du joueur. Les modules sont des domaines logiques d'une bibliothèque C# pure, pas des microservices.

## 2. Modèle de domaine
| Objet | État minimal | Invariant |
|---|---|---|
| WorldState | version, eraId, seed, tick, revision, collections | Une seule révision engagée à la fois |
| VirtualHost | id, label, osProfile, virtualNetworkId, serviceIds | Références internes valides |
| VirtualNetwork | id, nodes, links, segments | Les liens relient des nœuds existants; aucun endpoint réel |
| VirtualService | id, hostId, kind, status, role | Statut et rôle issus du catalogue fictif |
| VirtualIdentity | id, groupIds, role | Aucun identifiant ou secret réel |
| VirtualFile | id, parentId, name, type, ownerId, groupId, mode, text | Arbre logique acyclique; chemins distincts entre frères |
| Session | missionId, actorId, hostId, cwdId, scopeId | Tous les objets appartiennent au scénario autorisé |
| WorldEvent | sequence, tick, type, subjectId, payload | Ordre stable; données synthétiques |
| Evidence | id, sourceId, eventSequence, observation | Source existante et provenance vérifiable |
| MissionState | status, objectives, report, score | Transition autorisée, progression non duplicable |
Les identifiants sont opaques; ils ne sont jamais convertis en chemins physiques, URL ou commandes. Les collections sont bornées par le chargeur de contenu. Les objets affichés ne confèrent pas de permission par eux-mêmes.

## 3. Boucle d'exécution
Action typée -> vérification du format, session, périmètre, permissions -> calcul de transition pure -> validation des invariants -> engagement atomique de la nouvelle révision et des événements -> projection UI -> persistance via port applicatif.
Un refus n'altère ni les ressources ni la progression; il peut produire un événement de diagnostic borné. Une action de lecture ne modifie pas le contenu. Définir explicitement les actions qui avancent l'horloge logique; pause et fermeture n'avancent pas le monde. Les événements programmés à un tick sont traités dans l'ordre de leur identifiant. Pas de concurrence d'écriture dans Genesis; sérialiser les actions.
Contrats conceptuels : ActionRequest(sessionId, expectedRevision, actionKind, typedArgs); ActionResult(status, revision, output, events, errorCode). Une révision périmée provoque un refus et un rafraîchissement UI. Pas de chaînes exécutables dans ces contrats.

## 4. Terminal et système de fichiers
Le terminal implémente un interpréteur pédagogique interne avec une grammaire volontairement limitée : commande unique, arguments bornés et guillemets simples selon grammaire documentée. Aucune interprétation par le shell hôte. Pas d'exécution arbitraire, substitution, scripts externes, redirections physiques ou extensions chargées dynamiquement.
Catalogue Genesis :
- pwd : affiche le chemin logique du répertoire courant.
- ls : liste les entrées visibles et leurs métadonnées prises en charge.
- cd : change de répertoire virtuel si autorisé; racine logique non franchissable.
- cat : affiche le texte synthétique d'un fichier accessible.
- grep : recherche littérale bornée dans des données textuelles autorisées; pas de moteur regex en Genesis.
- help : syntaxe et capacités effectivement disponibles.
Les options supportées sont documentées dans un registre de commandes. Les options non prises en charge et les syntaxes hors grammaire renvoient une erreur explicite; ne jamais prétendre à une compatibilité POSIX complète. La résolution du chemin opère sur l'arbre logique, avec contrôle d'accès à chaque traversée. Le sous-ensemble des permissions lecture/consultation et traversée est spécifié et testé avant implémentation; ni liens symboliques, ni fichiers binaires, ni écriture de fichiers arbitraire dans Genesis. La mission de permissions est une investigation, pas une modification d'un système réel.

## 5. Réseau, services et événements
La topologie est un graphe déclaratif de machines, segments et relations; les services sont des états simulés. La carte expose uniquement les ressources du mandat. Les opérations Genesis concernent l'observation et la comparaison d'inventaires, de statuts et de journaux synthétiques, sans trafic réseau. Les changements de service proviennent de règles de scénario autorisées et prédéfinies. Les journaux sont structurés, ordonnés et référencés; leur projection textuelle peut être consultée dans le terminal. Les identifiants de réseau sont fictifs; ne jamais les résoudre ni les utiliser pour établir une connexion. Aucun moteur de paquets ou de protocoles réels dans Genesis. Leur éventuelle extension exige sa propre validation.

## 6. Contenu et missions
Pack JSON déclaratif versionné : schemaVersion, scenarioId, scenarioVersion, eraId, seed, briefing, scope, initialWorld, objectiveDefinitions, scheduledEvents, hints, scoringRules.
Le chargeur refuse les versions incompatibles, références orphelines, doublons, tailles excessives et types inconnus. Aucune expression exécutable ni script dans un pack. Les objectifs utilisent un catalogue fini de prédicats déclaratifs (preuve référencée, document consulté, observation correcte, chronologie cohérente, rapport complet). L'évaluateur conserve les critères de réussite indépendamment des briefs visibles. Un fichier local privé ne constitue pas une garantie anti-spoiler pour le propriétaire.
États : Locked -> Available -> Active -> Completed; Replayable est une capacité dérivée de Completed. Rejouer instancie une session distincte, sans effacer le statut historique ni le meilleur score. Une soumission insuffisante conserve la session active, sans XP ni déblocage; permettre une nouvelle soumission ou un reset. Le débriefing formatif ne révèle pas les réponses obligatoires manquantes. Abandon/reset restaure l'état initial du scénario; une seule session active. Guidage selon mode, critères identiques. Score 50/30/20 conformément au GDD; succès >=70 et objectifs obligatoires satisfaits. XP au premier succès, pas de cumul par répétition.

## 7. Persistance et évolution
Une sauvegarde versionnée contient identifiants de scénario, état courant, journal borné, preuve, profil et progression. L'adaptateur local est seul autorisé à effectuer des écritures dans l'emplacement privé prévu. Valider contenu et invariants à la lecture; récupérer sauvegarde précédente ou proposer reset explicite si corruption. Migrations testées sur fichiers synthétiques.
Les profils d'époque sont des ensembles versionnés de capacités, contenu et règles. Genesis n'active que 2026. Préserver la compatibilité des sauvegardes par version; les extensions futures sont prospectives et doivent signaler leur statut. IA future via projections limitées et actions typées, jamais arbitre du résultat.

## 8. Protocole de fidélité et tests
Pré-enregistrer une matrice de cas, référence, comportement attendu, classe et pondération avant mesure. Utiliser des environnements de référence autorisés et des données fictives pour les comportements de terminal et permissions. Répartir les poids de T01 : terminal/fichiers 25, réseau/services 25, identités/permissions 15, événements/persistance 15, missions/conséquences 15, ergonomie 5. Pour chaque domaine : poids × cas conformes / cas prévus; les cas manquants dans le périmètre comptent comme non conformes, aucune note si le périmètre n'est pas approuvé. Pour réseau/services, tester le niveau d'abstraction annoncé, pas une conformité aux protocoles non implémentés; publier les exclusions. Ne pas confondre score de fidélité et couverture des technologies réelles. Toute fuite hors périmètre bloque la livraison indépendamment du score.
Cas minimum : navigation racine, refus permission, fichier absent, texte Unicode, commandes inconnues, état inchangé au refus, références invalides, ordre d'événements, même scénario/graine et mêmes actions donnant même état, reprise, reset, score et XP idempotents. Tests de contrat de projection et de validation de packs. Tests de charge et seuils définis avec prototype T04; aucune mesure obtenue actuellement.

## 9. Ordre d'implémentation
A. Identifiants, état et invariants. B. Terminal et fichiers. C. Graphe réseau et services. D. Événements et preuves. E. Missions et score. F. Persistance et UI par adaptateurs. G. Tranche verticale GEN-01 et tests de sécurité avant expansion.
Dépendances : T02, T03, T04, T06. Ceci est une spécification; aucun moteur ou laboratoire actif n'a été créé.
