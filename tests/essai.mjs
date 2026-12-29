/* Essai complet de Zapcut, comme une vraie personne : npm test
   Les IA sont simulées : aucune clé, aucun appel à internet. */
import { _electron } from 'playwright-core';
import { createRequire } from 'module';
import fs from 'fs'; import os from 'os'; import path from 'path'; import { fileURLToPath } from 'url';
const ici = path.dirname(fileURLToPath(import.meta.url)), racine = path.join(ici, '..'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-'));
const electron = createRequire(import.meta.url)('electron');
let ko = 0; const ok = (nom, v, info = '') => { if (!v) ko++; console.log(`${v ? 'OK' : 'KO'}  ${nom}${info !== '' ? '  ' + info : ''}`); };
const lancer = async () => {
  const a = await _electron.launch({ executablePath: electron, args: [...(process.platform === 'linux' ? ['--no-sandbox', '--password-store=basic'] : []), `--user-data-dir=${tmp}/profil`, racine] });
  await a.evaluate(({ session }) => { globalThis.dehors = []; session.defaultSession.webRequest.onBeforeRequest((d, cb) => { if (/^(https?|wss?):/.test(d.url)) dehors.push(d.url); cb({}); }); });
  const g = await a.firstWindow(); g.setDefaultTimeout(15000); g.on('pageerror', e => { ok('erreur dans la page', false, e.message); }); await g.waitForTimeout(3500); return [a, g];
};
let [a, g] = await lancer();
const etat = async () => { await g.waitForTimeout(900); return (await g.evaluate(() => zapcut.last()))?.project; }, msg = () => g.innerText('#msg'), note = () => g.innerText('#body [role=status]');
const duree = c => c.reduce((s, x) => s + (x.out - x.in) / x.speed, 0);

console.log('\n— Démarrage');
ok('écran de bienvenue', await g.isVisible('#hello')); await g.click('#h1s');
ok("vidéo d'exemple", await g.evaluate(() => document.querySelector('#store video')?.videoWidth > 0));
ok('police locale', await g.evaluate(() => document.fonts.ready.then(() => [...document.fonts].some(f => f.family === 'Rubik' && f.status === 'loaded'))));

console.log('\n— Montage sans IA');
const V = JSON.parse(fs.readFileSync(path.join(ici, 'voix.json'), 'utf8'));
await g.setInputFiles('#file', path.join(ici, 'voix.mp4')); await g.waitForTimeout(2500);
await g.click('#tabs >> text=Vidéos'); await g.click('text=Couper les silences'); await g.waitForTimeout(2500);
let p = await etat(), c = p.S.clips; const perdu = V.paroles.reduce((s, [d, f]) => s + (f - d) - c.reduce((q, x) => q + Math.max(0, Math.min(x.out, f) - Math.max(x.in, d)), 0), 0), blancs = V.duree - V.paroles.reduce((s, [d, f]) => s + f - d, 0);
ok('silences coupés en un clic', c.length >= 4 && V.duree - duree(c) > blancs * .5, `${c.length} plans, ${V.duree} s -> ${duree(c).toFixed(1)} s, message : ${await msg()}`);
ok('aucun mot perdu', perdu < .05, `${perdu.toFixed(3)} s de voix coupée`);
await g.click('#undo'); p = await etat(); ok('annuler', p.S.clips.length === 1);
await g.click('text=Montage automatique'); await g.waitForTimeout(6000); p = await etat(); ok('montage automatique', p.S.clips.length >= 3 && p.S.fx.length > 2, `${p.S.clips.length} plans, ${p.S.fx.length} effets`);
await g.click('#mp'); await g.fill('#phrase', 'Écris « Bonjour » à 1 s, puis explosion à 2 s'); await g.click('text=Monter sans IA'); p = await etat(); ok('phrase sans IA', p.S.texts.some(t => t.text === 'Bonjour') && p.S.fx.some(f => f.type === 'explosion' && f.t === 2));

console.log('\n— Les cinq IA (simulées)');
const CLE = 'cle-secrete-1234567890';
await a.evaluate(() => {
  globalThis.mode = 'ok'; globalThis.vus = [];
  const actions = '{"actions":[{"op":"look","look":"nb"},{"op":"fx","type":"flash","t":1}],"note":"fait"}';
  globalThis.piege = '{"actions":[{"op":"montage","clips":[{"src":"constructor","in":0,"out":1},{"src":"__proto__"}]},{"op":"fx","type":"constructor","t":0},{"op":"look","look":"toString"},{"op":"ratio","ratio":"constructor"},null,"x",{"op":"text","text":"<img src=x onerror=alert(1)>","t":"a","size":1e9,"color":"red;}"},{"op":"speed","t":0,"d":1,"speed":-5}],"note":"<b>x</b>"}';
  globalThis.fetch = async (u, o) => {
    u = String(u); vus.push({ u, h: o.headers, b: o.body && JSON.parse(o.body), r: o.redirect });
    if (mode === 'reseau') throw Error('x'); if (typeof mode === 'number') return new Response('{"error":{"message":"detail"}}', { status: mode });
    const t = mode === 'bruit' ? 'Désolé, je ne peux pas.' : mode === 'piege' ? piege : 'Voici :\n```json\n' + actions + '\n```';
    let j;
    if (/\/models(\?|$)/.test(u)) j = u.includes('googleapis') ? { models: [{ name: 'models/gemini-t', displayName: 'Gemini T', supportedGenerationMethods: ['generateContent'] }] }
      : u.includes('openrouter') ? { data: [{ id: 'x/cher', name: 'Cher', architecture: { input_modalities: ['text', 'image'] }, pricing: { prompt: '1' } }, { id: 'x/aveugle:free', name: 'Aveugle', architecture: { input_modalities: ['text'] } }, { id: 'x/libre:free', name: 'Libre (free)', architecture: { input_modalities: ['image', 'text'] }, pricing: { prompt: '0' } }] }
      : u.includes('mistral') ? { data: [{ id: 'sans-vision', capabilities: { completion_chat: true } }, { id: 'mistral-t-latest', capabilities: { completion_chat: true, vision: true } }] } : { data: [{ id: u.includes('anthropic') ? 'claude-t' : 'gpt-t', created: 1 }] };
    else if (u.endsWith('/key')) j = { data: {} };
    else if (u.includes('anthropic')) j = { content: [{ type: 'text', text: t }] };
    else if (u.includes('googleapis')) j = { candidates: [{ content: { parts: [{ text: t }] } }] };
    else j = { choices: [{ message: { content: t } }] };
    return new Response(JSON.stringify(j));
  };
});
const monter = async () => { await g.click('#mp'); await g.fill('#phrase', 'noir et blanc avec un flash'); await g.click('text=Monter avec mon IA'); await g.waitForFunction(() => !/regarde|fait le montage/.test(document.querySelector('#body [role=status]').textContent), null, { timeout: 30000 }); return note(); };
const HOTE = { anthropic: 'api.anthropic.com', openai: 'api.openai.com', gemini: 'generativelanguage.googleapis.com', mistral: 'api.mistral.ai', openrouter: 'openrouter.ai' };
for (const [ia, hote] of Object.entries(HOTE)) {
  await a.evaluate(() => { vus.length = 0; }); await g.click('#gear'); await g.selectOption('#sprov', ia); await g.fill('#skey', CLE); await g.click('#sok'); await g.waitForSelector('#smodl:not([hidden])'); const choix = await g.locator('#smod option').allInnerTexts(); await g.click('#sok'); await g.waitForSelector('#set', { state: 'hidden' });
  const n = await monter(), v = await a.evaluate(() => vus), d = v.at(-1), corps = JSON.stringify(d.b); p = await etat();
  const image = { anthropic: /"media_type":"image\/jpeg","data":"\/9j/, gemini: /"mime_type":"image\/jpeg","data":"\/9j/, mistral: /"image_url":"data:image\/jpeg;base64,\/9j/ }[ia] || /"image_url":\{"url":"data:image\/jpeg;base64,\/9j/;
  ok(ia, p.S.look === 'nb' && /fait/.test(n) && image.test(corps), choix.join(' | '));
  ok(`${ia} : clé envoyée au bon endroit seulement`, v.every(x => new URL(x.u).host === hote && x.r === 'error' && !x.u.includes(CLE) && !JSON.stringify(x.b || '').includes(CLE) && JSON.stringify(x.h).includes(CLE)));
}
for (const [m, attendu] of [[401, /clé est refusée/], [402, /Crédit insuffisant/], [429, /Limite ou crédit/], [503, /surchargée|panne/], ['reseau', /connexion internet/], ['bruit', /mal répondu/]]) { await a.evaluate((_, m) => { mode = m; }, m); const n = await monter(); ok(`panne ${m}`, attendu.test(n), n); }

console.log('\n— Attaques');
await a.evaluate(() => { mode = 'piege'; }); await monter(); p = await etat(); const sain = o => [...o.clips, ...o.over, ...o.aud].every(x => x.out > x.in && Number.isFinite(x.in)) && o.fx.every(f => Number.isFinite(f.t));
ok('réponse IA piégée sans dégât', sain(p.S) && ['16:9', '9:16', '1:1'].includes(p.S.ratio) && !(await g.locator('#rt img, #body [role=status] b').count()), `texte affiché tel quel, ${p.S.clips.length} plans`);
ok('clé invisible pour la page', !JSON.stringify(await g.evaluate(() => zapcut.ai())).includes(CLE));
const conf = path.join(tmp, 'profil', 'ia.json'); ok('clé chiffrée sur le disque', !fs.existsSync(conf) || !fs.readFileSync(conf, 'utf8').includes(CLE), fs.existsSync(conf) ? 'fichier chiffré' : 'pas de fichier (coffre du système absent)');
ok('pas d’accès au système', await g.evaluate(() => typeof require === 'undefined' && typeof process === 'undefined' && !('ipcRenderer' in window)));
ok('page sans internet', await g.evaluate(() => fetch('https://example.com').then(() => false, () => true)));
ok('script ajouté bloqué', await g.evaluate(() => { const s = document.createElement('script'); s.textContent = 'window.pirate=1'; document.head.append(s); const i = document.createElement('div'); i.innerHTML = '<img src=x onerror="window.pirate=1">'; document.body.append(i); return new Promise(r => setTimeout(() => { i.remove(); r(!window.pirate); }, 500)); }));
ok('fichiers du disque inaccessibles', await g.evaluate(async () => { for (const u of ['/media/999', '/media/../desktop/main.js', '/..%2f..%2fdesktop/main.js', '/desktop/main.js', '/package.json']) { const r = await fetch(u).catch(() => ({ ok: false })); if (r.ok) return false; } return true; }));
const mauvais = path.join(tmp, 'piege.zapcut'); fs.writeFileSync(mauvais, '{"S":{"ratio":"constructor","look":"__proto__","music":"toString","clips":[{"src":"constructor"},{"src":"s1","in":"x"},null],"over":5,"aud":{},"fx":[{"type":"constructor"},{"type":"zoom","t":-9,"d":"<b>"}],"texts":[{"text":{"a":1},"style":"constructor"}],"trk":"x"},"src":{"s1":{"name":"<img src=x onerror=1>","path":"/etc/passwd"},"__proto__":{"path":"C:\\\\Windows\\\\win.ini"},"s2":null},"perso":7}');
await a.evaluate(({ dialog }, f) => { dialog.showOpenDialog = async () => ({ canceled: false, filePaths: [f] }); }, mauvais); await g.click('#mh'); await g.click('#tabs >> text=Vidéos'); await g.click('text=Ouvrir un projet'); await g.waitForTimeout(1500); ok('projet piégé sans dégât', await g.evaluate(() => { document.getElementById('play').click(); return document.querySelectorAll('.c .it').length === 0; }), await msg());

console.log('\n— Projet et export');
await g.setInputFiles('#file', path.join(ici, 'voix.mp4')); await g.waitForTimeout(2500); await g.click('text=Couper les silences'); await g.waitForTimeout(2000); p = await etat(); const avant = JSON.stringify(p.S.clips.map(x => [x.in, x.out])), attendu = duree(p.S.clips);
const proj = path.join(tmp, 'a.zapcut'); await a.evaluate(({ dialog }, f) => { dialog.showSaveDialog = async () => ({ canceled: false, filePath: f }); dialog.showOpenDialog = async () => ({ canceled: false, filePaths: [f] }); }, proj); await g.click('text=Enregistrer le projet'); await g.waitForTimeout(500); await g.click('text=Tout effacer'); await g.click('text=Ouvrir un projet'); await g.waitForTimeout(2500); p = await etat(); ok('enregistrer et rouvrir', JSON.stringify(p.S.clips.map(x => [x.in, x.out])) === avant);
const sortie = path.join(tmp, 'video.mp4'); await a.evaluate(({ session }, f) => { session.defaultSession.on('will-download', (e, i) => i.setSavePath(f)); }, sortie); await g.click('#export'); await g.waitForSelector('#dsave:visible', { timeout: 120000 }); await g.click('#dsave'); await g.waitForTimeout(2500); await g.click('#dx');
const o = fs.existsSync(sortie) ? fs.readFileSync(sortie) : Buffer.alloc(0); ok('vidéo exportée', o.length > 50000, `${(o.length / 1e6).toFixed(1)} Mo, image ${o.includes('avc1') ? 'H.264' : 'autre'}, son ${o.includes('mp4a') ? 'AAC' : o.includes('Opus') ? 'Opus' : 'aucun'}`); ok('image H.264', o.includes('avc1')); if (process.platform === 'win32') ok('son AAC', o.includes('mp4a'));
await g.click('text=Tout effacer'); await g.setInputFiles('#file', sortie); await g.waitForTimeout(3000); p = await etat(); ok('la vidéo exportée se relit', Math.abs(duree(p.S.clips) - attendu) < .8, `${duree(p.S.clips).toFixed(1)} s pour ${attendu.toFixed(1)} s attendues`);
await g.click('text=Couper les silences'); await g.waitForTimeout(2500); ok('elle contient bien le son', !/pas de voix/.test(await msg()), await msg());
const ext = await a.evaluate(() => dehors); ok('aucune connexion cachée', ext.filter(u => !/example\.com/.test(u)).length === 0, ext.length ? [...new Set(ext)].join(', ') : '');
await g.evaluate(() => { location.href = 'https://example.com'; }); await g.waitForTimeout(600); ok('impossible de quitter Zapcut', g.url().startsWith('zapcut://app/'));
await a.close(); [a, g] = await lancer(); ok('reprise du dernier montage', (await g.locator('.c .it').count()) > 0 && !(await g.isVisible('#hello'))); ok('IA retrouvée au redémarrage', process.platform !== 'win32' || (await g.evaluate(() => zapcut.ai())).hasKey);
await g.click('#gear'); if (await g.isVisible('#sdel')) await g.click('#sdel'); await g.waitForTimeout(400); ok('effacer la clé', !(await g.evaluate(() => zapcut.ai())).hasKey && !fs.existsSync(conf)); await a.close();
fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 }); console.log(ko ? `\n${ko} problème(s)` : '\nTout est bon'); process.exit(ko ? 1 : 0);
