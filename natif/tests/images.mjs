/* Références tirées du vrai code de app/index.html : node natif/tests/images.mjs (après npm ci).
   ref/cas.json : les scènes, ref/N.png : leur image, ref/projets.json : ce que Zapcut garde de projets et bibliothèques, piégés ou non.
   L'essai du natif doit retrouver la même chose. À relancer si app/index.html change. */
import { _electron } from 'playwright-core'; import { createRequire } from 'module'; import fs from 'fs'; import os from 'os'; import path from 'path'; import { fileURLToPath } from 'url';
const ici = path.dirname(fileURLToPath(import.meta.url)), racine = path.join(ici, '..', '..'), ref = path.join(ici, 'ref'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-ref-'));
const lire = f => fs.readFileSync(path.join(racine, f), 'utf8').replace(/\r\n/g, '\n');
const page = lire('app/index.html'), a = page.indexOf('const $=i=>'), b = page.indexOf('/* Chaque vidéo incrustée'), base = JSON.parse(lire('app/effets/base.json')), modele = JSON.parse(lire('app/effets/modele.json'));
if (a < 0 || b < a) throw Error('Le code du dessin a changé de place dans app/index.html');

/* Une bibliothèque qui passe par toutes les formes, tous les départs et toutes les fusions. */
const formes = ['rond', 'carre', 'trait', 'etoile', 'coeur', 'halo', 'bulle', 'petale', 'eclat', 'trainee'], dep = ['point', 'haut', 'bas', 'partout', 'cotes'], fus = ['normal', 'lumiere', 'ecran', 'produit'];
const essai = { id: 'essai', nom: 'Essai', effets: [...formes.map((forme, i) => ({ id: 'f-' + forme, nom: forme, duree: 2, couches: [{ type: 'particules', forme, nombre: 90, depuis: dep[i % 5], fusion: fus[i % 4], couleurs: ['#ff6f4e', '#ffd27a', '#8fd8e8'], taille: [14, 60], tourne: 90, gravite: 200, balance: 20, opacite: [[0, 1], [1, .4]], rafale: i % 3 === 0 }] })),
  { id: 'couches', nom: 'Couches', duree: 2, couches: [{ type: 'halo', couleur: '#3aa8ff', x: [0, 1], y: .3, rayon: [.1, .8], fusion: 'lumiere' }, { type: 'barres', taille: [0, .2], sens: 'vertical', couleur: '#112233' }, { type: 'vignette', couleur: '#330022' }, { type: 'anneau', rayon: [.1, .6], epaisseur: 30 }, { type: 'couleur', couleur: '#22ff88', opacite: .2, fusion: 'produit' }, { type: 'effet', effet: 'explosion', quand: .3, duree: 1.4, force: 1.2, x: .3, y: .5 }, { type: 'effet', effet: 'glitch', quand: 1, duree: .5 }, { type: 'camera', zoom: [1, 1.4], rotation: [0, 12], secousse: .4 }] }] };
const D = { ...Object.fromEntries(['explosion:1.9:.3', 'eclair:.7:.12', 'choc:.8:.3', 'zoom:1:.5', 'secousse:.7:.1', 'flash:.4:.1', 'glitch:.7:.2', 'vitesse:1.2:.5', 'etincelles:1.4:.45', 'confettis:2.5:.9', 'neige:4:2', 'fumee:3:1.4', 'vhs:3:1', 'fondu:1:.32'].map(x => { const [k, d, p] = x.split(':'); return [k, [+d, +p]]; })) };
const cas = [], C = (nom, t, S, w = 640, h = 360) => cas.push({ nom, t, w, h, S: { clips: [{ id: 1, src: 'demo', in: 1, out: 7, speed: 1 }], over: [], aud: [], trk: {}, mix: {}, fx: [], texts: [], look: 'aucun', sub: { style: 'surligne', color: '#ffd27a', size: 1, y: .78, maj: false, long: false }, ...S } });
const fx = (type, d, o = {}) => ({ id: 4321, seed: 98765, type, t: 0, d, power: 1, x: .5, y: .6, ...o });
for (const [k, [d, p]] of Object.entries(D)) for (const t of [p, d * .15, d * .75]) C(`effet ${k} à ${t.toFixed(2)} s`, t, { fx: [fx(k, d)] });
for (const l of [base, modele, essai]) for (const e of l.effets) for (const q of [e.apercu ?? .5, .8]) C(`effet x:${l.id}/${e.id} à ${q}`, e.duree * q, { fx: [fx(`x:${l.id}/${e.id}`, e.duree)] });
C('deux effets, force 1,7', .4, { fx: [fx('explosion', 1.9, { power: 1.7, x: .2 }), fx('zoom', 1, { x: .8, y: .2, power: 1.4 }), fx('vhs', 3)] });
for (const look of ['cinema', 'chaud', 'froid', 'nb', 'retro']) { C(`couleur ${look}`, 2, { look }); C(`couleur ${look}, vertical`, 2, { look }, 360, 640); }
const tx = o => ({ id: 7, text: 'Bonjour à tous', t: 0, d: 2, style: 'impact', x: .5, y: .5, size: 1, color: '#ffffff', ...o });
for (const style of ['impact', 'doux', 'machine', 'secoue']) for (const t of [.12, 1, 1.9]) C(`texte ${style} à ${t} s`, t, { texts: [tx({ style })] });
C('texte long', 1, { texts: [tx({ text: "Voilà une phrase bien trop longue pour tenir sur une ligne\net l'autre œuvre", size: .7, color: '#ffd27a' })] });
C('texte mot géant', 1, { texts: [tx({ text: 'Anticonstitutionnellement', size: 2 })] });
C('texte animé', .7, { texts: [tx({ kf: [{ p: 0, x: .2, y: .2, z: .5, r: 0, o: 0 }, { p: 1, x: .7, y: .6, z: 1.2, r: 20, o: 1 }] })] });
C('texte emoji', 1, { texts: [tx({ text: 'Top 🔥 merci' })] });
const mots = [[0, .4, 'Salut'], [.4, .7, 'à'], [.7, 1.1, 'tous,'], [1.1, 1.6, 'bienvenue'], [1.6, 2, 'ici\u00a0!']];
for (const style of ['surligne', 'boite', 'mot', 'simple']) for (const t of [.46, 1.3]) C(`sous-titre ${style} à ${t} s`, t, { sub: { style, color: '#ffd27a', size: 1, y: .78, maj: false, long: false }, texts: [tx({ mots })] });
C('sous-titre majuscules, phrases', 1.3, { sub: { style: 'boite', color: '#8fd8e8', size: 1.4, y: .9, maj: true, long: true }, texts: [tx({ mots: [...mots, ...mots.map(m => [m[0], m[1], m[2] + 'x'])] })] });
const pl = (o, t = 1, S = {}, ...f) => C(`plan ${JSON.stringify(o).replace(/"/g, '')}`, t, { clips: [{ id: 1, src: 's1', in: 0, out: 4, speed: 1, ...o }], ...S }, ...f);
for (const o of [{}, { fit: 'entier' }, { flip: true }, { rot: 1 }, { rot: 3, fit: 'entier' }, { lu: 1.4, co: 1.3, sa: .4 }, { lu: .6, sa: 2 }, { fl: 12 }, { op: .5, x: .3, y: .7, z: .6, r: 25 }, { fi: 2, fo: 1 }, { shape: 'rond', fit: 'entier' }, { kf: [{ p: 0, x: .5, y: .5, z: 1, r: 0, o: 1 }, { p: 2, x: .8, y: .3, z: 2, r: -30, o: .6 }] }]) pl(o);
const ov = (o, n) => ({ id: 20 + n, src: 's1', t: 0, in: 0, out: 3, speed: 1, n, z: .5, ...o });
C('incrustations', 1, { over: [ov({ x: .25, y: .3, shape: 'arrondi', r: 10 }, 2), ov({ x: .7, y: .6, bm: 'ecran' }, 1), ov({ x: .5, y: .5, z: .4, bm: 'produit', src: 'demo', fl: 6 }, 2)] });
C('pistes cachées', 1, { trk: { V1h: 1, V3h: 1 }, over: [ov({ x: .25 }, 2), ov({ x: .7 }, 1)] });
C('flou pendant un zoom', .5, { clips: [{ id: 1, src: 's1', in: 0, out: 4, speed: 1, fl: 10, r: 15 }], fx: [fx('zoom', 1)] });
C('vide après la fin', 9, {});

/* Projets : ce que restore() garde, à partir de fichiers normaux et piégés. */
const plein = { ratio: '9:16', look: 'nb', music: 'calme', mvol: .3, hd: true, duck: true, trk: { V1m: 1, Th: 'oui', faux: 1 }, mix: { V1: .4, A1: 9, M: .2, constructor: 5 }, sub: { style: 'boite', color: '#aabbcc', size: 1.2, y: .5, maj: true, long: true },
  clips: [{ src: 's1', in: 1, out: 5, speed: 2, vol: .5, fit: 'entier', flip: true, rot: 2, lu: 1.2, fi: .5, kf: [{ p: 2, x: .1 }, { p: 1, z: 3 }] }, { src: 'demo', in: 0, out: 3, speed: 1, vol: 1 }, { src: 's2', in: 0, out: 3 }], over: [{ src: 's1', t: 2, in: 0, out: 2, n: 2, bm: 'ecran', shape: 'rond' }, { src: 's2', t: 1, in: 0, out: 500 }], aud: [{ src: 's3', t: 1, in: 0, out: 4, speed: 3, n: 2 }],
  fx: [{ type: 'explosion', t: 1, d: 1.9, power: 1.2, x: .2, y: .3, seed: 77 }, { type: 'x:perso/a', t: 2, d: 2, power: 1, id: 9 }], texts: [{ text: 'Titre', t: 1, d: 2, style: 'doux', color: '#ff0000', x: .4, y: .2, size: 1.1 }, { text: 'a b', mots: [[0, 1, 'a'], [1, 2, 'b']], t: 3, d: 2 }] };
const faux = [null, 5, 'x', '', '3', true, {}, 1e308, -7, '__proto__'], clesPlan = ['in', 'out', 'speed', 'vol', 't', 'n', 'x', 'y', 'z', 'r', 'op', 'lu', 'fl', 'fi', 'rot', 'flip', 'shape', 'bm', 'fit', 'kf'], clesFx = ['t', 'd', 'power', 'x', 'y', 'seed', 'tr'], clesTx = ['text', 't', 'd', 'style', 'size', 'color', 'mots', 'op'];
const pieges = [plein, { ratio: 'constructor', look: '__proto__', music: 'toString', clips: [{ src: 'constructor' }, { src: 's1', in: 'x' }, null, 4], over: 5, aud: {}, fx: [{ type: 'constructor' }, { type: 'zoom', t: 'NaN' }, 3], texts: [{ text: '' }, { text: 12 }, { text: 'é'.repeat(300) }], sub: 4, trk: 'x', mix: [] }, { clips: 'x' },
  ...faux.map(v => ({ clips: clesPlan.map(k => ({ src: 's1', [k]: v })), over: clesPlan.map(k => ({ src: 's1', [k]: v })), aud: clesPlan.map(k => ({ src: 's3', [k]: v })), fx: clesFx.map(k => ({ type: 'choc', ...(k === 'seed' ? {} : { seed: 3 }), [k]: v })), texts: clesTx.map(k => ({ text: 'x', [k]: v })), hd: v, duck: v, mvol: v, sub: { size: v, y: v, color: v, style: v, maj: v }, mix: { V1: v }, trk: { Th: v } }))].map(S => ({ v: 1, S, fxd: { 'x:perso/a': { nom: 'A', duree: 2, couches: [{ type: 'halo' }] }, 'x:../x': { couches: [{ type: 'halo' }] }, constructor: 5, 'x:perso/vide': { couches: [] } }, src: { s1: {}, s2: {}, s3: {}, s4: { name: 'perdu', path: 'C:\\absent.mp4' }, pirate: {} } }));
const lourd = { type: 'particules', nombre: 1e9, taille: [1e9, -5], vitesse: 'x', emoji: '<img src=x onerror=alert(1)>', couleurs: ['red;}', 5, '#ABCDEF'], vie: [null, 3] };
const champs = ['zoom', 'secousse', 'rotation', 'couleur', 'opacite', 'x', 'y', 'rayon', 'epaisseur', 'taille', 'sens', 'force', 'son', 'effet', 'quand', 'duree', 'nombre', 'forme', 'emoji', 'couleurs', 'depuis', 'angle', 'vitesse', 'vie', 'rafale', 'debut', 'fin', 'fusion'], types = ['camera', 'couleur', 'halo', 'anneau', 'barres', 'vignette', 'decalage', 'son', 'effet', 'particules', 'constructor', null];
const vals = [null, 5, -1, 'x', '', true, [], [1], [2, 1], [[0, 1], [.5, 'x'], [1, 2]], [[1, 0], [0, 5], 3], {}, ' \u202e👨‍👩‍👧 zed ', 1e300], effets = [base.effets[0], modele.effets[0], null, 5, {}, { couches: Array(16).fill(lourd) }, { id: 'A b', nom: '<b>x</b>', duree: 1e9, apercu: 'x', place: 1, couches: [lourd] }, ...types.flatMap(type => vals.map((v, i) => ({ id: 'e' + i, nom: v, couches: champs.reduce((l, k, j) => (l[j / 2 | 0] = { type, son: 'choc', effet: 'zoom', ...l[j / 2 | 0], [k]: v }, l), []) })))];

const app = await _electron.launch({ executablePath: createRequire(import.meta.url)('electron'), args: [`--user-data-dir=${tmp}`, racine] }), g = await app.firstWindow(); await g.evaluate(() => document.fonts.ready.then(() => Promise.all([400, 500, 700, 900].map(n => document.fonts.load(`${n} 20px Rubik`)))));
const restore = page.slice(page.indexOf('async function restore('), page.indexOf("past=[];future=[];sel=null;T=0;size();seekVideo();all();toast(lost")), num = ['num', 'MUS'].map(k => page.match(new RegExp('^const ' + k + '=.*$', 'm'))[0]).join('\n') + '\nconst VOIES=' + page.match(/const VOIES=(\{.*?\})/)[1];
const r = await g.evaluate(`(async()=>{${page.slice(a, b)};const ovEl=o=>SRC[o.src].el;${num};
  const im=mk(400,600),q=im.getContext('2d');q.drawImage(drawDemo(3),-370,-120);q.fillStyle='#e33';q.fillRect(0,0,60,60);SRC.s1={kind:'image',el:im,w:400,h:600,dur:15};
  for(const l of ${JSON.stringify([base, modele, essai])})biblio(l);
  const images=${JSON.stringify(cas)}.map(k=>{S=k.S;T=k.t;const c=mk(k.w,k.h),x=c.getContext('2d',{willReadFrequently:true});compose(x,k.w,k.h,base,S.fx,S.texts,S.look,T);return c.toDataURL('image/png')});
  const effets=${JSON.stringify(effets)}.map(effet);
  const projets=[];for(const p of ${JSON.stringify(pieges)}){for(const k in SRC)if(k!=='demo')delete SRC[k];const stop=()=>{},toast=()=>{},mbuf={},audio=()=>{};let persoPath=null;const load=async(m,k)=>{SRC[k]={s1:{kind:'video',dur:20},s2:{kind:'image',dur:15},s3:{kind:'audio',dur:10}}[k]};
    ${restore}};await restore({project:p,media:{s1:{},s2:{},s3:{}}});projets.push({S,perdus:lost0})}
  return {image:im.toDataURL('image/png'),images,effets,projets}})()`.replace("const lost=[]", "const lost=lost0=[]").replace('let persoPath=null;', 'let persoPath=null,lost0;'));
await app.close(); fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 }); fs.rmSync(ref, { recursive: true, force: true }); fs.mkdirSync(ref);
const png = (n, u) => fs.writeFileSync(path.join(ref, n + '.png'), Buffer.from(u.split(',')[1], 'base64')); png('image', r.image); r.images.forEach((u, i) => png(i, u));
fs.writeFileSync(path.join(ref, 'cas.json'), JSON.stringify({ libs: [base, modele, essai], cas })); fs.writeFileSync(path.join(ref, 'projets.json'), JSON.stringify({ effets: effets.map((e, i) => [e, r.effets[i]]), projets: pieges.map((p, i) => [p, r.projets[i]]) }));
console.log(cas.length, 'images,', effets.length, 'effets,', pieges.length, 'projets');
