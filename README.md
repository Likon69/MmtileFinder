# MmtileFinder

Petit outil WPF pour retrouver un fichier `.mmtile` (MaNGOS / Recast) sans
devoir sortir la calculette à chaque fois.

Tu choisis ton dossier `mmaps`, tu tapes un truc du genre `Kalimdor_40_33`
ou `-571 -4236`, et l'outil te dit quel fichier ouvrir.

## Lancer

```bash
dotnet run
```

C'est tout. Aucun setup, aucune dépendance exotique.

## Ce que tu peux taper dans le champ recherche

| Tu tapes | C'est quoi |
|---|---|
| `Kalimdor_40_33` | nom de continent, ordre **Y_X** (convention extracteur MaNGOS) |
| `1_33_40` | map numérique, ordre **X_Y** |
| `0013340.mmtile` | nom de fichier brut |
| `-571 -4236` | coordonnées monde (utilise la map sélectionnée) |
| `x=-571, y=-4236, map=1` | idem, avec map explicite |

À chaque recherche tu obtiens la tile demandée + ses 8 voisines, avec
pour chacune : présence / absence dans le dossier, bornes X/Y en yards,
et chemin complet. Double-clic sur une ligne pour ouvrir l'explorateur
Windows sur le fichier.

Les maps présentes dans le dossier sont détectées automatiquement et
listées dans le menu déroulant.

## Notes

- `SIZE = 533.333 yards` (1600/3). La tile (32, 32) est centrée sur (0, 0).
- Le nom de fichier mmtile : `MAP(3 chiffres) + tileX(2) + tileY(2) + ".mmtile"`.
- Exemple : `Kalimdor_40_33` (Y_X) → `0013340.mmtile`.

## Licence

MIT, fais-en ce que tu veux.
