# project-ghost
An immersive, AI-powered cybersecurity simulation game and personal cyber range designed for realistic, progressive and hands-on cybersecurity training.

## Lancer le jeu sous Windows

Depuis le dossier du projet, avec le SDK .NET 10 et Godot 4.8 stable .NET décompressé, exécuter dans PowerShell :

```powershell
.\scripts\run.ps1
```

Au premier lancement, sélectionner `Godot_v4.8-stable_mono_win64_console.exe` dans le dossier de Godot. Le lanceur vérifie la version et mémorise le chemin dans `%LOCALAPPDATA%\GHOST\godot-4.8.txt`. Pour choisir un autre dossier, utiliser `.\scripts\run.ps1 -SelectGodot`.

Les configurations existantes restent prioritaires. Le paramètre `-Godot` permet de fournir directement le chemin, et la variable `GHOST_GODOT` reste disponible pour les scripts non interactifs et les installations personnalisées.
