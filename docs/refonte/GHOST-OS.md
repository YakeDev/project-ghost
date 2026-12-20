# GHOST OS · validation du bureau

Le démarrage et le choix du niveau mènent au bureau. Le bouton **Ouvrir l’alerte** affiche la file d’alertes d’OP-01. Utiliser **Prendre l’alerte** pour consulter le mandat. En mission, **Bureau** sauvegarde le point de reprise. Le dossier de la messagerie ou **Applications → Mode concentration** permet de reprendre la mission.

## Parcours de vérification

- Lancer `./scripts/run.ps1` avec Godot 4.8 .NET. Le script compile le client et importe les ressources.
- Vérifier les deux messages non lus et l’alerte sur une première garde. Masquer la notification et retrouver l’alerte en cliquant sur la cloche.
- Déplacer une fenêtre par son titre. Double-cliquer sur le titre pour l’agrandir puis la restaurer. Les boutons du panneau supérieur réduisent ou rappellent les fenêtres. **Applications → Ranger les fenêtres** rétablit leur position.
- Essayer **Alt + T** pour le terminal, **Alt + M** pour la messagerie et **Alt + A** pour les alertes. La commande `aide` liste les raccourcis simulés. Le terminal d’analyse des journaux se trouve dans la mission.
- Changer la taille du texte et le son, puis reprendre une mission. Terminer OP-01 et vérifier l’accès au tableau d’enquête, au labo et aux règles.
- Vérifier que les messages lus restent marqués pendant la session. Les lectures et les fenêtres ne modifient pas le format de sauvegarde du profil.

## Tests

Depuis le dossier du projet Godot, après import et compilation, avec l’exécutable Godot .NET disponible sous le nom `godot` :

```sh
godot --headless --script res://Station/Desktop/test_desktop.gd
godot --headless -- --station-selftest
godot -- --shot=desktop.png --scene=desktop
```

Le premier test contrôle la scène du bureau en isolation. Le deuxième vérifie aussi la navigation avec le client C#. La capture nécessite un affichage graphique. Les deux derniers modes utilisent un profil jetable.
