# R5c · Choix moraux et conséquences narratives

Branche `claude/r5c-moral-choices`, empilée sur R5b.

## Le principe
Chaque mission place une décision au moment du rapport. Elle n'est **jamais notée** : aucune option ne donne ni ne retire de points. Elle a des conséquences, à quatre endroits :
1. **Au débrief**, la section « Ta décision » montre ce qui en découle.
2. **Dans la réputation** du hub, trois jauges : Clients, Équipe GHOST, Personnes touchées. Elles sont recalculées à partir des décisions, donc changer d'avis en rejouant une mission remplace le choix au lieu de l'additionner.
3. **Dans les messages** du hub : ce que la décision a produit chez le client.
4. **Dans une mission suivante**, pour certaines décisions. Par exemple, livrer les noms à Lumen (OP-02) fait réagir MIRA dans OP-06.

Toutes les options restent dans le cadre défensif et légal. Quand une option sort du cadre (riposter contre l'attaquant en OP-04), elle est arrêtée par l'équipe et coûte de la confiance.

| Mission | Situation | Ce qui est en jeu |
|---|---|---|
| OP-01 | Kivu veut que l'incident passe pour un test | honnêteté du rapport |
| OP-02 | La direction veut les noms de ceux qui ont cliqué | culture du signalement |
| OP-03 | Attendre janvier pour prévenir les clients | notification d'une fuite |
| OP-04 | « Allez effacer nos fichiers chez lui » | ne jamais riposter, passer par les voies légales |
| OP-05 | Ne pas citer l'auteur de la règle sudo | corriger la cause sans chercher un coupable |
| OP-06 | Mettre fin au stage de la personne de l'accueil | cause technique ou bouc émissaire |
| OP-07 | Livrer les noms des sources sans réquisition | protection des sources |
| OP-08 | NULL écrit à l'opérateur | le mystère, et la confiance de l'équipe |

## Sauvegarde et compatibilité
- La décision est gardée dans la sauvegarde de la mission (champ facultatif). Les anciennes sauvegardes se chargent sans décision.
- Une décision falsifiée dans une sauvegarde est rejetée.
- Le rapport ne s'envoie qu'une fois la décision prise.

## Tests
- `DilemmaTests` : une décision par mission avec des options distinctes, décision gardée à la reprise, aucun effet sur le score, rejet d'une décision falsifiée, réputation recalculée après un changement d'avis, conséquences dans le hub et dans une mission suivante, anciennes sauvegardes chargées.
- 564 tests passent. Auto-test Godot : S 1770/1770, décision gardée à la reprise.

![](captures/r5c-decision-1366.png)
