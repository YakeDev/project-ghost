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

## Corrections de lisibilité et de guidage

- **Lisibilité** : un voile sombre couvre le fond d'écran, renforcé à gauche derrière les icônes et en bas derrière le bandeau. Chaque icône du bureau a une plaque sombre et un libellé en gras avec contour : « Enquête » reste lisible sur la mine.
- **Icônes cohérentes** : toutes les applications utilisent le même style au trait (épaisseur 1,8, une couleur par application, un léger remplissage de cette couleur). Le dossier jaune et l'enveloppe pleine ont disparu.
- **Prochaine étape** : un bandeau toujours visible en bas de l'écran, au-dessus de toutes les fenêtres, dit quoi faire maintenant. En mission, il reprend la question en cours (« OP-01 · question 2 : … »). Son bouton mène au même endroit que l'alerte. Les fenêtres ne passent jamais dessous.
- **Indicateurs vivants** : à droite, trois cartes façon eDEX-UI : Réseau (trafic entrant et sortant de kivu-gw, avec des vagues de tentatives SSH tant que l'alerte est ouverte), Activité (processeur, mémoire, disque du poste) et Carte des alertes (le site en alerte pulse). Toutes les valeurs sont simulées : rien ne lit la machine ni le réseau réels. Avec « Réduire les animations », rien ne pulse et les valeurs changent lentement. Les cartes se masquent sous 1100 px de large.
- `test_desktop.gd` vérifie aussi que le bandeau reste visible au-dessus des fenêtres, mène à la bonne route, et que les indicateurs restent à l'écran.

![GHOST OS 1366 × 768](captures/ghost-os-1366.png)
![GHOST OS 1920 × 1080](captures/ghost-os-1920.png)

## Intégration avec la pile R5 (huit missions)

- Le bureau suit le chapitre : la station lui transmet la mission en cours, sinon la suivante à débloquer, sinon la dernière réussie (code, titre, client, machine, gravité, alerte).
- Notification, messagerie, dossiers, terminal, carte des alertes et bandeau « Prochaine étape » affichent cette mission (ex. « Ouvre l'alerte OP-04 · Ndovu Logistique… »). En mission, le bandeau reprend la question en cours de la mission active.
- « Ouvrir l'alerte » lance la prochaine mission du catalogue, plus seulement OP-01. Quand tout est traité, le bureau renvoie vers les missions, la Garde de nuit et la Chasse.
- Le journal interactif de Néo reste réservé à OP-01 (il lit le journal SSH) ; les autres missions gardent le terminal et leur propre graphique d'activité, titré par mission.
- Le selftest vérifie qu'après OP-01 à OP-03 le bureau annonce OP-04 et que le bandeau le nomme.

![Bureau après OP-03](captures/ghost-os-op04-1366.png)
