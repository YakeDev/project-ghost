# GHOST-P00-T06 — Isolation, sécurité et modèle de menace
2026-12-14 | v0.1 | Proposition de préproduction | Genesis

## 1. Objectif et limites
**Exception documentée (révision du 20 décembre 2026) : mentor en ligne facultatif.** Le projet `Ghost.Mentor.Claude` peut contacter l'API Claude, uniquement si le joueur définit `GHOST_MENTOR=claude` avec ses propres identifiants; il est désactivé par défaut. Il ne reçoit que la projection `MentorContext` (briefing, objectifs, commandes récentes et leur sortie, question), toutes fictives; il n'a aucun outil, ne peut pas agir sur le jeu et ne doit pas donner les réponses. `Ghost.Core` ne le référence pas; sur délai (30 s) ou erreur, `HybridMentor` retombe sur l'aide hors ligne. Conséquences pour les tests : ISO-04 (réseau) se joue mentor désactivé, et le SDK Anthropic, embarqué dans les clients, figure à l'inventaire des dépendances (SEC-10). L'exception ne modifie pas la règle pour le reste du jeu.

Genesis est une simulation locale fermée; il n'est ni un outil d'intrusion ni un terminal de l'hôte. Le joueur interagit uniquement avec des données synthétiques et ressources virtuelles du mandat. La cible de fidélité technique de 96 % n'autorise aucune exception à cette frontière. Toute violation d'isolation bloque la livraison. Aucun laboratoire réel, agent IA actif ni environnement réseau n'est déployé par ce document.

## 2. Actifs et frontières de confiance
Actifs : fichiers et processus de l'hôte, réseau local et public, identifiants réels, sauvegardes privées, intégrité du monde simulé, données de progression et chaîne de distribution.
Entrées non fiables : saisie du terminal, paramètres UI, packs de contenu, sauvegardes, journaux, textes de mission, réponses d'IA futures. Le propriétaire du poste et du dépôt peut accéder aux fichiers locaux; le modèle ne promet pas de protéger les solutions ou scores contre ce propriétaire. Il vise le confinement, la robustesse et l'absence d'effets externes.
Frontière A : UI -> actions typées du moteur. Frontière B : chargeur -> contenu validé. Frontière C : port de stockage -> emplacement privé de l'application. Frontière D : éventuels services futurs -> architecture séparée et revue dédiée. Genesis n'ouvre pas D.

## 3. Registre des menaces
| ID | Menace | Mesure prévue | Gravité si non maîtrisée |
|---|---|---|---|
| SEC-01 | Saisie interprétée comme commande hôte | Interpréteur fermé; catalogue explicite; aucune création de processus ni évaluation dynamique depuis les entrées | Bloquante |
| SEC-02 | Confusion chemin virtuel/physique | Identifiants internes; adaptateur de sauvegarde à destination fixe; aucun chemin hôte issu du terminal | Bloquante |
| SEC-03 | Connexion à un réseau réel | Aucun client réseau dans le moteur; identifiants de réseau purement logiques; pas de permission réseau nécessaire pour Genesis | Bloquante |
| SEC-04 | Pack ou sauvegarde invalide | Schémas stricts, limites de taille/profondeur, types et références validés avant activation; refus atomique | Haute |
| SEC-05 | Action au-delà du mandat | Vérifier session, scope, acteur et permission pour chaque action et projection; refus par défaut | Bloquante |
| SEC-06 | Épuisement mémoire ou blocage UI | Longueur d'entrée, volume de texte, collections et file d'événements bornés; recherche littérale; annulation des opérations UI | Haute |
| SEC-07 | Contenu ou journal interprété comme code | Rendu texte échappé; aucun HTML/script ou URL active dérivée des données | Haute |
| SEC-08 | Corruption ou perte de sauvegarde | Écriture atomique, validation, copie précédente, reprise/reset explicite | Haute |
| SEC-09 | Secrets ou données réelles dans le dépôt | Données synthétiques, exclusion des clés, sauvegardes et fichiers locaux; revue avant commit | Haute |
| SEC-10 | Dépendance ou distribution compromise | Versions figées après prototype, inventaire des dépendances, revue des mises à jour, signatures selon plateforme, pas de mise à jour distante obligatoire | Haute |
| SEC-11 | IA future outrepassant ses permissions | Port narratif limité, données synthétiques, validation des sorties et absence d'exécution arbitraire; revue spécifique avant activation | Bloquante |
Les niveaux sont des hypothèses qualitatives; réviser après choix de plateforme et prototype.

## 4. Règles d'architecture
Core est indépendant des API disque, réseau et processus; les dépendances autorisées sont examinées. Application ne peut effectuer que des opérations sur des états et des ports typés. Le client et la persistance sont des adaptateurs avec privilèges minimaux. Le seul accès disque du jeu lié à la progression est le stockage privé fixe. Le moteur ne génère pas de destinations réseau, ne transmet pas les entrées au shell, ne charge pas de plugins arbitraires et n'exécute pas les chaînes des scénarios. Les ressources affichées ne confèrent jamais une autorisation.
La validation du périmètre est effectuée côté moteur même si l'UI masque un bouton. Les erreurs sont typées; les refus ne modifient ni ressources ni score, hormis un événement de diagnostic borné. Les événements d'audit sont distincts des journaux fictifs des missions. Pas d'identifiants réels, de télémétrie ni de compte distant nécessaires.

## 5. Matrice de validation avant livraison
| Test | Critère de réussite |
|---|---|
| ISO-01 dépendances Core | Analyse statique et revue : aucun appel réseau, shell ou accès physique accessible depuis les actions |
| ISO-02 terminal | Entrées inconnues, malformées et hors grammaire refusées; aucune création de processus observée |
| ISO-03 chemins | Navigation et entrées hors arbre logique n'affectent aucun fichier hôte; stockage limité à son emplacement prévu |
| ISO-04 réseau | Lancer et terminer une mission hors ligne; observer les opérations de l'application dans un environnement de test contrôlé; aucun trafic initié par le jeu |
| ISO-05 permissions | Actions et projections hors périmètre refusées sans modification des ressources |
| ISO-06 packs/sauvegardes | Données tronquées, versions inconnues, références invalides et tailles excessives refusées sans charger un état partiel |
| ISO-07 disponibilité | Limites de texte et d'événements respectées; UI réactive dans les conditions de test |
| ISO-08 persistance | Interruption d'écriture simulée, reprise cohérente ou reset explicite |
| ISO-09 rendu | Textes non fiables affichés comme texte; aucune action système déclenchée |
| ISO-10 distribution | Vérifier provenance, dépendances et artefacts; absence de secrets; installation et lancement sur appareils cibles |
Utiliser des fixtures synthétiques, des fichiers sentinelles temporaires et des observations de processus/réseau dans un environnement autorisé. Distinguer trafic du système d'exploitation et trafic attribuable au jeu. Tests automatisés à chaque modification pertinente; contrôle matériel avant release. Enregistrer version, plateforme, résultat, preuve, écart et correctif. Statut initial de tous les tests : non exécuté. L'analyse statique seule ne prouve pas le confinement.

## 6. Gates et gestion des incidents
G0 documentaire : T05/T06 revus, frontières et périmètre acceptés. G1 prototype : ISO-01 à ISO-06 et ISO-09 vérifiés pour les capacités disponibles. G2 vertical slice : tous tests pertinents passés; tout résultat manquant doit être explicitement justifié et ne peut masquer une capacité dans le périmètre. G3 campagne/polish : tests pertinents réexécutés sur la campagne complète et écarts documentés. G4 release : tous contrôles obligatoires réussis sur chaque plateforme livrée. Aucun score de fidélité ou de gameplay ne compense une fuite.
En cas d'anomalie : arrêter le prototype, préserver uniquement les diagnostics utiles sans données sensibles, désactiver la capacité concernée, corriger, reproduire et rejouer les tests avant réactivation. Prévoir un retour au menu et reset de session; ceci ne remplace pas l'isolation structurelle.

## 7. Extensions
Les laboratoires techniques et agents locaux futurs nécessiteront un modèle de menace indépendant, une validation explicite des frontières, du contrôle d'accès, de l'arrêt et de la réinitialisation. Aucun réseau public ou accès système arbitraire ne doit être ajouté à la simulation. Les technologies prospectives 2030–2050 restent des modèles fictifs et ne changent pas ces garanties. Ne pas annoncer de sécurité absolue : l'isolation effective dépendra des implémentations et preuves de test.

## 8. Décisions ouvertes
Choix du moteur de rendu, permissions effectives Windows/Android, mécanisme de stockage atomique, instrumentation de test et politique de dépendances à finaliser au prototype. Aucun test, build ou audit externe réalisé dans T06. Références internes : T01, T02, T04, T05.
