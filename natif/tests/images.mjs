/* Images de référence tirées du vrai code de app/index.html : node natif/tests/images.mjs (après npm ci).
   L'essai du natif compare ses images à celles-ci. À relancer si le dessin change dans app/index.html. */
import { _electron } from 'playwright-core'; import { createRequire } from 'module'; import fs from 'fs'; import os from 'os'; import path from 'path'; import { fileURLToPath } from 'url';
const ici = path.dirname(fileURLToPath(import.meta.url)), racine = path.join(ici, '..', '..'), ref = path.join(ici, 'ref'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-ref-'));
const page = fs.readFileSync(path.join(racine, 'app', 'index.html'), 'utf8').replace(/\r\n/g, '\n'), a = page.indexOf('const $=i=>'), b = page.indexOf('/* ---------- projet ---------- */');
if (a < 0 || b < a) throw Error('Le code du dessin a changé de place dans app/index.html');
const app = await _electron.launch({ executablePath: createRequire(import.meta.url)('electron'), args: [`--user-data-dir=${tmp}`, racine] });
const g = await app.firstWindow();
const images = await g.evaluate(`(()=>{${page.slice(a, b)}
  return [.05,.2,.5,1].map(t=>{const c=mk(640,360),x=c.getContext('2d',{willReadFrequently:true});
    compose(x,640,360,(c,W,H)=>{c.fillStyle='#27607a';c.fillRect(0,0,W,H);c.fillStyle='#fff';c.fillRect(W*.4,H*.4,W*.2,H*.2)},[{id:12345,type:'explosion',t:0,d:1.9,power:1,x:.5,y:.6}],[],'aucun',t);
    return [t,c.toDataURL('image/png')]})})()`);
await app.close(); fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 }); fs.mkdirSync(ref, { recursive: true });
for (const [t, u] of images) fs.writeFileSync(path.join(ref, `explosion-${t}.png`), Buffer.from(u.split(',')[1], 'base64'));
console.log(images.length, 'images de référence');
