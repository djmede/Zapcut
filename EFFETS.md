# Créer une bibliothèque d'effets pour Zapcut

Une bibliothèque est un fichier `.json` : une liste de réglages, **jamais du code**. Zapcut vérifie et limite chaque valeur, donc une bibliothèque reçue de quelqu'un ne peut rien lancer sur ton PC.

## Le plus simple : sans fichier

Pose un ou plusieurs effets au même moment, choisis-en un, puis clique sur **Garder dans mes effets**. Le bouton **Partager** crée le fichier à envoyer à quelqu'un.

## Ajouter une bibliothèque

**Effets > Ajouter une bibliothèque**, puis :

- **Depuis un fichier** : un `.json` de 1 Mo maximum.
- **Depuis un lien** : une adresse `https://` publique qui donne le fichier. Un lien GitHub vers un fichier marche aussi.

Zapcut garde une copie : pour avoir une nouvelle version, ajoute-la de nouveau.

## Le fichier

```json
{
  "zapcut": 1,
  "id": "ma-bibliotheque",
  "nom": "Ma bibliothèque",
  "auteur": "Ton nom",
  "licence": "Gratuit",
  "effets": [
    { "id": "mon-effet", "nom": "Mon effet", "duree": 2, "apercu": 0.5, "place": true, "couches": [] }
  ]
}
```

- `id` : minuscules, chiffres et tirets, 40 caractères maximum. Le même `id` remplace l'ancienne version.
- `duree` : en secondes, de 0,1 à 30.
- `apercu` : moment de la vignette, entre 0 et 1.
- `place` : `true` si on peut choisir l'endroit sur l'image.
- 100 effets par bibliothèque, 16 couches par effet.

## Les valeurs qui bougent

Une valeur notée ~ peut être fixe (`0.5`), aller d'un début à une fin (`[0, 1]`) ou suivre des étapes : `[[0, 0], [0.5, 1], [1, 0]]` (instant de 0 à 1, valeur).

## Les couches

Toutes acceptent `debut` et `fin` (de 0 à 1) et `fusion` : `normal`, `lumiere`, `ecran` ou `produit`. Les couleurs s'écrivent `#rrggbb`.

| `type` | Réglages |
|---|---|
| `particules` | `nombre` (1 à 400), `forme` ou `emoji`, `couleurs`, `depuis` (`point`, `haut`, `bas`, `partout`, `cotes`), `angle` (-90 = vers le haut), `ouverture`, `vitesse` [min, max], `gravite`, `taille` [min, max], `vie` [min, max], `tourne`, `balance`, `opacite` ~, `rafale` (tout part d'un coup) |
| `camera` | `zoom` ~, `secousse` ~ (0 à 1), `rotation` ~ (degrés) |
| `couleur` | `couleur`, `opacite` ~ |
| `halo` | `couleur`, `x` ~, `y` ~, `rayon` ~, `opacite` ~ |
| `anneau` | `couleur`, `rayon` ~, `epaisseur` ~, `opacite` ~ |
| `barres` | `couleur`, `taille` ~ (0 à 0,5), `sens` (`horizontal`, `vertical`) |
| `vignette` | `couleur`, `opacite` ~, `rayon` ~ |
| `decalage` | `force` ~ (0 à 80), sépare les couleurs |
| `effet` | un effet de Zapcut : `effet`, `quand`, `duree` (secondes), `force`, `x`, `y` |
| `son` | `son` : `explosion`, `eclair`, `choc`, `secousse`, `glitch`, `etincelles` |

Formes : `rond`, `carre`, `trait`, `etoile`, `coeur`, `halo`, `bulle`, `petale`, `eclat`, `trainee`.

Effets utilisables dans `effet` : `explosion`, `eclair`, `choc`, `zoom`, `secousse`, `flash`, `glitch`, `vitesse`, `etincelles`, `confettis`, `neige`, `fumee`, `vhs`, `fondu`.

## Des effets en vidéo

Tu as des vidéos de flammes, de fumée ou de lumières ? Ajoute-les avec **Par-dessus**, puis active **Fond noir transparent** (ou **Fond blanc transparent**). Vérifie que leur licence te permet de les utiliser.

## Exemples

`app/effets/base.json` contient les 24 effets de la bibliothèque gratuite, et `app/effets/modele.json` un modèle à modifier.
