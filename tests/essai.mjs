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

console.log("\n— Bibliothèques d'effets");
await g.click('#tabs >> text=Vidéos'); await g.setInputFiles('#file', path.join(ici, 'voix.mp4')); await g.waitForTimeout(2500); await g.click('#tabs >> text=Effets');
const libre = JSON.parse(fs.readFileSync(path.join(racine, 'app/effets/base.json'), 'utf8')).effets.length, tuiles = () => g.locator('#body .tile').count(); ok('bibliothèque gratuite', await tuiles() === 14 + libre, `${libre} effets en plus des 14`);
await g.fill('#fxq', 'coeur'); ok('recherche', await tuiles() === 1); await g.fill('#fxq', '');
const ouvrir = async t => { const f = path.join(tmp, 'lib.json'); fs.writeFileSync(f, t); await a.evaluate(({ dialog }, f) => { dialog.showOpenDialog = async () => ({ canceled: false, filePaths: [f] }); }, f); if (!(await g.isVisible('#fxurl'))) await g.click('text=Ajouter une bibliothèque'); await g.click('text=Depuis un fichier'); await g.waitForTimeout(500); return msg(); };
ok('modèle ajouté', /2 effets/.test(await ouvrir(fs.readFileSync(path.join(racine, 'app/effets/modele.json'), 'utf8'))) && await tuiles() === 16 + libre);
const lourd = Array.from({ length: 16 }, () => ({ type: 'particules', nombre: 1e9, taille: [1e9, -5], vitesse: 'x', emoji: '<img src=x onerror=alert(1)>', couleurs: ['red;}', 5], vie: [NaN, null] }));
const mp = await ouvrir(JSON.stringify({ id: 'piege', nom: '<img src=x onerror="window.pirate=1">', effets: [{ id: 'a', nom: '<b>x</b>', duree: 1e9, couches: [...lourd, { type: 'constructor' }] }, { id: 'b', nom: 'code', couches: [{ type: 'effet', effet: 'constructor' }, { type: 'son', son: '__proto__' }] }, { id: '../../x', nom: 'chemin', couches: lourd }, { id: 'c', nom: 'ok', duree: 'x', couches: [{ type: 'camera', zoom: [[0, 1e99], ['a', {}]], rotation: 1e9 }, { type: 'effet', effet: 'explosion', quand: -5, duree: 1e9 }] }] }));
ok('bibliothèque piégée nettoyée', /2 effets ajoutés, 2 ignorés/.test(mp) && !(await g.locator('#body .lt img').count()) && !(await g.evaluate(() => window.pirate)), mp);
await g.locator('.tile', { hasText: '<b>x</b>' }).click(); const t0 = Date.now(); await g.waitForTimeout(700); await g.evaluate(() => new Promise(r => requestAnimationFrame(r))); ok('elle ne bloque pas Zapcut', Date.now() - t0 < 5000); await g.click('text="Supprimer"');
ok('faux fichier refusé', /pas lisible/.test(await ouvrir('MZ programme')) && /réservé/.test(await ouvrir('{"id":"zapcut","effets":[]}')) && /identifiant/.test(await ouvrir('{"id":"../x","effets":[]}')));
ok('fichier trop lourd refusé', /trop lourde/.test(await ouvrir('x'.repeat(1100000))));
await a.evaluate(() => { globalThis.vus = []; globalThis.fetch = async u => { vus.push(String(u)); return new Response('{"id":"en-ligne","nom":"En ligne","effets":[{"id":"z","nom":"Zed","couches":[{"type":"couleur","opacite":0.2}]}]}'); }; });
const lien = async u => { if (!(await g.isVisible('#fxurl'))) await g.click('text=Ajouter une bibliothèque'); await g.fill('#fxurl', u); await g.click('text=Ajouter depuis ce lien'); await g.waitForTimeout(400); return msg(); };
let refus = true; for (const u of ['http://site.fr/a.json', 'file:///etc/passwd', 'https://127.0.0.1/a', 'https://localhost/a', 'https://[::1]/a', 'https://box.local/a', 'https://192.168.1.1/a', 'https://2130706433/a', 'https://a:b@site.fr/x']) { await lien(u); if ((await a.evaluate(() => vus.length))) { refus = false; console.log('   passé :', u); await a.evaluate(() => { vus.length = 0; }); } } ok('liens dangereux refusés', refus);
ok('ajout depuis un lien', /En ligne/.test(await lien('https://github.com/x/y/blob/main/effets.json')) && (await a.evaluate(() => vus[0])) === 'https://raw.githubusercontent.com/x/y/main/effets.json');
await g.locator('.tile', { hasText: 'Cœurs' }).click(); await g.waitForTimeout(300); await g.click('text=Garder dans mes effets'); await g.waitForTimeout(500); p = await etat(); ok('garder dans mes effets', /Gardé|gardés/.test(await msg()) && fs.existsSync(path.join(tmp, 'profil', 'effets', 'x-mes-effets.json')), await msg());
await g.click('text="OK"'); await g.locator('.tile', { hasText: 'Zed' }).click(); await g.waitForTimeout(300); await g.click('text="OK"'); await g.locator('.hd.lt', { hasText: 'En ligne' }).locator('text=Retirer').click(); await g.waitForTimeout(400); p = await etat(); ok("retirée, le montage garde l'effet", p.S.fx.some(f => f.type === 'x:en-ligne/z') && !!p.fxd['x:en-ligne/z'] && !(await g.locator('.tile', { hasText: 'Zed' }).count()));
await g.click('#mp'); await g.fill('#phrase', 'feu d\'artifice à 2 s'); await g.click('text=Monter sans IA'); p = await etat(); ok('effet par phrase', p.S.fx.some(f => f.type === 'x:zapcut/artifice' && f.t === 2)); await g.click('#mh');
await g.click('#tabs >> text=Vidéos'); await g.click('text=Tout effacer');

console.log('\n— Table de mixage');
await g.setInputFiles('#file', path.join(ici, 'voix.mp4')); await g.waitForTimeout(2500); await g.click('#tabs >> text=Son'); ok('une tranche par piste', await g.locator('.mix .tr').count() === 8);
const vu = k => g.evaluate(k => +(document.querySelector(`.vu[data-k=${k}] i`).style.transform.match(/[\d.]+/)?.[0] || 0), k), maxi = async k => { let m = 0; for (let i = 0; i < 12; i++) { m = Math.max(m, await vu(k)); await g.waitForTimeout(90); } return m; };
await g.evaluate(() => { const s = document.getElementById('scrub'); s.value = .5; s.dispatchEvent(new Event('input', { bubbles: true })); }); await g.click('#play'); await g.waitForTimeout(500); const fort = await maxi('V1'); await g.locator('#mix-V1').fill('0.1'); await g.waitForTimeout(150); const bas = await maxi('V1'); ok('le niveau suit la voix et le curseur', fort > .3 && bas < fort - .15, `${fort.toFixed(2)} puis ${bas.toFixed(2)}`);
await g.locator('[aria-label="Muet Vidéo"]').click(); await g.waitForTimeout(150); ok('muet', await maxi('V1') === 0); if (await g.getAttribute('#play', 'aria-label') === 'Pause') await g.click('#play');
p = await etat(); ok('mixage enregistré', p.S.mix.V1 === .1 && p.S.trk.V1m === 1); await g.click('text=Remettre à zéro'); await g.click('text=Baisser la musique quand on parle'); p = await etat(); ok('remise à zéro et musique baissée', !p.S.trk.V1m && !Object.keys(p.S.mix).length && p.S.duck === true);

console.log('\n— Sous-titres');
await a.evaluate(() => { globalThis.fetch = async () => new Response('faux modele', { headers: { 'content-length': '11' } }); });
await g.click('#tabs >> text=Texte'); await g.selectOption('#vxm', 'rapide'); await g.click('text=Télécharger et créer'); await g.waitForFunction(() => /pas le bon|manque/.test(document.getElementById('msg').textContent), null, { timeout: 15000 }).catch(() => {}); await g.waitForTimeout(500);
const vd = path.join(tmp, 'profil', 'voix'), reste = () => fs.existsSync(vd) ? fs.readdirSync(vd) : []; const moteur = (await g.evaluate(() => zapcut.voix.etat())).moteur;
ok('moteur présent', moteur); ok('IA falsifiée refusée et supprimée', /pas le bon/.test(await msg()) && reste().length === 0, await msg());
fs.mkdirSync(vd, { recursive: true }); fs.writeFileSync(path.join(vd, 'ggml-base-q5_1.bin'), 'x');
if (moteur) { await g.click('#tabs >> text=Son'); await g.click('#tabs >> text=Texte'); await g.click('text=/Télécharger et créer|Créer les sous-titres/'); await g.waitForFunction(() => /pas pu lire|démarré/.test(document.getElementById('msg').textContent), null, { timeout: 30000 }).catch(() => {}); ok('modèle abîmé : message clair', /pas pu lire/.test(await msg()), await msg()); }
await a.evaluate((_, V) => { const cp = process.getBuiltinModule('child_process'), fs = process.getBuiltinModule('fs'), { EventEmitter } = process.getBuiltinModule('events'); globalThis.vraiSpawn ??= cp.spawn;
  const phrases = ['Salut à tous , et bienvenue', "Aujourd'hui on teste", 'Il coupe les silences', '<img src=x onerror=alert(1)> à bientôt !'];
  cp.spawn = (e, args) => { const p = new EventEmitter(); p.stderr = new EventEmitter(); p.pid = process.pid; p.kill = () => setTimeout(() => p.emit('exit', null), 10); const w = fs.readFileSync(args[args.indexOf('-f') + 1]); let m = 0; for (let i = 44; i < w.length - 1; i += 2) m = Math.max(m, Math.abs(w.readInt16LE(i))); globalThis.entendu = { hz: w.readUInt32LE(24), s: (w.length - 44) / 32000, m, l: args[args.indexOf('-l') + 1] }; if (globalThis.lent) return p;
    const t = []; V.forEach(([d, f], k) => { const l = phrases[k].split(' '); l.forEach((x, i) => t.push({ offsets: { from: (d + (f - d) * i / l.length) * 1000, to: (d + (f - d) * (i + 1) / l.length) * 1000 }, text: ' ' + x })); }); t.push({ offsets: { from: 10000, to: 10200 }, text: ' inventé' }, { offsets: { from: 'x' }, text: 5 }, { text: '[_TT_]' });
    setTimeout(() => { p.stderr.emit('data', 'whisper_print_progress_callback: progress =  50%\n'); fs.writeFileSync(args[args.indexOf('-of') + 1] + '.json', JSON.stringify({ transcription: t })); p.emit('exit', 0); }, 200); return p; }; }, V.paroles);
await g.evaluate(() => document.getElementById('body').scrollTop = 0); await g.click('text=/Télécharger et créer|Créer les sous-titres/'); await g.waitForSelector('.sb'); p = await etat(); let st = p.S.texts.filter(t => t.mots); const texte = st.map(t => t.text).join(' ');
const ent = await a.evaluate(() => entendu); ok('son envoyé au moteur', ent.hz === 16000 && Math.abs(ent.s - V.duree) < .3 && ent.m > 10000 && ent.l === 'fr', `${ent.s.toFixed(1)} s`);
ok('sous-titres créés', st.length >= 4 && /Salut à tous, et bienvenue/.test(texte) && /bientôt\u00a0!/.test(texte), `${st.length} blocs`); ok('mot inventé dans un silence retiré', !/inventé/.test(texte)); ok('calés sur la voix', V.paroles.every(([d]) => st.some(t => Math.abs(t.t - d) < .15)));
ok('texte piégé inoffensif', !(await g.locator('#body .subs img').count()));
await g.locator('.sb input').first().fill('Bonjour tout le monde ici'); await g.click('text="Boîte"'); await g.click('text=MAJUSCULES'); p = await etat(); st = p.S.texts.filter(t => t.mots); ok('correction et style', st[0].mots.map(m => m[2]).join(' ') === 'Bonjour tout le monde ici' && p.S.sub.style === 'boite' && p.S.sub.maj === true);
await g.click('text="Phrases"'); p = await etat(); ok('regrouper en phrases', p.S.texts.filter(t => t.mots).length < st.length + 1 && p.S.sub.long);
await a.evaluate(({ dialog }, f) => { dialog.showSaveDialog = async () => ({ canceled: false, filePath: f }); }, path.join(tmp, 's.srt')); await g.click('text=Enregistrer en .srt'); await g.waitForTimeout(400); const sr = fs.readFileSync(path.join(tmp, 's.srt'), 'utf8'); ok('fichier .srt', /^1\r\n00:00:00,\d{3} --> 00:00:0\d,\d{3}\r\nBonjour/.test(sr));
const d0 = duree(p.S.clips), n0 = p.S.texts.length; await g.locator('.sb [aria-label="Couper ce passage de la vidéo"]').nth(1).click(); p = await etat(); ok('couper la vidéo depuis le texte', duree(p.S.clips) < d0 - .5 && p.S.texts.length === n0 - 1, `${d0.toFixed(1)} s -> ${duree(p.S.clips).toFixed(1)} s`);
await a.evaluate(() => { lent = true; }); await g.click('text="Refaire"'); await g.click('text=/Télécharger et créer|Créer les sous-titres/'); await g.waitForSelector('#vxbar'); await g.waitForTimeout(600); await g.click('text="Annuler"'); await g.waitForTimeout(500); ok('annuler', !(await g.isVisible('#vxbar')) && (await g.locator('.sb').count()) > 0, await msg()); ok('aucun son oublié sur le disque', !fs.readdirSync(os.tmpdir()).some(n => n.startsWith('zapcut-voix-')));
await a.evaluate(() => { lent = false; process.getBuiltinModule('child_process').spawn = vraiSpawn; });
if (process.env.ZAPCUT_VOIX) {
  await a.close(); fs.rmSync(vd, { recursive: true, force: true }); [a, g] = await lancer();
  const vrai = async (f, l, m) => { await g.click('#tabs >> text=Vidéos'); await g.click('text=Tout effacer'); await g.setInputFiles('#file', path.join(ici, f)); await g.waitForTimeout(3000); await g.click('#tabs >> text=Texte'); await g.selectOption('#vxm', m); await g.selectOption('#vxl', l); const t = Date.now(); await g.click('text=/Télécharger et créer|Créer les sous-titres/'); await g.waitForFunction(() => !document.getElementById('vxbar'), null, { timeout: 600000 }); await g.waitForTimeout(500); const q = await etat(); return [q.S.texts.filter(x => x.mots), ((Date.now() - t) / 1000).toFixed(0), await msg()]; };
  for (const m of ['rapide', 'precis']) { const [l, s, e] = await vrai('jfk.wav', 'en', m); const t = l.map(x => x.text).join(' '); ok(`vraie voix, vraie IA (${m})`, /ask not what your country can do for you/i.test(t.replace(/[,.;:]/g, '')), `${s} s : ${t || e}`); const w = l.flatMap(x => x.mots.map(k => [x.t + k[0], k[2]])), i = w.findIndex(k => /^ask/i.test(k[1])); ok('calée sur la voix', i >= 0 && Math.abs(w[i][0] - 3.4) < 1.2, `« ask » à ${w[i]?.[0].toFixed(2)} s`); }
  { const [l, s, e] = await vrai('voix.mp4', 'fr', 'precis'); console.log(`    français, voix de synthèse ancienne (${s} s) : ${l.map(x => x.text).join(' ') || e}`); ok('français : des mots reconnus', /silence|montage|vidéo|bient/i.test(l.map(x => x.text).join(' '))); }
}
await g.click('#tabs >> text=Vidéos'); await g.click('text=Tout effacer');

console.log('\n— Projet et export');
await g.setInputFiles('#file', path.join(ici, 'voix.mp4')); await g.waitForTimeout(2500); await g.click('text=Couper les silences'); await g.waitForTimeout(2000); p = await etat(); const avant = JSON.stringify(p.S.clips.map(x => [x.in, x.out])), attendu = duree(p.S.clips);
const proj = path.join(tmp, 'a.zapcut'); await a.evaluate(({ dialog }, f) => { dialog.showSaveDialog = async () => ({ canceled: false, filePath: f }); dialog.showOpenDialog = async () => ({ canceled: false, filePaths: [f] }); }, proj); await g.click('text=Enregistrer le projet'); await g.waitForTimeout(500); await g.click('text=Tout effacer'); await g.click('text=Ouvrir un projet'); await g.waitForTimeout(2500); p = await etat(); ok('enregistrer et rouvrir', JSON.stringify(p.S.clips.map(x => [x.in, x.out])) === avant);
const sortie = path.join(tmp, 'video.mp4'); await a.evaluate(({ session }, f) => { session.defaultSession.on('will-download', (e, i) => i.setSavePath(f)); }, sortie); await g.click('#export'); await g.waitForSelector('#dsave:visible', { timeout: 120000 }); await g.click('#dsave'); await g.waitForTimeout(2500); await g.click('#dx');
const o = fs.existsSync(sortie) ? fs.readFileSync(sortie) : Buffer.alloc(0); ok('vidéo exportée', o.length > 50000, `${(o.length / 1e6).toFixed(1)} Mo, image ${o.includes('avc1') ? 'H.264' : 'autre'}, son ${o.includes('mp4a') ? 'AAC' : o.includes('Opus') ? 'Opus' : 'aucun'}`); ok('image H.264', o.includes('avc1')); if (process.platform === 'win32') ok('son AAC', o.includes('mp4a'));
await g.click('text=Tout effacer'); await g.setInputFiles('#file', sortie); await g.waitForTimeout(3000); p = await etat(); ok('la vidéo exportée se relit', Math.abs(duree(p.S.clips) - attendu) < .8, `${duree(p.S.clips).toFixed(1)} s pour ${attendu.toFixed(1)} s attendues`);
await g.click('text=Couper les silences'); await g.waitForTimeout(2500); ok('elle contient bien le son', !/pas de voix/.test(await msg()), await msg());
const ext = await a.evaluate(() => dehors); ok('aucune connexion cachée', ext.filter(u => !/example\.com/.test(u)).length === 0, ext.length ? [...new Set(ext)].join(', ') : '');
await g.evaluate(() => { location.href = 'https://example.com'; }); await g.waitForTimeout(600); ok('impossible de quitter Zapcut', g.url().startsWith('zapcut://app/'));
await a.close(); [a, g] = await lancer(); ok('reprise du dernier montage', (await g.locator('.c .it').count()) > 0 && !(await g.isVisible('#hello'))); ok('bibliothèques retrouvées', (await g.locator('.lt h3').allInnerTexts()).includes('Mes effets')); ok('IA retrouvée au redémarrage', process.platform !== 'win32' || (await g.evaluate(() => zapcut.ai())).hasKey);
await g.click('#gear'); if (await g.isVisible('#sdel')) await g.click('#sdel'); await g.waitForTimeout(400); ok('effacer la clé', !(await g.evaluate(() => zapcut.ai())).hasKey && !fs.existsSync(conf)); await a.close();
fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 }); console.log(ko ? `\n${ko} problème(s)` : '\nTout est bon'); process.exit(ko ? 1 : 0);
