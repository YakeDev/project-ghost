# GHOST-P01-T05/T06 — Revue technique et Gate G1
2026-12-14 | Décision : NO-GO temporaire, preuves d'exécution manquantes.
PR #2, branche feat/p01-terminal-spike.

## T05 — Revue et correctifs
- Godot 4.8 stable (.NET 10) reste le candidat prioritaire, confirmé documentairement par les sources officielles. Android C# demeure expérimental; MAUI reste une alternative à évaluer si le spike échoue. Pas d'ADR définitif sans mesure.
- La récupération d'une sauvegarde entièrement invalide exige désormais un clic explicite sur Save session avant remplacement; l'autosauvegarde ne la remplace plus.
- La copie de sauvegarde précédente est préparée dans un fichier temporaire avant remplacement. L'atomicité et la résistance à l'interruption restent à prouver sur les plateformes cibles. Le prototype reste conçu pour une seule instance; accès concurrents non validés.
- Le stockage reçoit un chemin de confiance fourni par l'adaptateur (user://ghost-spike-v1.json), jamais un chemin du terminal. Le code de stockage est compilé également dans le banc de tests indépendant de Godot.
- Historique des commandes réussies accessible par Haut/Bas, restauration du brouillon en fin d'historique; branchement des événements du journal après initialisation de ses contrôles.
- Dix vérifications de stockage ajoutées aux 22 du terminal : session neuve, round trip, sauvegarde précédente, version invalide, commande non reconnue, récupération, conservation de la copie valide, confirmation requise, taille fichier et taille note. Les fixtures de test sont synthétiques et isolées dans un répertoire temporaire dédié.
- Les tests de stockage ne prouvent pas le comportement du bouton de confirmation ni le rendu UI; ces vérifications restent manuelles ou à automatiser dans le client.
- Revue statique seulement : catalogue interne fermé, pas d'API réseau/processus/chemin physique dans le terminal. Pas de preuve runtime de confinement.
Sources revérifiées : https://godotengine.org/download/archive/4.8-stable/ ; https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html ; https://docs.godotengine.org/en/4.8/tutorials/export/exporting_for_android.html

## T06 — Conditions du Gate G1
| Contrôle | État |
|---|---|
| Build Core et banc de vérification | Non exécuté localement : aucun SDK .NET disponible |
| 32 vérifications écrites | Résultats non acquis |
| Build graphique Godot | Non vérifié |
| Exécution graphique Windows | Non vérifiée |
| Reprise et récupération sur appareils | Non vérifiées |
| Export Windows / Android | Non vérifié; aucun artefact attesté |
| Compatibilité et ergonomie Android | Non vérifiées; report autorisé selon G0 si Windows validé |
| Tests ISO applicables et mesures de performance | Non exécutés |
L'environnement de revue ne contient ni dotnet, ni Godot, ni PowerShell. La résolution DNS vers dot.net échoue; installation du SDK non réalisable ici. La validation locale Windows reste possible avec les commandes du script verify-spike.ps1. Une CI courte peut contrôler le build Core, les 32 checks et le build C# du client; elle ne remplace pas l'exécution Godot ni les observations de sécurité. Pas de tests d'exploitation sur des systèmes externes.
Verdict : poursuivre les corrections et obtenir les preuves manquantes; ne pas fusionner PR #2 ni déclarer G1 validé. Les cinq missions de Genesis, les trois thèmes définitifs et la fidélité cible 96 % ne sont pas livrés par ce spike.
