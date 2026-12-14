# GHOST-P01-T03/T04 — Bureau graphique et export du spike
Date : 2026-12-14 | Statut : T03 code soumis, T04 préparation uniquement. Aucun build ni export vérifié.
PR #2, branche feat/p01-terminal-spike.

## Choix expérimental
Godot 4.8 stable .NET (SDK 4.8.0) avec .NET 10, moteur graphique GL Compatibility. La version stable est datée du 10 décembre 2026; le SDK correspondant est publié. L'export Android C# reste expérimental; ne pas traiter ce choix comme ADR définitif. Aucun SDK .NET ni Godot installé dans l'environnement de cette session; ANDROID_HOME non défini. Inventaire de la machine cible à effectuer.
Sources : https://godotengine.org/download/archive/4.8-stable/ ; https://www.nuget.org/packages/Godot.NET.Sdk/4.8.0 ; https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html ; https://docs.godotengine.org/en/4.8/tutorials/export/exporting_for_android.html

## T03 — Périmètre du bureau
Projet Godot séparé de Ghost.slnx pour conserver le build Core sans dépendances Godot. Trois onglets : Terminal, Inbox (message fictif Echo) et Journal. Couleurs Quiet Intelligence/Ghost Terminal, préférence de police système JetBrains Mono puis IBM Plex Mono et fallbacks; aucune police embarquée à ce stade. Terminal relié au même VirtualTerminal C#, pas de shell ou réseau réel. Affichage texte sans BBCode; commandes réussies conservées dans un historique borné, refus non persistés. La mission finale GEN-01 n'est pas implémentée. Pas de thèmes secondaires, design final ou navigation tactile certifiée.
Session locale : version 1, jusqu'à 80 commandes reconnues et note jusqu'à 4096 caractères. Le fichier fixe user://ghost-spike-v1.json est séparé du monde simulé. Lecture bornée à 64 Kio, validation des commandes avant relecture, sauvegarde temporaire et remplacement sur le même répertoire; précédente sauvegarde valide conservée lorsque possible. Si primaire invalide, essayer la précédente; sinon session neuve. La robustesse réelle de l'écriture/renommage et du repli doit être vérifiée sur chaque plateforme. Sauvegarde automatique après commande valide, bouton explicite pour le journal; les notes non sauvegardées peuvent être perdues à la fermeture. Pas de données réelles dans le journal. Le spike ne fournit pas une sauvegarde complète du futur monde ni de chiffrement.
 
## T04 — Procédure reproductible (Windows)
Installer SDK .NET 10 x64 et Godot 4.8 stable .NET avec ses templates d'export correspondants. Pour Android : configurer SDK/JDK selon documentation 4.8 (assistant Setup Android Build ou installation manuelle), debug keystore local, ARM64; garder les secrets hors Git. Les profils Windows et Android sont des points de départ à valider dans l'éditeur; aucun export_path absolu ni secret.
Depuis le dépôt sur feat/p01-terminal-spike :
```powershell
dotnet --info
.\scripts\verify-spike.ps1
.\scripts\verify-spike.ps1 -Godot "C:\Tools\Godot\Godot_v4.8-stable_mono_win64_console.exe"
# Après installation des templates et validation des presets dans l'éditeur :
.\scripts\verify-spike.ps1 -Godot "C:\Tools\Godot\Godot_v4.8-stable_mono_win64_console.exe" -ExportWindows -ExportAndroid
```
Adapter le chemin à l'exécutable console installé. Si version/preset diffère, consigner et revoir, ne pas masquer l'erreur. Dans Godot : importer prototypes/Ghost.Desktop/project.godot; lancer F6/F5 (F5 pour scène principale); Project > Export pour vérifier les presets. L'export Android debug nécessite la configuration Android propre à l'installation. Pas de signature de distribution.
Résultats attendus sous artifacts/spike/windows et artifacts/spike/android. Conserver ensemble tous les fichiers du paquet Windows. Un code retour zéro n'atteste pas l'absence d'erreurs Godot; inspecter logs. Ne pas publier les artefacts avant revue.

## Matrice de vérification (tout NON EXÉCUTÉ)
| ID | Cas | Résultat attendu |
|---|---|---|
| B01 | Build solution et 22 checks Core | Succès réel, code retour 0 |
| B02 | Build projet Godot + lancement headless | Aucune erreur de script, chargement de scène |
| U01 | Démarrage UI, trois onglets, Run et Enter | Affichage, focus et réponses attendus |
| U02 | 80+ commandes et refus | Historique borné, refus sans persistance |
| S01 | Note + commandes, Save, fermer puis rouvrir | Reprise des données valides |
| S02 | Corruption primaire sur fixture de test | Repli sur précédente ou session neuve avec message |
| S03 | JSON inconnu, excessif ou commande rejetée | Rejet sûr sans état partiel |
| S04 | Note trop longue et erreur d'écriture | Avertissement, pas de faux succès |
| W01 | Export Windows, démarrer hors ligne | Bureau opérationnel, package complet |
| A01 | Export debug APK, installation ARM64 | Démarrage réel sans réseau |
| A02 | Téléphone/tablette, clavier, rotation et reprise | Saisie et navigation utilisables; noter tout débordement |
| I01 | Observer trafic/processus liés aux commandes | Aucun effet externe; ISO T06 applicables |
| P01 | Démarrage, mémoire, p95 terminal, 10 reprises | Mesures sur appareils selon T04 préproduction |
Aucune mesure de fidélité, conformité ISO, validation Android ou certification visuelle. Le test headless n'est pas une validation visuelle. Renseigner version SDK, OS, appareil, logs, résultat et écarts. T05/T06 nécessitent ces preuves et un choix de rendu documenté.
