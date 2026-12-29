/* Enregistre la musique « Énergie » produite par le vrai code de app/index.html : node natif/tests/musique.mjs
   Elle sert à la fenêtre d'essai, en attendant le portage de music() en C#. */
import { _electron } from 'playwright-core'; import { createRequire } from 'module'; import { execFileSync } from 'child_process'; import fs from 'fs'; import os from 'os'; import path from 'path'; import { fileURLToPath } from 'url';
const ici = path.dirname(fileURLToPath(import.meta.url)), racine = path.join(ici, '..', '..'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-mus-'));
const page = fs.readFileSync(path.join(racine, 'app', 'index.html'), 'utf8').replace(/\r\n/g, '\n'), a = page.indexOf('const MUS={'), b = page.indexOf('let auds=[]');
if (a < 0 || b < a) throw Error('Le code de la musique a changé de place dans app/index.html');
const app = await _electron.launch({ executablePath: createRequire(import.meta.url)('electron'), args: [`--user-data-dir=${tmp}/profil`, racine] });
const g = await app.firstWindow();
const l = await g.evaluate(`(async()=>{const mbuf={};${page.slice(a, b)}
  const m=await music('energie'),x=m.getChannelData(0),y=m.getChannelData(1),o=new Int16Array(x.length*2);for(let i=0;i<x.length;i++){o[i*2]=Math.max(-1,Math.min(1,x[i]*.6))*32767;o[i*2+1]=Math.max(-1,Math.min(1,y[i]*.6))*32767}
  const u=new Uint8Array(o.buffer);let s='';for(let i=0;i<u.length;i+=32768)s+=String.fromCharCode(...u.subarray(i,i+32768));return btoa(s)})()`);
await app.close(); const brut = path.join(tmp, 'm.raw'), but = path.join(ici, 'energie.m4a'); fs.writeFileSync(brut, Buffer.from(l, 'base64'));
execFileSync(path.join(ici, '..', 'ffmpeg', 'bin', 'ffmpeg.exe'), ['-hide_banner', '-loglevel', 'error', '-y', '-f', 's16le', '-ar', '44100', '-ac', '2', '-i', brut, '-c:a', 'aac', '-b:a', '160k', but]);
fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 }); console.log('Musique prête :', fs.statSync(but).size, 'octets');
