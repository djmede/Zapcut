# Zapcut (bêta)

Éditeur vidéo pour les créateurs, les influenceurs et leurs monteurs. Le but : gagner du temps. Tout peut se faire avec des boutons ; l'IA est facultative.

## Essayer

Zapcut est en version bêta : il peut rester des erreurs.

- **Windows** : télécharge `Zapcut-Setup.exe` dans les [versions](https://github.com/djmede/Zapcut/releases/latest) et double-clique dessus. Windows peut afficher « éditeur inconnu », car le fichier n'est pas signé.

## Le projet

- `natif/` : Zapcut, en C# (.NET 10, WPF), avec son installateur et ses mises à jour
- `app/effets/` et `app/exemple.mp4` : la bibliothèque gratuite et la vidéo d'exemple
- `app/index.html` et `desktop/` : l'ancienne version (Electron, jusqu'à la 0.6.0). Elle sert de référence : les essais vérifient que la version native donne les mêmes images et les mêmes montages
- `docs/index.html` : le site
- `.github/workflows/exe.yml` : essaie tout, fabrique l'installateur, l'essaie, puis le publie. Pour une nouvelle version, change `<Version>` dans `natif/Zapcut.Natif.csproj`.

Sur PC, avec Node et le SDK .NET 10 : `npm ci`, `npm run moteur` (il faut cmake et un compilateur C++), `node natif/ffmpeg.mjs`, puis `dotnet run --project natif -c Release`. L'installateur : `npm run exe`.

## Ce qu'il sait faire

- Écran des projets : reprendre un montage, chercher, renommer, dupliquer, ou partir d'une vidéo, d'un format ou de l'exemple
- Deux modes avec les mêmes outils : **Simple** (l'essentiel, facile d'accès) et **Pro** (logiciel classique : médias, aperçu, réglages, timeline)
- Plusieurs pistes : image dans l'image, sons, texte, effets
- Images clés : position, échelle, rotation, opacité
- Sous-titres automatiques, mot par mot, faits sur le PC sans envoyer la vidéo ; couper une phrase coupe aussi la vidéo
- Clic droit sur la timeline : couper, copier, coller, dupliquer, couper le son, vitesse, arrêt sur image, changer de piste, transitions, repères…
- Table des couleurs : lumière, contraste, saturation et flou, copiés sur tous les plans d'un clic ; lecture en boucle, plein écran avec les outils
- Table de mixage : volume, niveau, graves, aigus, côté, piste seule et voix claire pour chaque piste ; musique qui baisse quand on parle
- Aperçu d'un média, d'un effet ou d'un texte avant de le poser (mode Pro)
- Sélection de plusieurs éléments, avec Ctrl ou un rectangle à la souris, pour les supprimer d'un coup
- Coupe des silences en un clic
- Lumière, contraste, saturation, flou, fondus
- Couper, ralentir, accélérer, déplacer et dupliquer des plans (vidéos et photos)
- 14 effets essentiels : explosion, éclair, onde de choc, zoom, secousse, flash, glitch, vitesse, étincelles, confettis, neige, fumée, vieille cassette, fondu au noir
- Bibliothèque gratuite de 24 effets en plus, et tes propres bibliothèques : [EFFETS.md](EFFETS.md)
- Vidéos d'effets sur fond noir ou blanc, rendu transparent
- Transitions entre les plans, rotation, miroir
- Texte animé, musique intégrée ou fichier audio, styles de couleur
- Montage automatique sans IA : écoute et regarde tes vidéos, enlève les silences quand quelqu'un parle, sinon garde les passages qui bougent, et ne pose un effet que sur un moment fort. Ton ordre, tes coupes, tes textes, tes effets et ta musique restent
- Montage par phrase, sans IA ou avec l'IA de l'utilisateur
- Export en 720p ou 1080p, en MP4
- Version Windows : projets enregistrés et reprise automatique du dernier montage

## L'IA

L'application ne fournit pas d'IA : chaque utilisateur apporte la sienne.

- **Mon IA** : avec sa propre clé (Claude, ChatGPT, Gemini, Mistral ou OpenRouter), chiffrée sur le PC. L'IA peut modifier tout le montage ; on peut l'arrêter, et annuler tout ce qu'elle a fait d'un seul clic.

## Limites actuelles

- Les effets sont dessinés par le code, pas générés par IA (pas de décor remplacé ni d'objet ajouté)
- Export en 1080p maximum ; sa durée dépend du PC et des effets
- Les sous-titres se trompent sur les prénoms, l'argot et quand il y a du bruit ; la coupe des silences demande une voix claire
- Le montage automatique mesure le mouvement et le son : il ne comprend pas ce qui se passe à l'image ni ce qui est dit, et ne cale pas les coupes sur ta musique

## À faire

- Effets visuels générés par IA
- Application mobile

## Composants

Zapcut utilise .NET, [FFmpeg](https://ffmpeg.org) (LGPL), [whisper.cpp](https://github.com/ggml-org/whisper.cpp) et les modèles Whisper (MIT), SkiaSharp, NAudio, OpenTK (MIT) et la police [Rubik](https://github.com/googlefonts/rubik) (OFL). La liste complète est dans [natif/LICENCES.txt](natif/LICENCES.txt). Les effets, la musique, les images de démonstration et la bande-annonce ont été créés pour Zapcut. `tests/jfk.wav` est un extrait du discours de John F. Kennedy de 1961, dans le domaine public.
