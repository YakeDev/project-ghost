# GHOST-P02-T06 — Prototype interactif et revue UX
2026-12-14 | Version 0.1 | Prototype de conception codé, validation utilisateur en attente.

## Parcours et interactions
Menu -> mission -> acceptation -> workspace -> exploration via terminal ou fichiers -> journal -> rapport -> débrief. Les écrans sont navigables via rail ou menu compact. Le terminal traite exclusivement pwd, ls, cat et help sur deux fixtures synthétiques; aucun shell hôte, système de fichiers physique ou réseau. L'historique est borné et les refus ne reproduisent pas l'entrée. Le journal rattache une observation à une référence; modifier la note invalide l'attachement jusqu'à confirmation. La soumission incomplète reste active, sans XP. Replay conserve le meilleur score et le XP historique. Reset exige confirmation. Thème et taille du texte sont modifiables en mémoire.
Le modèle est indépendant du DOM; l'évaluation 50/30/20 est illustrative (présence des éléments et référence consultée), non une validation sémantique de la compétence ni la solution finale GEN-01. Les catégories de difficulté sont visibles, mais leur guidage distinct n'est pas encore implémenté. Pas de persistance : recharger la page réinitialise le prototype. La récupération réelle, le graphe dynamique, les événements détaillés, les filtres et les fonctionnalités avancées restent à implémenter dans le jeu. Aucun score de fidélité à 96 % mesuré.

## Vérification
Douze assertions du modèle JavaScript exécutées dans l'environnement de développement de cette session : 12/12 réussies (inventaire 13 surfaces, refus commande inconnue, refus chemin hôte, longueur bornée, pwd, soumission avant acceptation, échec conservant mission, consultation, réussite, XP replay, reset sans confirmation, reset confirmé). Elles sont reproductibles avec node design/prototype/checks.cjs. Le fichier de test a été ajouté après l'exécution des assertions équivalentes; son exécution Node et le navigateur ne sont pas attestés. Les vérifications ne concernent ni le moteur .NET, ni le confinement d'un exécutable, ni l'accessibilité réelle.

## Revue de conception
Points à valider : lisibilité 360x800 / 800x1280 / 1440x900, clavier logiciel, focus et historique, navigation au retour, textes longs, zoom, compréhension du mandat et feedback. La conception peut être proposée à la revue en bloc avec les six livrables P02; pas de fusion automatique. Le gate G1 reste bloqué par compilation, tests, exécution Windows et preuve d'isolation. La production UI Godot et le vertical slice complet attendent ce gate. P02 UX n'est pas un certificat de qualité finale.

## Organisation
Le propriétaire délègue les décisions courantes et souhaite des revues groupées plutôt que des validations à chaque tâche. Conserver les choix réversibles documentés; poursuivre les travaux indépendants sans exiger une validation intermédiaire de chaque détail. Les tests réels, frontières de sécurité et approbations de fusion/release restent distincts des choix de conception.
