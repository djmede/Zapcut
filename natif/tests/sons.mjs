/* Le son, tiré du vrai code de app/index.html : node natif/tests/sons.mjs (après npm ci).
   musique/*.flac : les trois musiques, livrées avec le natif (faites une seule fois, à supprimer pour les refaire).
   tests/ref/son-N.f32 : le son de chaque scène de sons.json, sorti de la vraie table de mixage. À relancer si app/index.html change. */
import { _electron } from 'playwright-core'; import { createRequire } from 'module'; import { execFileSync } from 'child_process'; import fs from 'fs'; import os from 'os'; import path from 'path'; import { fileURLToPath } from 'url';
const ici = path.dirname(fileURLToPath(import.meta.url)), racine = path.join(ici, '..', '..'), ref = path.join(ici, 'ref'), mus = path.join(ici, '..', 'musique'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-son-')), H = 48000;
const ff = (...a) => execFileSync(path.join(ici, '..', 'ffmpeg', 'bin', 'ffmpeg.exe'), ['-hide_banner', '-loglevel', 'error', '-y', ...a]);
fs.mkdirSync(ref, { recursive: true }); fs.mkdirSync(mus, { recursive: true });

/* Sources d'essai, sans hasard : des « phrases » de 0,6 s suivies de blancs, et un son continu. */
const wav = (nom, d, canaux, f) => { const n = d * H, b = Buffer.alloc(44 + n * canaux * 2); b.write('RIFF', 0); b.writeUInt32LE(36 + n * canaux * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(canaux, 22); b.writeUInt32LE(H, 24); b.writeUInt32LE(H * canaux * 2, 28); b.writeUInt16LE(canaux * 2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * canaux * 2, 40);
  for (let i = 0; i < n; i++) for (let c = 0; c < canaux; c++) b.writeInt16LE(Math.round(f(i / H, c) * 32767), 44 + (i * canaux + c) * 2); const o = path.join(ref, nom); fs.writeFileSync(o, b); return o; };
const S1 = wav('s1.wav', 8, 2, (t, c) => (t % 1.6 < .6 ? .5 : 0) * Math.sin(2 * Math.PI * (c ? 330 : 220) * t) * (1 - .3 * Math.sin(7 * t))), S3 = wav('s3.wav', 6, 1, t => .4 * Math.sin(2 * Math.PI * (440 + 40 * t) * t));
wav('ton.wav', 6, 1, t => .4 * Math.sin(2 * Math.PI * 300 * t));
ff('-f', 'lavfi', '-i', 'color=s=64x64:r=30:d=8', '-i', S1, '-c:v', 'mpeg4', '-c:a', 'pcm_s16le', path.join(ref, 's1.mov'));

const c = (o = {}) => ({ src: 's1', in: 0, out: 5, speed: 1, vol: 1, ...o }), son = (o = {}) => ({ src: 's3', t: 0, in: 0, out: 3, speed: 1, vol: 1, n: 1, ...o }), fx = (type, t, power = 1, d = 2) => ({ type, t, d, power, seed: 5 });
const cas = [
  ['un plan avec fondus', { clips: [c({ fi: 1, fo: .8, vol: .7 })] }], ['plans coupés', { clips: [c({ in: 1, out: 2.3 }), c({ in: 4.5, out: 5.2, vol: .4 }), c({ in: .2, out: 1.9 })] }],
  ['incrustations', { clips: [c()], over: [son({ src: 's1', t: .5, in: 1.5, out: 4, vol: 1.2, fi: .5 }), son({ src: 's1', t: 2, in: 0, out: 2, n: 2 })], trk: { V3m: 1 } }], ['pistes son', { clips: [c({ vol: 0 })], aud: [son({ t: .3, fi: .7, fo: .5 }), son({ t: 1.5, in: 2, out: 5, n: 2, vol: .6 })], mix: { A1: .5, A2: 1.2 } }],
  ['musique énergie', { clips: [c({ vol: 0 })], music: 'energie' }], ['musique calme', { clips: [c({ vol: 0 })], music: 'calme', mvol: 1.1 }], ['musique suspense', { clips: [c({ vol: 0, out: 8 })], music: 'suspense' }], ['musique baissée quand on parle', { clips: [c({ out: 8 })], music: 'calme', duck: true }], ['musique muette', { clips: [c()], music: 'energie', trk: { Mm: 1 } }],
  ['trop fort', { clips: [c()], aud: [son({ vol: 1.5 }), son({ vol: 1.5, n: 2 })], music: 'energie', mvol: 1.5, mix: { V1: 1.5, A1: 1.5, A2: 1.5, G: 1.5 } }], ['départ au milieu', { clips: [c({ fo: 1 })], aud: [son({ t: .5 })], music: 'energie' }, 1.3],
  ...['explosion', 'eclair', 'choc', 'secousse', 'glitch', 'etincelles'].map(k => [`bruitage ${k}`, { clips: [c({ vol: 0, out: 3 })], fx: [fx(k, .5, k === 'choc' ? .5 : 1.6)] }]), ['effet de bibliothèque', { clips: [c({ vol: 0, out: 4 })], fx: [fx('x:essai/bruits', .5)] }], ['effets cachés', { clips: [c({ out: 2 })], fx: [fx('explosion', .5)], trk: { FXh: 1 } }]
].map(([nom, S, depart = 0]) => ({ nom, depart, S: { v: 1, duck: false, hd: false, music: 'aucune', mvol: .6, over: [], aud: [], fx: [], texts: [], trk: {}, mix: {}, ...S } }));
const lib = { id: 'essai', nom: 'Essai', effets: [{ id: 'bruits', nom: 'Bruits', duree: 2, couches: [{ type: 'son', son: 'choc', debut: .25 }, { type: 'effet', effet: 'explosion', quand: 1, duree: 1.4 }] }] };

const app = await _electron.launch({ executablePath: createRequire(import.meta.url)('electron'), args: [`--user-data-dir=${tmp}/profil`, racine] }), g = await app.firstWindow(); await g.waitForLoadState();
const page = fs.readFileSync(path.join(racine, 'app', 'index.html'), 'utf8').replace(/\r\n/g, '\n'), bout = (x, y) => { const i = page.indexOf(x), j = page.indexOf(y, i); if (i < 0 || j < 0) throw Error('Le code du son a changé de place dans app/index.html'); return page.slice(i, j); };
const code = bout('const $=i=>', '/* Chaque vidéo incrustée') + bout('let AC,master', '/* ---------- lecture'), dans = f => g.evaluate(`(async()=>{${code};let token=0;${f}})()`);
await g.evaluate(`window.b64=(u)=>{let s='';for(let i=0;i<u.length;i+=32768)s+=String.fromCharCode(...u.subarray(i,i+32768));return btoa(s)};window.oct=s=>Uint8Array.from(atob(s),x=>x.charCodeAt(0)).buffer;1`);
for (const k of ['energie', 'calme', 'suspense']) { const f = path.join(mus, k + '.flac'); if (fs.existsSync(f)) continue;
  const brut = path.join(tmp, k); fs.writeFileSync(brut, Buffer.from(await dans(`const m=await music('${k}'),x=m.getChannelData(0),y=m.getChannelData(1),o=new Float32Array(x.length*2);for(let i=0;i<x.length;i++){o[i*2]=x[i];o[i*2+1]=y[i]}return b64(new Uint8Array(o.buffer))`), 'base64'));
  /* La musique dépasse parfois 1 : elle est rangée à moitié de son volume, et Mixeur.cs la remonte. */
  ff('-f', 'f32le', '-ar', '44100', '-ac', '2', '-i', brut, '-af', 'volume=0.5', '-sample_fmt', 's32', '-bits_per_raw_sample', '24', f); }
const b64 = f => fs.readFileSync(f).toString('base64');
await dans(`const[s1,s3,...m]=${JSON.stringify([S1, S3, ...['energie', 'calme', 'suspense'].map(k => path.join(mus, k + '.flac'))].map(b64))};const d=x=>new OfflineAudioContext(2,1,48000).decodeAudioData(oct(x));SRC.s1={kind:'video',dur:8,buf0:await d(s1),el:{pause(){}}};SRC.s3={kind:'audio',dur:6,buf:await d(s3)};
  for(const[i,k]of['energie','calme','suspense'].entries()){const b=await d(m[i]);for(let c=0;c<2;c++){const x=b.getChannelData(c);for(let j=0;j<x.length;j++)x[j]*=2}mbuf[k]=b}
  const e=${JSON.stringify(lib.effets[0])};FX['x:essai/bruits']={n:'Bruits',d:2,c:e.couches};window.essaiSon=async q=>{const old=window.AudioContext,st=window.setTimeout;S={...S,...q.S};for(const l of['clips','over','aud','fx'])S[l]=S[l].map((o,i)=>({id:i+1+l.length*100,...o}));T=q.depart;
    const D=dur()-T,N0=24576,N=N0+Math.ceil(D*48000),o=new OfflineAudioContext(2,N,48000);o.resume0=o.resume.bind(o);o.resume=async()=>{};o.createMediaStreamDestination=()=>o.createGain();window.AudioContext=function(){return o};AC=null;SRC.s1.kind='x';audio();SRC.s1.kind='video';if(!AC)return'KO';const att=[];window.setTimeout=(f,w)=>att.push([T+w/1000,f]);playing=true;const T0=T,vs=[];
    const pose=(c,t,bus)=>{const L=len(c);if(t+L<=T0||SRC[c.src].kind!=='video')return;const n=o.createBufferSource(),g=o.createGain(),p=Math.max(0,T0-t);n.buffer=SRC.s1.buf0;n.connect(g).connect(BUS[bus].g);n.start(o.currentTime+Math.max(0,t-T0),c.in+p,L-p);vs.push([c,t,g])};const partir=()=>{let s=0;for(const c of S.clips){pose(c,s,'V1');s+=len(c)}for(const c of S.over)pose(c,c.t,'V'+((c.n||1)+1))};
    const tour=(a,b)=>{for(const[c,t,g]of vs)g.gain.value=(c.vol??1)*clamp(fade(c,T-t),0,1);if(!S.trk.FXh)for(const f of S.fx)if(f.t>=a&&f.t<b)sfx(f);for(let i=0;i<att.length;i++)if(att[i][0]<=T)att.splice(i--,1)[0][1]();doser()};
    const pas=768;await music(S.music);/* une demi-seconde de silence : le limiteur se règle, comme dans l'appli déjà ouverte */
    for(let i=N0;i<N;i+=pas)o.suspend(i/48000).then(async()=>{T=T0+(i-N0)/48000;if(i===N0){partir();await musPlay()}tour(T,T+pas/48000);o.resume0()});
    const b=await o.startRendering();playing=false;window.setTimeout=st;window.AudioContext=old;const x=b.getChannelData(0),y=b.getChannelData(1),f=new Float32Array((N-N0)*2);for(let i=N0;i<N;i++){f[(i-N0)*2]=x[i];f[(i-N0)*2+1]=y[i]}return b64(new Uint8Array(f.buffer))};1`);
for (const [i, q] of cas.entries()) {
  /* Les vraies fonctions tournent dans un contexte hors ligne, réveillé 60 fois par seconde comme la vraie boucle. */
  const r = await g.evaluate(`essaiSon(${JSON.stringify(q)})`);

  if (r === 'KO') throw Error('La table de mixage a changé dans app/index.html'); fs.writeFileSync(path.join(ref, `son-${i}.f32`), Buffer.from(r, 'base64')); }
await app.close(); fs.writeFileSync(path.join(ref, 'sons.json'), JSON.stringify({ lib, cas })); fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 5 });
console.log(cas.length, 'sons de référence,', fs.readdirSync(mus).map(f => `${f} ${fs.statSync(path.join(mus, f)).size >> 10} Ko`).join(', '));
