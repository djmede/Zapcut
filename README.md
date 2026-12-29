# Zapcut

Éditeur vidéo pour les créateurs, les influenceurs et leurs monteurs. Le but : gagner du temps. Tout peut se faire avec des boutons ; l'IA est facultative.

## Essayer

- **Windows** : télécharge `Zapcut-Setup.exe` dans les [versions](https://github.com/djmede/Zapcut/releases/latest) et double-clique dessus. Windows peut afficher « éditeur inconnu », car le fichier n'est pas signé.
- **Navigateur** : ouvre `docs/app/index.html`. Il n'y a rien à installer.

## Le projet

- `docs/app/index.html` : toute l'application (la même pour le web et Windows)
- `docs/index.html` : le site
- `desktop/` : la fenêtre Windows, les projets et la clé d'IA
- `.github/workflows/exe.yml` : fabrique le .exe à chaque changement de l'application. Pour une nouvelle version, change `version` dans `package.json`.

Sur PC : `npm ci`, `npx install-electron`, puis `npm start`.

## Ce qu'il sait faire

- Deux modes avec les mêmes outils : **Simple** (gros boutons) et **Pro** (logiciel classique : médias, aperçu, réglages, timeline)
- Plusieurs pistes : image dans l'image, sons, texte, effets
- Images clés : position, échelle, rotation, opacité
- Coupe des silences en un clic
- Lumière, contraste, saturation, flou, fondus
- Couper, ralentir, accélérer, déplacer et dupliquer des plans (vidéos et photos)
- 14 effets : explosion, éclair, onde de choc, zoom, secousse, flash, glitch, vitesse, étincelles, confettis, neige, fumée, vieille cassette, fondu au noir
- Transitions entre les plans, rotation, miroir
- Texte animé, musique intégrée ou fichier audio, styles de couleur
- Montage automatique sans IA : garde les passages qui bougent le plus et coupe en rythme
- Montage par phrase, sans IA ou avec l'IA de l'utilisateur
- Export en 720p ou 1080p, en MP4 (ou WebM selon le navigateur)
- Version Windows : projets enregistrés et reprise automatique du dernier montage

## L'IA

L'application ne fournit pas d'IA : chaque utilisateur apporte la sienne.

- **Autre IA** : copier la demande dans ChatGPT, Gemini, etc., puis coller la réponse.
- **Mon IA** : dans la version Windows, avec sa propre clé (Claude, ChatGPT ou Gemini), chiffrée sur le PC. Quand la page est ouverte dans Claude, avec le compte de l'utilisateur.

## Limites actuelles

- Les effets sont dessinés par le code, pas générés par IA (pas de décor remplacé ni d'objet ajouté)
- L'export dure aussi longtemps que la vidéo, page ouverte
- Dans le navigateur, le projet n'est pas sauvegardé quand on ferme la page

## À faire

- Effets visuels générés par IA
- Application mobile
