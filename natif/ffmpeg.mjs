/* Télécharge FFmpeg (licence LGPL) à une version fixée, vérifiée par son empreinte : node natif/ffmpeg.mjs */
import { execFileSync } from 'child_process'; import crypto from 'crypto'; import fs from 'fs'; import path from 'path'; import { fileURLToPath } from 'url';
const URL_ = 'https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/ffmpeg-n9.1-7-gb19b76de55-win64-lgpl-shared-9.1.zip';
const SHA = '6a8af335105d39a89a4314b03d913e5e2d37a54301ba3c88e9d4a02b04fdced7';
const but = path.join(path.dirname(fileURLToPath(import.meta.url)), 'ffmpeg'), marque = path.join(but, 'version.txt');
if (fs.existsSync(marque) && fs.readFileSync(marque, 'utf8') === SHA) { console.log('FFmpeg déjà prêt'); process.exit(0); }
const r = await fetch(URL_); if (!r.ok) throw Error(`Téléchargement refusé (${r.status})`);
const zip = Buffer.from(await r.arrayBuffer());
if (crypto.createHash('sha256').update(zip).digest('hex') !== SHA) throw Error("Le fichier reçu n'est pas le bon");
fs.rmSync(but, { recursive: true, force: true }); fs.mkdirSync(but); const f = path.join(but, 'f.zip'); fs.writeFileSync(f, zip);
execFileSync(path.join(process.env.SystemRoot, 'System32', 'tar.exe'), ['-xf', 'f.zip', '--strip-components', '1'], { cwd: but, stdio: 'inherit' });
fs.rmSync(f); fs.writeFileSync(marque, SHA); console.log('FFmpeg prêt :', but);
