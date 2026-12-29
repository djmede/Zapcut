# Zapcut

Éditeur vidéo pour les créateurs, les influenceurs et leurs monteurs. Le but : gagner du temps. Tout peut se faire avec des boutons ; l'IA est facultative.

## Essayer

- **Windows** : télécharge `Zapcut-Setup.exe` dans les [versions](https://github.com/djmede/Zapcut/releases/latest) et double-clique dessus. Windows peut afficher « éditeur inconnu », car le fichier n'est pas signé.

## Le projet

- `app/index.html` : toute l'application, affichée dans la fenêtre Windows
- `docs/index.html` : le site
- `desktop/` : la fenêtre Windows, l'installateur, les projets, les mises à jour et la clé d'IA
- `.github/workflows/exe.yml` : fabrique le .exe à chaque changement de l'application. Pour une nouvelle version, change `version` dans `package.json`.

Sur PC : `npm ci`, `npm run moteur` (il faut cmake et un compilateur C++), `node node_modules/electron/install.js`, puis `npm start`.

## Ce qu'il sait faire

- Deux modes avec les mêmes outils : **Simple** (gros boutons) et **Pro** (logiciel classique : médias, aperçu, réglages, timeline)
- Plusieurs pistes : image dans l'image, sons, texte, effets
- Images clés : position, échelle, rotation, opacité
- Sous-titres automatiques, mot par mot, faits sur le PC sans envoyer la vidéo ; couper une phrase coupe aussi la vidéo
- Table de mixage : volume et niveau de chaque piste, musique qui baisse quand on parle
- Coupe des silences en un clic
- Lumière, contraste, saturation, flou, fondus
- Couper, ralentir, accélérer, déplacer et dupliquer des plans (vidéos et photos)
- 14 effets essentiels : explosion, éclair, onde de choc, zoom, secousse, flash, glitch, vitesse, étincelles, confettis, neige, fumée, vieille cassette, fondu au noir
- Bibliothèque gratuite de 24 effets en plus, et tes propres bibliothèques : [EFFETS.md](EFFETS.md)
- Vidéos d'effets sur fond noir ou blanc, rendu transparent
- Transitions entre les plans, rotation, miroir
- Texte animé, musique intégrée ou fichier audio, styles de couleur
- Montage automatique sans IA : garde les passages qui bougent le plus et coupe en rythme
- Montage par phrase, sans IA ou avec l'IA de l'utilisateur
- Export en 720p ou 1080p, en MP4
- Version Windows : projets enregistrés et reprise automatique du dernier montage

## L'IA

L'application ne fournit pas d'IA : chaque utilisateur apporte la sienne.

- **Autre IA** : copier la demande dans ChatGPT, Gemini, etc., puis coller la réponse.
- **Mon IA** : dans la version Windows, avec sa propre clé (Claude, ChatGPT ou Gemini), chiffrée sur le PC. Quand la page est ouverte dans Claude, avec le compte de l'utilisateur.

## Limites actuelles

- Les effets sont dessinés par le code, pas générés par IA (pas de décor remplacé ni d'objet ajouté)
- L'export dure aussi longtemps que la vidéo, page ouverte
- Les sous-titres se trompent sur les prénoms, l'argot et quand il y a du bruit ; la coupe des silences demande une voix claire

## À faire

- Effets visuels générés par IA
- Application mobile

## Composants

Zapcut utilise [Electron](https://www.electronjs.org) (MIT), [electron-updater](https://www.electron.build) (MIT), [whisper.cpp](https://github.com/ggml-org/whisper.cpp) et les modèles Whisper (MIT), et la police [Rubik](https://github.com/googlefonts/rubik) (OFL). Les effets, la musique, les images de démonstration et la bande-annonce ont été créés pour Zapcut. `tests/jfk.wav` est un extrait du discours de John F. Kennedy de 1961, dans le domaine public.
