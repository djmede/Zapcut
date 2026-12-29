/* Fabrique dist/installateur/Zapcut-Setup.exe et latest.yml : node natif/installateur.mjs [version] [dossier] (après npm ci et node natif/ffmpeg.mjs).
   Même identité que la version Electron : elle la remplace au même endroit et ses mises à jour la trouvent.
   preCompressedFileExtensions vide dans installateur.json : sinon l'outil retire les .mp4, et la 0.7.0 est sortie sans exemple.mp4.
   Le moteur livré doit venir de npm run moteur : le moteur officiel tout fait demande des fichiers Microsoft absents de certains PC. */
import { execFileSync } from 'child_process'; import fs from 'fs'; import path from 'path'; import { fileURLToPath } from 'url';
const racine = path.join(path.dirname(fileURLToPath(import.meta.url)), '..'), but = path.join(racine, 'dist', 'natif'), projet = path.join(racine, 'natif', 'Zapcut.Natif.csproj');
const version = process.argv[2] || fs.readFileSync(projet, 'utf8').match(/<Version>(\d+\.\d+\.\d+)<\/Version>/)[1]; if (!/^\d+\.\d+\.\d+$/.test(version)) throw Error('Version : X.Y.Z');
const go = (c, a, env = {}) => execFileSync(c, a, { stdio: 'inherit', cwd: racine, env: { ...process.env, ...env } });
if (!fs.existsSync(path.join(racine, 'moteur', 'whisper-cli.exe'))) throw Error("Le moteur des sous-titres manque : lance d'abord npm run moteur");
if (!fs.existsSync(path.join(racine, 'moteur', 'version.txt'))) { if (process.env.CI) throw Error("Moteur d'essai : il ne doit pas être publié"); console.warn("ATTENTION : moteur d'essai, à ne pas distribuer. Lance npm run moteur pour le vrai."); }
fs.rmSync(but, { recursive: true, force: true });
go('dotnet', ['publish', projet, '-c', 'Release', '-r', 'win-x64', '--self-contained', `-p:Version=${version}`, '-o', but, '-v', 'q', '--nologo']);
for (const f of ['Zapcut.exe', 'ffmpeg/ffmpeg.exe', 'moteur/whisper-cli.exe', 'effets/base.json', 'exemple.mp4', 'coreclr.dll', 'LICENCES.txt', 'ffmpeg/LICENSE.txt']) if (!fs.existsSync(path.join(but, f))) throw Error('Il manque ' + f);
go(process.execPath, [path.join(racine, 'node_modules', 'electron-builder', 'cli.js'), '--win', 'nsis', '--x64', '--prepackaged', but, '--config', 'natif/installateur.json', `-c.extraMetadata.version=${version}`, ...(process.argv[3] ? [`-c.directories.output=${process.argv[3]}`] : []), '--publish', 'never'], { CSC_IDENTITY_AUTO_DISCOVERY: 'false' });
