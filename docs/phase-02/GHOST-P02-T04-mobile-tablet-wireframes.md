# GHOST-P02-T04 — Wireframes téléphone et tablette
2026-12-14 | v0.1 | Adaptation responsive proposée
## Stratégie
Téléphone 360x800 logique : une application active à la fois, barre de contexte concise, navigation inférieure (Home, Terminal, Inbox, Journal, More); More ouvre les autres surfaces. Le panneau mission devient un écran/feuille dédié. Retour Android ferme d'abord le détail ou clavier selon le système; retour au bureau conserve brouillons et contexte. Aucune copie miniature du desktop. Tablette 800x1280 portrait : rail latéral compact ou navigation inférieure selon espace réel; list-detail uniquement si chaque panneau reste lisible, sinon empilement. Paysage 1280x800 : deux panneaux si disponibles, pas d'orientation forcée. Seuil de 768 unités proposé, à confirmer avec zoom et clavier.
## Adaptations par surface
| ID | Téléphone | Tablette |
|---|---|---|
| UX-01 | Actions empilées, version et statut visibles | Carte centrale, actions groupées |
| UX-02 | Accueil mission + raccourcis, une app active | Rail + espace de travail + mission repliable |
| UX-03 | Liste puis brief plein écran, CTA bas | Liste/brief côte à côte si largeur suffisante |
| UX-04 | Liste puis lecteur, retour conserve sélection | Liste et lecteur |
| UX-05 | Sortie scrollable; prompt et saisie sur lignes distinctes; Run visible au-dessus du clavier | Prompt sur une ligne si espace, historique et aide repliable |
| UX-06 | Breadcrumb défilable localement; dossier puis aperçu | Arbre et aperçu |
| UX-07 | Graphe ou liste, inspecteur en feuille | Graphe + inspecteur |
| UX-08 | Filtres en feuille, chronologie et détail | Filtres + liste/détail |
| UX-09 | Liste puis éditeur, sauvegarde explicite | Liste + éditeur |
| UX-10 | Sections verticales, validation et CTA bas non masqué | Sections + résumé |
| UX-11 | Score expliqué, objectifs en liste | Score et objectifs côte à côte |
| UX-12 | Catégories puis réglages | Liste catégories + panneau |
| UX-13 | Actions sûres empilées, confirmation séparée | Dialogue/panneau centré |
## Contraintes
Cibles tactiles >=48x48 unités logiques; marges 16; éviter commandes par icône seule. Aucun geste exclusivement requis : alternative visible. Zoom texte, zones sûres et redimensionnement avec clavier logiciel à vérifier. Le terminal conserve historique, saisie et scroll pendant rotation; pas de raccourci clavier indispensable. Le graphe peut défiler/zoomer localement mais fournit une liste alternative. Un changement d'orientation ne doit ni soumettre un rapport ni perdre une note.
## Tests à effectuer
360x800, 800x1280 et paysage; texte agrandi; clavier ouvert/fermé; navigation aller/retour; rotation avec brouillon; accessibilité et focus; erreurs/récupération; cinq actions du parcours GEN-01 sans aide obligatoire. Tous non exécutés sur appareil. La galerie HTML donne des variantes de layout, sans émuler le clavier natif, le moteur ou les dimensions physiques. Le choix graphique de production reste dépendant de G1.
