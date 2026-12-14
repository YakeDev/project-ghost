# GHOST-P00-T03 — Univers narratif et gameplay
2026-12-14 | Version 0.1 | Proposition pour revue | Genesis

## 1. Canon et ton
GHOST est un collectif fictif d'experts indépendants mandatés pour des investigations numériques et audits autorisés. Le joueur incarne une recrue dont le parcours est déterminé par ses décisions et ses compétences. Le monde de Genesis s'ouvre en 2026; les époques suivantes sont décrites dans technology-evolution.md. Le ton est sobre, crédible, parfois mystérieux. Le jeu ne glorifie pas les intrusions hors mandat. Les noms, données et organisations sont synthétiques.
Une identité visuelle technique plutôt que hollywoodienne; le suspense vient des informations manquantes, contradictions, conséquences et choix, non de faux effets de piratage.

## 2. Lieux et personnages
| Entité fictive | Rôle | Comportement Genesis |
|---|---|---|
| GHOST HQ | Bureau du joueur, point de départ | Inbox, journal, progression, sauvegarde |
| Echo | Mentor | Messages scriptés, indices facultatifs, débriefing |
| Kivu Systems | Organisation cliente | Inventaire, fichiers, journaux, événements fictifs |
| Mira | Coordinatrice de mission | Mandats, périmètre, demandes de clarification prédéfinies |
| Sam | Administrateur de Kivu Systems | Informations techniques partielles, documents de référence |
Les noms sont provisoires. Les personnages ne sont pas omniscients. Leurs connaissances sont limitées à leur rôle et à leurs observations; les contradictions doivent correspondre aux faits modélisés. Aucun LLM obligatoire pour Genesis.

## 3. Arc de campagne (sans solutions)
Acte I : rejoindre GHOST et comprendre le mandat. Acte II : explorer l'organisation, confronter les informations et développer une méthode. Acte III : produire une investigation de synthèse et démontrer son autonomie.
| ID | Titre | Expérience recherchée | Preuves attendues (sans solution) |
|---|---|---|---|
| GEN-01 | First Contact | Curiosité, prise en main libre | Référence documentaire, note |
| GEN-02 | Network Atlas | Explorer et comprendre un système | Inventaire synthétique, constat |
| GEN-03 | Echoes in the Logs | Doute et reconstruction temporelle | Chronologie, références de journaux |
| GEN-04 | The Missing Permission | Comprendre les contraintes d'accès | Diagnostic et recommandation |
| GEN-05 | Silent Signal | Synthèse et résolution | Rapport et plan de rétablissement |
Les états exacts et critères de solution sont réservés aux scénarios de test et à l'évaluateur du moteur; ne pas les afficher dans les briefs ou journaux de développement destinés au joueur. Un dépôt privé ne constitue pas une protection anti-spoiler contre son propriétaire.

## 4. Systèmes de gameplay
- Mission board : états Locked, Available, Active, Completed; Replayable est une capacité dérivée de Completed, pas un état persistant supplémentaire. Une tentative de replay est une session distincte; le statut de réussite historique reste conservé. Un seul mandat actif dans Genesis. Une reprise conserve l'état. Une mission terminée peut être rejouée indépendamment sans dégrader la progression.
- Journal de preuves : références stables, provenance, horodatage fictif, note personnelle; distinguer observation et hypothèse. Les preuves ne sont pas générées à partir de texte libre non vérifiable.
- Dialogue : messages scriptés selon état et rôle; choix de demander clarification, consulter les documents ou continuer seul. Aucun faux choix bloquant une mission.
- Liberté : autoriser plusieurs chemins vers une preuve quand pertinent (terminal ou fichiers, chronologie ou recherche). Les objectifs obligatoires sont indépendants d'une séquence de clics imposée.
- Monde : horloge logique et événements déterministes; en pause, le temps de jeu ne progresse pas. Pas de minuteur punitif ni de simulation permanente hors application dans Genesis.
- Conséquences : messages de refus, incohérences documentées, retard fictif ou rapport incomplet; erreurs réversibles et aucune incidence externe. Le moteur contrôle les transitions.
- Progression : Recruit vers Analyst après campagne, score 50/30/20 et seuil 70 avec objectifs obligatoires (GDD). Crédits symboliques, pas de boutique requise.
- Difficulté : Guided, Standard, Expert, mêmes règles techniques et critères; Expert sans indices disponibles pendant la mission, débriefing après soumission. Si la soumission est insuffisante, le débriefing formatif ne révèle pas les réponses obligatoires manquantes et la mission reste active.
- Rejouabilité : réinitialisation vers état initial versionné, conservation du meilleur score sans cumul XP; variations procédurales réservées aux extensions.

## 5. Interface narrative
Le bureau est diégétique, avec inbox, terminal, fichiers, carte de réseau, journal, rapport et mission board. Le mandat affiche objectifs et périmètre avant acceptation. Les messages courts sont lisibles en anglais, aide française facultative. Les termes techniques ne sont pas traduits de manière incohérente. L'indicateur de simulation reste visible. Notifications silencieuses optionnelles, jamais de faux avertissements système hôte.

## 6. Extension du monde
Les profils d'époque sont des modules versionnés. En 2030, agents supervisés; en 2035, transition cryptographique; en 2040, systèmes autonomes; en 2050, hypothèses prospectives. Une bibliothèque distingue faits établis et spéculation. Plus tard : entreprises concurrentes fictives, contrats, réputation et économie de laboratoire, missions générées sous contraintes, personnages à état persistant. Pas de promesse de contenu futur dans Genesis.

## 7. Critères de validation
- Chaque mission offre un objectif compréhensible, un périmètre clair et un débriefing utile.
- Le joueur peut ignorer les indices, terminer et rejouer sans blocage.
- Au moins deux méthodes d'accès à une preuve pour GEN-01 ou GEN-03; vérifier la cohérence des résultats.
- Les messages et événements reflètent l'état réel du moteur et le rôle du personnage.
- Le rapport distingue observation et hypothèse; la progression ne dépend pas d'une action hors périmètre.
- Vérifier en playtest : compréhension, immersion, lisibilité, sentiment d'autonomie et envie de continuer. Recueillir l'avis du joueur sans inventer de mesures statistiques.
Dépendances : T02 GDD, T04 architecture, T05 format de scénario, T06 modèle de menace, T07 UI/UX. Aucun scénario complet implémenté à ce stade.
