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

## Comme un vrai PC

Branche `claude/ghost-os-pc`, sur la pile R5 (#33). Les sauvegardes existantes restent valides : un profil déjà embarqué saute l'installation, les nouveaux champs (indicatif, notes, version du système, succès) prennent une valeur par défaut, et le poste rattrape ses mises à jour au premier passage sur le bureau.

**Démarrage.** Premier lancement : micrologiciel (mémoire, disque, TPM), puis installation de GHOST/OS en six étapes : langue, clavier, disque virtuel chiffré, compte opérateur (l'indicatif nomme le poste : `poste-kera-7`), niveau d'aide, copie des fichiers pendant que la transmission d'Echo s'affiche. « Redémarrer maintenant » lance le journal de démarrage, puis l'écran de connexion. Les lancements suivants : micrologiciel court, journal, connexion. Une touche accélère tout.

**Session.** Le menu sous l'indicatif (en haut à droite) propose Réglages, Verrouiller, Redémarrer, Éteindre. Le poste se verrouille après 10 minutes sans action ; la mission en cours est sauvegardée d'abord. Éteindre enregistre puis quitte : il n'y a pas de bouton Sauvegarder.

**Fenêtres.** Missions et applications s'ouvrent dans des fenêtres du bureau. Bords et coins redimensionnent, double-clic sur le titre agrandit, glisser contre le bord gauche, droit ou haut ancre la fenêtre (Super + flèches au clavier). Alt + Tab passe d'une fenêtre à l'autre. La barre des tâches défile quand beaucoup de fenêtres sont ouvertes.

**Terminal.** Le terminal du bureau est un vrai shell simulé sur le poste de l'opérateur : `;`, `&&`, `||`, `>`, `>>`, `<`, `2>/dev/null`, `$HOME`, `~`, jokers, `!!`, plus de 40 outils (grep -r/-w/-o/-A/-B/-C, awk, sed, sort -k, uniq -c, tr, cut, column, tee, sha256sum, base64…), `man`, `which`, suggestions sur faute de frappe. Le dossier personnel et `/tmp` sont inscriptibles, les preuves restent en lecture seule. `journalctl` (-n, -u, -p, -g, -r), `ps aux`, `top`, `kill`, `ghostfetch`. Raccourcis : Tab, ↑/↓, Ctrl+A/E/U/K/W/L/C. `TerminalTests` vérifie qu'au moins 85 % d'un corpus de commandes d'analyste fonctionne.

**Outils.** Applications → Bloc-notes (enregistré dans le profil), Tâches (processus du poste ; « Tous les processus » révèle un zombie qui n'aurait pas dû exister), Intranet (actualités, procédures, équipe, fiche de menace NULL, référentiel ATT&CK qui s'enrichit à chaque dossier clos, succès). Le navigateur n'ouvre que l'intranet.

**Progression du poste.** Les dossiers clos installent des mises à jour (4.3 « Atelier » après OP-01, 4.4 après trois dossiers, 4.5 après cinq, 5.0 à la fin) qui apportent des ambiances de bureau (Aube, Néon, Polaire) choisies dans les Réglages. Dix succès, dont trois secrets cachés sur le poste lui-même, arrivent en notifications.

Vérification : `dotnet test` (665 tests), `test_desktop.gd` (ancrage, Alt+Tab, notifications, outils), selftest (installation complète, verrouillage, terminal du bureau, raccourcis du shell). Captures : scènes `install-0` à `install-5`, `login`, `lock`, `desktop-terminal`, `desktop-outils`.

![Installation · compte](captures/pc-install-3-1366.png)
![Installation · copie](captures/pc-install-5-1366.png)
![Connexion](captures/pc-login-1366.png)
![Terminal du poste](captures/pc-desktop-terminal-1920.png)
![Outils](captures/pc-desktop-outils-1366.png)

## Outils d'enquête et dernière garde

Branche `claude/ghost-os-investigation`, sur #37.

- **Fichiers** devient un explorateur de preuves : arborescence du dossier en cours (sinon du dernier dossier clos), contenu en lecture seule, et « Vers le bloc-notes » copie les lignes choisies avec leur fichier.
- **SIEM** : chaque ligne de journal devient un événement (formats syslog, Apache, Windows). Requête `process:sshd Failed -user:root`, `ip:203.0.113.*`, `status:404` ; chronologie par heure, sources et comptes principaux.
- **Réseau** : capture reconstituée à partir des journaux (une ligne = le paquet qui l'a provoquée). Filtres `ip.addr==`, `ip.src==`, `ip.dst==`, `tcp.port==`, `proto==`, `!=`, `&&` ; tableau des conversations. Analyse seulement.
- **Chat d'équipe** : à chaque étape d'une mission ouverte en fenêtre, les messages d'Echo, Mira et Sam arrivent en notifications.
- **Dernière garde** : quand les huit dossiers sont clos, NULL installe une fausse extension SIEM sur le poste du joueur. Alerte critique, bandeau vers le Terminal. Le joueur prouve trois faits avec `ps aux`, `journalctl`, `grep -r` (`signaler <n°> <réponse>`, `indice <n°>`), met la persistance en quarantaine, puis arrête le processus (dans cet ordre : un service `Restart=always` le relance sinon). Côté défense uniquement : on ne contacte ni n'attaque l'intrus. La progression est sauvegardée ; succès « Dernière garde ».

Vérification : 672 tests (`EvidenceTests`, `NullFinaleTests`), selftest (fenêtres d'enquête, final de bout en bout), `test_desktop.gd`. Captures : scènes `desktop-siem`, `desktop-reseau`, `desktop-preuves`, `desktop-final`.

![SIEM](captures/pc-desktop-siem-1366.png)
![Réseau](captures/pc-desktop-reseau-1366.png)
![Preuves](captures/pc-desktop-preuves-1366.png)
![Dernière garde](captures/pc-desktop-final-1366.png)

## Cours

Branche `claude/ghost-os-cours`, sur #38. Appli **Cours** (icône sur le bureau, Applications, ou `cours` au terminal) : 20 leçons en six modules (Fondamentaux, Linux pour l'analyste, Réseau, Journaux, Attaques vues de la défense, Méthode). Chaque leçon : explications courtes, exemples de journaux, commandes « À essayer » qui se placent dans le Terminal du bureau, points à retenir, quiz corrigé avec explications. Chaque mission a au moins deux leçons liées. Progression (lu, réussi) sauvegardée dans le profil ; succès « Studieux » et « Bibliothèque vivante ».

`CoursesTests` vérifie que chaque leçon est complète, que chaque commande « À essayer » fonctionne vraiment dans le terminal du poste et que chaque mission a ses leçons.

![Cours](captures/pc-desktop-cours-1366.png)

## Audit des fenêtres et personnalisation

Un audit automatique (`-- --window-audit`, lancé par `scripts/verify.sh` et par la CI) ouvre chaque application du bureau et chaque écran de mission, puis clique **avec la souris**, comme un joueur, sur Réduire, l'entrée de la barre des tâches, Agrandir, Restaurer, Plein écran et Fermer. Il échoue si un autre élément recouvre le bouton visé. Il vérifie aussi le clic droit « Changer le fond d'écran », un fond, une ambiance et chaque section des Paramètres. Il passe en 1280 × 720, 1366 × 768 et 1920 × 1080.

Corrections trouvées par l'audit :
- La carte « Alerte critique » se trouvait en haut à droite et couvrait les boutons d'une fenêtre agrandie. Elle s'affiche maintenant en bas à droite, au-dessus du bandeau, et se range dans la cloche après 25 s.
- **Plein écran** : un quatrième bouton dans la barre de titre, ou F11. La fenêtre couvre tout l'écran, barre du haut et bandeau compris. Échap, F11 ou le même bouton ramènent au bureau. Agrandir remplit toujours l'espace de travail.
- Dans les fenêtres de mission, les boutons « Fermer » et « Hub » en double ont disparu. La croix ferme, et un retour éventuel dit où il mène (« ‹ Missions », « ‹ Labo libre »).

**Paramètres** est maintenant une vraie application. On l'ouvre depuis le menu Applications, depuis le menu de session ou par un clic droit sur le bureau. Elle a six sections :
- Personnalisation : 8 fonds d'écran originaux (5 dès le départ, 3 avec les mises à jour 4.4, 4.5 et 5.0) et 4 ambiances (Nuit et Aube dès le départ). Un élément verrouillé dit quelle mise à jour l'apporte.
- Son : volume, ambiance sonore et 3 thèmes sonores (Classique, Doux, puis Rétro avec la 4.4).
- Affichage, Accompagnement, Session (délai de verrouillage, indicatif, verrouiller, redémarrer, éteindre) et Système (mises à jour, réinitialisation).

Le clic droit sur le bureau ouvre un menu : Changer le fond d'écran, Paramètres, Ouvrir un terminal, Ranger les fenêtres, Réduire toutes les fenêtres.

Avant la première mission, Fichiers, SIEM et Réseau ouvrent un **dossier d'entraînement** au lieu d'une fenêtre vide. Ses adresses et ses comptes diffèrent de la vraie nuit d'OP-01.

Les anciennes sauvegardes restent valides : `Background` et `SoundTheme` prennent leur valeur par défaut, et une valeur inconnue est remplacée.

Captures : `pc-parametres.png`, `pc-plein-ecran.png`, `pc-clic-droit.png`, `pc-alerte.png`.
