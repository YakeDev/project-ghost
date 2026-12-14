# GHOST-P00-T04 — Architecture technique et plan de prototype
2026-12-14 | Version 0.1 | Proposition à valider expérimentalement

## 1. Décision architecturale
Genesis est une application locale monolithique modulaire, hors ligne. Le moteur métier est une bibliothèque C# pure, indépendante du rendu et du système d'exploitation. Il contient l'état du monde simulé, les règles de transition, le terminal virtuel, les missions et l'évaluation. L'interface ne détient pas d'autorité sur l'état. Éviter un serveur ASP.NET Core, les conteneurs, la virtualisation et un LLM en dépendances de Genesis. Les besoins futurs justifieront leurs propres composants et validation.
Windows d'abord et Android ensuite; l'objectif mobile est une exécution autonome sans PC ni connexion. Le choix UI reste réversible grâce aux ports et adaptateurs.

## 2. Options et vérification documentaire
| Option | Avantages | Risques / décision |
|---|---|---|
| Godot .NET + C# | Rendu 2D, scènes, interface de jeu et animation | Premier candidat; export C# Android encore expérimental selon documentation officielle; prototype obligatoire |
| Godot GDScript | Intégration native au moteur et export mobile | Repli possible mais change le choix de langage du moteur ou impose une frontière d'intégration à évaluer; pas de duplication du moteur |
| .NET MAUI | Windows/Android, C#, UI adaptative | Alternative crédible pour jeu centré sur bureau et texte; évaluer animations, ergonomie fenêtres, saisie et packaging |
Sources vérifiées le 14 décembre 2026 :
- https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/
- https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_android.html
- https://learn.microsoft.com/dotnet/maui/what-is-maui
- https://learn.microsoft.com/en-us/dotnet/maui/get-started/installation/
Ne pas fixer version SDK/engine avant essai reproductible des versions compatibles et maintenues. Enregistrer versions, SDK Android, JDK et templates dans ADR après prototype. Aucune compilation réalisée dans cette mission documentaire.

## 3. Modules et dépendances
```text
src/
  Ghost.Core/              # état, identités, fichiers, réseau logique, règles
  Ghost.Application/       # actions, sessions, missions, orchestration
  Ghost.Content/           # lecture/validation de contenu synthétique
  Ghost.Persistence/       # stockage versionné derrière un port
  Ghost.Client/            # UI/adaptateur de rendu retenu après prototype
content/
  eras/2026/
  missions/genesis/
tests/
  Ghost.Core.Tests/
  Ghost.Application.Tests/
  Ghost.Content.Tests/
  Ghost.Persistence.Tests/
  Ghost.Integration.Tests/
docs/
prototypes/
```
Dépendances : Core ne dépend d'aucun module applicatif, UI, accès disque ou réseau. Application dépend de Core et déclare ports de persistance et contenu. Les adaptateurs implémentent ces ports; Client compose les composants. Aucune référence directe de Core vers Godot, MAUI, HTTP, processus système ou LLM.
Le dossier est une proposition de structure, non un scaffold créé.

## 4. Flux et contrat
UI -> action typée -> validation de session et périmètre -> application -> règles du Core -> résultat et événements -> état/projection -> UI. Le moteur est seul auteur des transitions. Commandes en liste explicite, paramètres bornés, aucun passage au shell hôte, aucune évaluation de code arbitraire. Les chemins du système de fichiers virtuel sont des identifiants logiques et ne se traduisent jamais en chemins hôte. Les adresses et services du monde sont des objets internes, jamais des destinations de sockets. Les actions non reconnues ou hors périmètre sont refusées sans effet de bord. T05 détaillera le modèle et ses invariants; T06 vérifiera les frontières.
Les erreurs exposées sont typées et traduisibles; l'UI n'interprète pas les chaînes comme instructions exécutables.

## 5. État, contenu et sauvegarde
État de session sérialisable : identifiant et version du scénario, profil, horloge logique, ressources fictives, preuves, événements et progression. Horloge et générateur pseudo-aléatoire injectables pour tests reproductibles. Contenu en JSON déclaratif versionné et validé (taille, types, références, transitions). Aucun script exécutable provenant des packs. Distinguer les contenus visibles des critères internes de réussite; pas de garantie anti-spoiler face au propriétaire du dépôt.
Pour Genesis, évaluer un fichier de sauvegarde JSON atomique (écriture temporaire, remplacement, sauvegarde précédente, reprise après corruption) dans le répertoire privé de l'application; SQLite est optionnel si besoins d'historique/requêtes le justifient. Aucun accès à des chemins arbitraires choisis via le terminal. Pas de synchronisation cloud. Prévoir migration de schéma explicite et testée.

## 6. Évolutivité et IA
Un catalogue d'époques associe contenu, règles et capacités versionnées (2026, 2030, 2035, 2040, 2050). Ne pas coder les futures époques dans le MVP; définir seulement l'extension de schéma. Les résultats futurs spéculatifs sont identifiés comme tels.
IA future derrière un port d'assistance narratif, réponses validées, accès en lecture à projections limitées et actions simulées explicitement autorisées. Pas d'autorité sur les scores ni d'exécution système. Laboratoires spécialisés futurs séparés du client, sans réseau public et avec validation indépendante des frontières; ils ne sont pas nécessaires à Genesis.

## 7. Prototype technique (spike, avant production)
S1 : bibliothèque Core minimale et tests déterministes, état de deux fichiers virtuels, actions pwd/ls/cat et refus d'une action inconnue.
S2 : fenêtre de bureau, terminal, inbox et panneau journal; intégrer le moteur, sauvegarder et reprendre une session hors ligne.
S3 : exporter Windows et Android, installer sur matériel cible, tester clavier physique/virtuel, focus, orientation et lisibilité. Tester démarrage sans connexion et sans permissions réseau nécessaires.
S4 : collecter logs de build, versions, taille des paquets, démarrage, mémoire, latence et résultats de reprise. Objectifs provisoires pour prototype : démarrage <= 5 s, réponse locale du terminal p95 <= 100 ms sur 100 actions déterministes, reprise valide après 10 cycles de fermeture/redémarrage; mesurer sur matériel cible et revoir seuils si nécessaire, pas de mesures prétendues.
S5 : comparer avec alternative MAUI si export, accessibilité ou stabilité Godot bloque. Formaliser ADR de choix ou de repli. La première tranche verticale GEN-01 vient après approbation et isolation.
Un seul développeur peut construire localement avant d'ajouter une CI; ne pas rendre le jeu dépendant des minutes GitHub Actions. Prévoir commandes reproductibles, tests automatisés et artefacts locaux; exclure clés de signature, fichiers générés et sauvegardes privées du dépôt.

## 8. Tests et gates
- Tests unitaires des règles et invariants, tests d'intégration des actions, validation de contenu, migrations et reprise.
- Test de confinement obligatoire : aucune entrée de terminal n'accède aux processus, fichiers hors répertoire de stockage prévu, ou réseau hôte; tester refus et absence d'effets.
- Tests de fidélité basés sur des comportements de référence autorisés, cas et pondération définis avant mesure. Cible 96 % sur périmètre évalué uniquement; époques futures évaluées par cohérence et plausibilité.
- Windows et Android : vérifier les artefacts sur appareils, et pas seulement la réussite d'un build. Les tests matériels Android restent une dépendance de son engagement, pas un blocage permanent du prototype Windows.
- G0 : revue T01–T08 et Technology Evolution, puis autorisation de fusion. G1 : validation du spike Windows et décision documentée concernant Android; si Android échoue, reporter son engagement sans bloquer la tranche Windows dont les critères sont satisfaits. G2 : vertical slice; G3 : campagne et polish; G4 : release par plateforme (T08). Aucune fusion sans validation.
## 9. Risques et décisions ouvertes
Godot C# mobile expérimental; consommation mémoire et ergonomie terminal mobile inconnues; moteur interne peut diverger des comportements de référence; formats d'extension peuvent devenir trop génériques. Limiter Genesis au GDD, maintenir frontières testables et reporter services externes. Le moteur C#, le rendu Godot prioritaire et JSON sont des choix proposés, non validés par compilation. Aucun calendrier de sortie avant prototype.
