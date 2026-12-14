# GHOST-P01-T01 / T02 — Spike initial
Statut : code de prototype soumis pour revue; compilation et exécution non vérifiées.
Gate G0 approuvé explicitement le 14 décembre 2026; PR #1 fusionnée (f1bf383306d8292115d76a9b3b064bfd76cecda3).

## T01 — Environnement et solution
Choix provisoire : SDK .NET 10, solution XML Ghost.slnx, bibliothèque C# pure, adaptateur console et banc de vérification exécutable sans packages NuGet tiers. Cela ne fixe pas encore la cible Godot/Android. La compatibilité avec le moteur graphique sera évaluée à P01-T03/T04. Le SDK n'est pas installé dans l'environnement de travail de cette session; la version réellement installée sur le PC du joueur reste à relever.
Depuis la racine du dépôt, dans PowerShell :
```powershell
dotnet --info
dotnet build Ghost.slnx
dotnet run --project tests/Ghost.Core.Checks --no-build
dotnet run --project prototypes/Ghost.Console --no-build
```
Le banc de tests est un programme console, non un projet xUnit : dotnet test n'est pas la commande appropriée. Les commandes nécessitent le SDK .NET 10 compatible. Aucune CI n'est déclenchée par ce changement.

## T02 — Terminal
Version 0.0.1 : interprétation interne de pwd, ls, cat et help; sortie typée, deux fichiers synthétiques lisibles et un refus de permission fictif. Répertoire courant fixe /home/operator; exit est géré uniquement par l'adaptateur console. Aucune commande arbitraire, aucun réseau, aucun accès aux fichiers hôte depuis le moteur. Le chemin n'est jamais passé à une API physique. Entrées bornées à 256 caractères, caractères de contrôle refusés, syntaxe simple sans guillemets ni options. Un répertoire fixe et des fixtures immuables suffisent au spike; cd, grep, arbre générique, permissions complètes, persistance et missions sont hors de cette tranche.
22 vérifications écrites, chacune teste aussi la répétabilité : résultats positifs, refus, entrées invalides, chemins hors arbre et état après refus. Exécution non effectuée; l'analyse statique du code est insuffisante pour attester l'isolation runtime. Les cas ne constituent pas une mesure de fidélité à 96 %.
 
## Vérification et suite
Relever les versions, exécuter le build et les 22 vérifications, conserver les sorties et corriger les défauts. Vérifier manuellement les commandes et observer l'absence de processus et trafic initiés par les actions du joueur dans un environnement contrôlé (ISO-01 à ISO-06 et ISO-09 selon capacités disponibles). Les tests de packs, persistance et rendu sont reportés aux capacités correspondantes, pas considérés réussis. P01-T03/T04 : prototype de rendu et persistance, tests d'export Windows et Android. Aucune interface graphique, campagne ou APK à ce stade. Ne pas fusionner cette PR avant revue et validation.
