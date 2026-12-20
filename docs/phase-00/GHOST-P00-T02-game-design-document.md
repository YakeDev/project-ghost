# GHOST-P00-T02 — Game Design Document (GDD)
Version 0.2 — 20 décembre 2026 — Révision après l'évolution du projet
Produit : PROJECT GHOST / Genesis 0.1.0

## 0. Révision du 20 décembre 2026 — état réel et décisions du créateur
Ce document décrivait l'intention de départ (cinq missions, bureau minimal). Le projet a évolué; les points ci-dessous priment sur le reste du document en cas de contradiction.

**Pourquoi ce jeu existe.** Le créateur le fait d'abord pour lui-même : un cadre privé pour apprendre et approfondir la cybersécurité en pratiquant. Il n'est pas conçu pour un public ni pour une publication; tout choix se juge à l'aune de cet usage personnel.

**Ce qui existe maintenant (au-delà du périmètre initial).**
- Huit opérations OP-01 à OP-08, à dominante défensive (détection, analyse de journaux, SIEM, règles de type Sigma, repères MITRE ATT&CK), avec choix moraux, certifications internes, Garde de nuit et Chasse.
- Un shell simulé étendu (chaînage, redirections, plus de 40 outils Unix), sur un système de fichiers virtuel.
- GHOST OS : un poste de travail simulé complet (micrologiciel, installation, connexion, verrouillage, bureau à fenêtres, intranet, bloc-notes, gestionnaire de tâches).
- Une application « Cours » (20 fiches de référence liées aux opérations, avec quiz et commandes à essayer dans le terminal).
- Un fil narratif (The Invisible War : Echo, MIRA, SAM, NULL) et des mondes générés à partir d'une graine, reproductibles.
- Un mentor en ligne facultatif (voir T06 §1).

**Décision 1 — le poste est assumé comme un vrai poste simulé.** La règle « ne pas prétendre être un vrai système d'exploitation » est abandonnée. GHOST OS imite un poste réel pour l'immersion. La frontière qui demeure : il reste une simulation fermée, sans lien avec l'hôte ni avec un réseau réel.

**Décision 2 — les cours sont de la documentation de référence dans le jeu, pas un LMS.** L'application « Cours » de GHOST OS est la bibliothèque de l'analyste : des fiches courtes (« auth.log et SSH », « Filtrer : grep, cut, sort »…), chacune rattachée aux opérations où elle sert (« utile pour OP-01, OP-05 »), avec quiz et commandes à essayer dans le terminal. Elle existe pour que le créateur approfondisse les notions de cybersécurité rencontrées en jouant. La règle « ne pas transformer le jeu en LMS » reste valable : le jeu est conduit par les opérations, pas par un parcours de formation; aucune gestion d'utilisateurs, aucun suivi externe, aucune progression imposée par les cours.

**Langue.** Le texte du jeu est en français (la §7 initiale prévoyait l'anglais avec aide française); identifiants et commandes restent inchangés.

**Hors périmètre inchangé.** Pas de multijoueur, de compte distant, d'accès au shell hôte ni de réseau réel. Les sections 5 et 7 ci-dessous décrivent la version initiale; la campagne en vigueur est celle des huit opérations.

## 1. Vision et public
Jeu solo privé, hors ligne par défaut, où le joueur incarne un opérateur de cybersécurité indépendant dans un univers fictif. La promesse : le plaisir d'explorer, de raisonner et de comprendre des systèmes qui répondent de façon cohérente. Le joueur progresse par la compétence, pas par des pouvoirs magiques. Windows en premier; Android après validation du prototype et de l'ergonomie tactile.
Piliers : fidélité technique (cible 96 % sur périmètre testé), liberté d'approche, conséquences intelligibles, immersion narrative, évolution technologique 2026–2050. Les futurs sont prospectifs, et Genesis couvre 2026 uniquement. Voir technology-evolution.md.

## 2. Fantaisie de jeu et cadre narratif
Le joueur rejoint GHOST, un réseau fictif d'experts mandatés pour des investigations et audits autorisés. Son bureau virtuel est son quartier général. Genesis présente une entreprise fictive, Kivu Systems (nom provisoire), et un mentor nommé Echo. Aucun acteur, domaine, identifiant ou dossier réel n'est nécessaire.
Le récit se déploie par messages, documents, tickets et événements; éviter les longues cinématiques. Les décisions changent les preuves disponibles, le rapport et la réputation. Les enjeux de sécurité restent dans le monde simulé.

## 3. Boucle de jeu
1. Consulter l'inbox et accepter un mandat; objectifs, limites et critères connus.
2. Examiner les ressources virtuelles autorisées, recueillir des indices et formuler une hypothèse.
3. Interagir via le terminal simulé, les fichiers, la carte logique et les journaux.
4. Organiser les preuves; vérifier les hypothèses et proposer une réponse.
5. Soumettre un rapport structuré; le moteur vérifie les objectifs, la cohérence et le respect du périmètre.
6. Débriefing, progression, sauvegarde et prochaine mission.
Une mission peut être rejouée; les indices ne sont pas obligatoires. Pas de compte à rebours par défaut. Pause et reprise locales.

## 4. Systèmes de jeu
| Système | Genesis | Extensions |
|---|---|---|
| Bureau | Fenêtres, terminal, inbox, fichiers, journal, carte logique | Personnalisation, multitâche avancé |
| Terminal | Sous-ensemble pwd, ls, cd, cat, grep, help; erreurs et permissions cohérentes | Autres commandes après tests de fidélité |
| Monde | Une organisation, état déterministe, événements prédéfinis | Organisations et événements procéduraux |
| Missions | Cinq scénarios scénarisés, validation par règles | Campagnes, CTF isolés, génération sous contraintes |
| Progression | XP, rang, historique, compétences vérifiées | Spécialisations et certifications fictives |
| Économie | Crédits symboliques gagnés, sans dépense nécessaire | Matériel virtuel et budget de laboratoire |
| IA | Echo scripté (règles hors ligne); mentor en ligne facultatif, désactivé par défaut (T06 §1); aucune dépendance obligatoire à un LLM | Agents locaux à permissions minimales |
| Époques | 2026 | 2030, 2035, 2040, 2050 |
Le moteur, pas l'IA, détermine l'état et les résultats. Le terminal ne transmet jamais les entrées au shell hôte; aucune connexion arbitraire ni accès à des données réelles.

## 5. Campagne Genesis — cinq missions
Les titres, personnages, scores et durées sont des hypothèses de conception. Les solutions et données précises seront séparées des briefs visibles pour préserver le plaisir de découverte.
| ID / titre | Mandat et actions dans le monde virtuel | Réussite vérifiée |
|---|---|---|
| GEN-01 First Contact | Prise en main; retrouver un document de mission, identifier les ressources disponibles, enregistrer une note | Document correct, note référencée et objectif soumis |
| GEN-02 Network Atlas | Examiner la carte et l'inventaire synthétique d'une organisation; associer les services à leurs rôles | Inventaire exact et incohérence documentée |
| GEN-03 Echoes in the Logs | Lire des journaux synthétiques et reconstruire une chronologie; distinguer événement normal et anomalie | Chronologie et références exactes, hypothèse justifiée |
| GEN-04 The Missing Permission | Diagnostiquer un problème de droits sur des fichiers fictifs; proposer une correction minimale | Cause identifiée et proposition conforme aux droits attendus |
| GEN-05 Silent Signal | Relier les preuves précédentes pour diagnostiquer un incident fictif et recommander le rétablissement d'un service simulé | Cause étayée, plan cohérent, rapport complet |
Chaque mission contient briefing, état initial, ressources accessibles, objectifs vérifiables, indices progressifs, événements, conditions de fin, débriefing et cas de tests. Prévoir au moins deux parcours d'investigation lorsque le scénario le permet, sans exiger une séquence de commandes unique.

## 5 bis. Campagne en vigueur (révision du 20 décembre 2026)
Les huit opérations suivantes remplacent les cinq missions GEN-01 à GEN-05 comme campagne jouable. Chacune se déroule chez un client fictif, sur des journaux générés à partir d'une graine; les réponses se prouvent avec le terminal (`submit <id> <réponse>`), et un détail anormal caché dans chaque dossier alimente le mystère de NULL (tableau d'enquête).
| ID / titre | Client fictif | Pratique visée |
|---|---|---|
| OP-01 Night Shift | Kivu Systems | Force brute SSH sur `kivu-gw` : lire `auth.log`, trouver l'adresse, le compte compromis, la première connexion réussie |
| OP-02 Hameçon | Lumen Santé | En-têtes d'e-mail, domaine sosie, mesure d'une campagne, clic (GET) contre mot de passe envoyé (POST) |
| OP-03 Vitrine | Baobab Market | Journal Apache : balayage, rafale de 404, agent d'outil, réponse 200 qui compte |
| OP-04 Pont | Ndovu Logistique | Connexion VPN anormale (pays, heure, sans MFA), suivi d'une session jusqu'au serveur de fichiers |
| OP-05 Racine | Kasai Énergie | Arbre de processus (EDR), shell root et règle sudo trop large, compte créé pour revenir |
| OP-06 Domaine | Tanganyika Port | Événements Windows (4624, 4672, 7045, 4769), NTLM dans un domaine Kerberos, propagation |
| OP-07 Fuite | Mwangaza Média | Journal de proxy : gros envois légitimes contre exfiltration par morceaux, impact humain |
| OP-08 Examen | Kivu Systems | Relier hameçonnage, VPN, propagation et fuite sur quatre journaux, sans tutoriel |
S'y ajoutent des choix moraux et leurs conséquences à chaque opération, la Garde de nuit et la Chasse (modes défensifs sans fin), des règles de détection de type Sigma, un laboratoire libre qui rejoue les dossiers clos, et des certifications internes. Détail : docs/refonte (R3 à R5e).

## 6. Progression, difficulté et évaluation
Trois modes : Guided (indices facultatifs explicites), Standard (indices sur demande), Expert (aucun indice disponible pendant la mission; débriefing après soumission). Même état et critères techniques pour les trois. Le mode Expert ne modifie pas les règles de sécurité. Aucune pénalité de temps ni classement en ligne.
Barème provisoire par mission : objectifs 50, qualité des preuves 30, rapport 20. Seuil de réussite 70/100 ET tous objectifs obligatoires satisfaits. Une tentative hors périmètre est refusée et journalisée sans modifier ressources ni score; une fuite effective d'isolation bloque la livraison, indépendamment des points. Une soumission insuffisante conserve la mission active, ne donne ni XP ni déblocage et permet une nouvelle tentative ou un reset; un débriefing formatif ne révèle pas les réponses obligatoires encore manquantes. Éviter le double comptage, fournir la justification du score. XP = score validé au premier succès; rejouer améliore le meilleur score sans farm d'XP. Rang Recruit au départ, Analyst après la campagne; spécialisations ultérieures. Les erreurs ordinaires permettent une reprise, sans sanction irréversible; les entrées hors périmètre sont refusées et journalisées dans la simulation.
Rapport : constat, preuves référencées, hypothèse, niveau de confiance, recommandation. Les critères déterministes portent sur champs et références, pas sur l'éloquence d'un texte.

## 7. UX et direction artistique provisoire
Interface principale en anglais avec aide française optionnelle, vocabulaire technique authentique, contraste lisible, hiérarchie claire, raccourcis clavier, zoom de texte. Direction Quiet Intelligence pour le bureau et Ghost Terminal pour le terminal, conformément à T07 §10 approuvé; thèmes secondaires à prototyper, police monospace finale à tester. Pas d'effet visuel qui gêne la lecture. Le poste GHOST OS est assumé comme un poste simulé complet (révision §0, décision 1); il ne donne jamais accès à l'hôte. Indicateur permanent de contexte simulé, périmètre et état de mission. Windows : fenêtres adaptatives et clavier/souris. Android : panneaux empilables, clavier virtuel, navigation tactile; pas de simple réduction du bureau Windows. Tests sur téléphone et tablette. Aucun mockup final dans ce GDD.

## 8. Persistance et contenu
Sauvegarde locale versionnée : profil, mission active, état du monde, événements, preuves, progression et paramètres. Sauvegarde automatique après changement significatif, validation du format, reprise et reset par mission. Pas de stockage de secrets réels; contenu synthétique. Une graine et une version de scénario rendent les tests reproductibles. Séparer état du monde, contenu narratif, règles du moteur et interface; format de scénario à spécifier en P00-T05.

## 9. Hors périmètre Genesis
Pas de multijoueur, cloud obligatoire, Internet réel, accès au shell hôte, économie complexe, génération procédurale obligatoire, LLM nécessaire, époque 2050 jouable, ni véritable laboratoire réseau actif. Les futurs laboratoires isolés nécessitent leur propre modèle de menace et validation indépendante avant intégration.

## 10. Acceptation et gates
- Les cinq missions peuvent être lancées, terminées et rejouées hors ligne; critères et preuves testables.
- Reprise après fermeture sans perte des données sauvegardées; reset reproductible.
- Les commandes prévues sont comparées à des comportements de référence autorisés; résultats documentés. Le 96 % est une cible sur le périmètre approuvé avant les tests, pas un score acquis.
- Aucun accès arbitraire au shell, au réseau ou aux fichiers hôte depuis le monde virtuel; test d'isolation bloquant.
- Interface utilisable sur Windows cible, clavier, contraste, zoom; Android fait l'objet d'un prototype distinct avant engagement.
- Tests de plaisir de jeu : comprendre le mandat, trouver plusieurs démarches lorsque possible, comprendre le débriefing, vouloir continuer. Recueillir le retour du joueur; pas de seuil statistique inventé pour un joueur unique.
Gate GDD : revue du périmètre, cohérence des missions et des critères. Gate technique : prototype de bureau, terminal simulé, état persistant et export cible avant code de production. Puis vertical slice de GEN-01, avant production des quatre autres missions. Pas d'estimation de livraison avant prototype.

## 11. Questions et décisions à confirmer
Noms GHOST/Echo/Kivu Systems et titres des missions; barème et rangs; apparence; technologie de rendu et stockage; support Android autonome exact. Ne pas bloquer la préparation de P00-T03 pour ces décisions réversibles. Le choix de Godot/C# reste provisoire, à comparer à des alternatives dans P00-T04.
