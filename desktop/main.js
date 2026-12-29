const { app, BrowserWindow, ipcMain, dialog, protocol, safeStorage, shell, session } = require('electron');
const path = require('path'), fs = require('fs'), crypto = require('crypto'), os = require('os'), cp = require('child_process'), { Readable } = require('stream');

const SMOKE = process.argv.includes('--smoke-test'), UPTEST = process.argv.includes('--update-test');
const ORIGIN = 'zapcut://app';
const TYPES = { mp4: 'video/mp4', m4v: 'video/mp4', mov: 'video/quicktime', webm: 'video/webm', mkv: 'video/x-matroska', avi: 'video/x-msvideo', ogv: 'video/ogg',
  jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', webp: 'image/webp', gif: 'image/gif', bmp: 'image/bmp', avif: 'image/avif',
  mp3: 'audio/mpeg', wav: 'audio/wav', m4a: 'audio/mp4', aac: 'audio/aac', ogg: 'audio/ogg', flac: 'audio/flac', opus: 'audio/ogg' };
const typeOf = p => TYPES[path.extname(p).slice(1).toLowerCase()];
/* Seul le script livré avec Zapcut peut s'exécuter : son empreinte est inscrite dans la règle. Aucun accès à internet depuis la page. */
const csp = hash => `default-src 'none'; script-src 'sha256-${hash}'; style-src 'unsafe-inline'; font-src 'self'; img-src 'self' data: blob:; media-src 'self' blob:; connect-src 'self' blob:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`;
const FONTS = new Set(['/polices/rubik-400.woff2', '/polices/rubik-500.woff2', '/polices/rubik-700.woff2', '/polices/rubik-900.woff2']);

protocol.registerSchemesAsPrivileged([{ scheme: 'zapcut', privileges: { standard: true, secure: true, supportFetchAPI: true, stream: true } }]);
let win;

/* Fichiers choisis par la personne : la page ne reçoit qu'un numéro, jamais un accès libre au disque. */
const media = new Map([['exemple', path.join(__dirname, '..', 'app', 'exemple.mp4')]]);
function register(p) {
  if (typeof p !== 'string' || !path.isAbsolute(p) || !typeOf(p)) return null;
  for (const [k, v] of media) if (v === p) return { url: `${ORIGIN}/media/${k}`, type: typeOf(p) };
  const k = String(media.size + 1);
  media.set(k, p);
  return { url: `${ORIGIN}/media/${k}`, type: typeOf(p) };
}
async function serve(req) {
  const u = new URL(req.url);
  if (u.host !== 'app') return new Response(null, { status: 404 });
  if (u.pathname === '/' || u.pathname === '/index.html') {
    const html = (await fs.promises.readFile(path.join(__dirname, '..', 'app', 'index.html'), 'utf8')).replace(/\r\n/g, '\n');
    const js = html.slice(html.indexOf('<script>') + 8, html.lastIndexOf('</script>'));
    return new Response(html, { headers: { 'content-type': 'text/html; charset=utf-8', 'x-content-type-options': 'nosniff', 'content-security-policy': csp(crypto.createHash('sha256').update(js, 'utf8').digest('base64')) } });
  }
  if (FONTS.has(u.pathname)) return new Response(await fs.promises.readFile(path.join(__dirname, '..', 'app', u.pathname)), { headers: { 'content-type': 'font/woff2' } });
  const file = u.pathname.startsWith('/media/') && media.get(u.pathname.slice(7));
  if (!file) return new Response(null, { status: 404 });
  let size;
  try { size = (await fs.promises.stat(file)).size; } catch { return new Response(null, { status: 404 }); }
  const headers = { 'content-type': typeOf(file), 'accept-ranges': 'bytes' };
  const m = /^bytes=(\d*)-(\d*)$/.exec(req.headers.get('range') || '');
  let start = 0, end = size - 1, status = 200;
  if (m && (m[1] || m[2])) {
    if (m[1]) { start = +m[1]; if (m[2]) end = Math.min(+m[2], end); } else start = Math.max(0, size - +m[2]);
    if (start > end) return new Response(null, { status: 416, headers: { 'content-range': `bytes */${size}` } });
    status = 206;
    headers['content-range'] = `bytes ${start}-${end}/${size}`;
  }
  headers['content-length'] = String(end - start + 1);
  return new Response(size ? Readable.toWeb(fs.createReadStream(file, { start, end })) : null, { status, headers });
}

/* Réglages de l'IA : la clé est chiffrée par le système et ne repart jamais vers la page. */
const conf = () => path.join(app.getPath('userData'), 'ia.json'), auto = () => path.join(app.getPath('userData'), 'dernier-projet.json');
const readJSON = f => { try { return JSON.parse(fs.readFileSync(f, 'utf8')); } catch { return null; } };
function writeSafe(f, s) { fs.writeFileSync(f + '.tmp', s); fs.renameSync(f + '.tmp', f); }
let ai = null;
function getAI() {
  if (ai) return ai;
  const c = readJSON(conf());
  ai = { provider: '', model: '', key: '' };
  if (c && NAMES[c.provider]) try { ai = { provider: c.provider, model: String(c.model || ''), key: safeStorage.decryptString(Buffer.from(c.key, 'base64')) }; } catch {}
  return ai;
}
const NAMES = Object.assign(Object.create(null), { anthropic: 'Claude', openai: 'ChatGPT', gemini: 'Gemini', mistral: 'Mistral', openrouter: 'OpenRouter' });
const pub = () => { const a = getAI(); return { provider: a.provider, model: a.model, hasKey: !!a.key }; };
async function call(url, headers, body) {
  let r;
  try { r = await fetch(url, { method: body ? 'POST' : 'GET', headers: { ...headers, ...(body ? { 'content-type': 'application/json' } : {}) }, body: body && JSON.stringify(body), redirect: 'error', signal: AbortSignal.timeout(180000) }); }
  catch { throw Error("Impossible de joindre l'IA. Vérifie ta connexion internet."); }
  if (r.ok) return r.json();
  const t = await r.text();
  let d = ''; try { const j = JSON.parse(t); d = String(j.error?.message || j.message || ''); } catch {}
  if (r.status === 402) throw Error("Crédit insuffisant chez ton fournisseur d'IA. Choisis un modèle gratuit ou recharge ton compte.");
  if (r.status === 401 || r.status === 403 || /api key/i.test(d)) throw Error("Cette clé est refusée. Vérifie-la dans les réglages.");
  if (r.status === 413) throw Error("Trop d'images pour cette IA. Essaie avec moins de vidéos.");
  if (r.status >= 500) throw Error("L'IA est surchargée ou en panne. Réessaie dans quelques minutes.");
  if (r.status === 429) throw Error("Limite ou crédit atteint chez ton fournisseur d'IA.");
  throw Error(`L'IA a répondu une erreur (${r.status}). ${d.slice(0, 120)}`);
}
const H = { anthropic: k => ({ 'x-api-key': k, 'anthropic-version': '2023-06-01' }), openai: k => ({ authorization: `Bearer ${k}` }), gemini: k => ({ 'x-goog-api-key': k }), mistral: k => ({ authorization: `Bearer ${k}` }), openrouter: k => ({ authorization: `Bearer ${k}`, 'x-title': 'Zapcut' }) };
const CHAT = { openai: 'https://api.openai.com/v1/chat/completions', mistral: 'https://api.mistral.ai/v1/chat/completions', openrouter: 'https://openrouter.ai/api/v1/chat/completions' };
async function models(provider, key) {
  if (provider === 'anthropic') return (await call('https://api.anthropic.com/v1/models?limit=50', H.anthropic(key))).data.map(m => ({ id: m.id, name: m.display_name || m.id }));
  if (provider === 'openai') return (await call('https://api.openai.com/v1/models', H.openai(key))).data.filter(m => /^(gpt|o\d|chatgpt)/.test(m.id) && !/audio|realtime|image|tts|transcribe|search|instruct|codex|-pro|3\.5/.test(m.id)).sort((a, b) => b.created - a.created).map(m => ({ id: m.id, name: m.id }));
  if (provider === 'mistral') {
    const seen = new Set();
    return (await call('https://api.mistral.ai/v1/models', H.mistral(key))).data.filter(m => m.capabilities?.completion_chat && m.capabilities?.vision && !m.archived && !m.deprecation && !seen.has(m.id) && seen.add(m.id)).sort((a, b) => /latest/.test(b.id) - /latest/.test(a.id)).map(m => ({ id: m.id, name: m.id }));
  }
  if (provider === 'openrouter') {
    await call('https://openrouter.ai/api/v1/key', H.openrouter(key)); /* la liste est publique : on vérifie la clé à part */
    const l = (await call('https://openrouter.ai/api/v1/models', H.openrouter(key))).data.filter(m => m.architecture?.input_modalities?.includes('image') && !(+m.pricing?.prompt < 0)), free = m => /:free$/.test(m.id);
    return l.sort((a, b) => free(b) - free(a)).map(m => ({ id: m.id, name: (m.name || m.id).replace(/\s*\(free\)/i, '') + (free(m) ? ' (gratuit)' : ' (payant)') }));
  }
  return ((await call('https://generativelanguage.googleapis.com/v1beta/models?pageSize=200', H.gemini(key))).models || []).filter(m => /gemini/.test(m.name) && m.supportedGenerationMethods?.includes('generateContent') && !/image|tts|audio|embedding|live|robotics|computer/.test(m.name)).map(m => ({ id: m.name.replace('models/', ''), name: m.displayName || m.name }));
}
async function ask(prompt, images) {
  const { provider, model, key } = getAI();
  if (!key || !model) throw Error("Ajoute la clé de ton IA dans les réglages.");
  let out;
  if (provider === 'anthropic') {
    const r = await call('https://api.anthropic.com/v1/messages', H.anthropic(key), { model, max_tokens: 16000, messages: [{ role: 'user', content: [...images.map(data => ({ type: 'image', source: { type: 'base64', media_type: 'image/jpeg', data } })), { type: 'text', text: prompt }] }] });
    out = r.content?.filter(b => b.type === 'text').map(b => b.text).join('');
  } else if (CHAT[provider]) {
    const r = await call(CHAT[provider], H[provider](key), { model, messages: [{ role: 'user', content: [...images.map(d => ({ type: 'image_url', image_url: provider === 'mistral' ? `data:image/jpeg;base64,${d}` : { url: `data:image/jpeg;base64,${d}` } })), { type: 'text', text: prompt }] }] });
    const c = r.choices?.[0]?.message?.content;
    out = Array.isArray(c) ? c.filter(p => p.type === 'text').map(p => p.text).join('') : c;
    if (!out && r.error) throw Error("Ce modèle n'est pas disponible en ce moment. Choisis-en un autre dans les réglages.");
  } else {
    const r = await call(`https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(model)}:generateContent`, H.gemini(key), { contents: [{ role: 'user', parts: [...images.map(data => ({ inline_data: { mime_type: 'image/jpeg', data } })), { text: prompt }] }] });
    out = r.candidates?.[0]?.content?.parts?.filter(p => !p.thought).map(p => p.text || '').join('');
  }
  if (!out) throw Error("L'IA n'a rien répondu. Réessaie.");
  return out;
}

/* Sous-titres : l'IA (Whisper) tourne sur le PC. Le son ne part jamais sur internet ; seul le modèle est téléchargé, une fois, et vérifié par son empreinte. */
const VOIX = Object.assign(Object.create(null), {
  rapide: { nom: 'Rapide', mo: 60, f: 'ggml-base-q5_1.bin', sha: '422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898' },
  precis: { nom: 'Précis', mo: 190, f: 'ggml-small-q5_1.bin', sha: 'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb' },
  max: { nom: 'Très précis', mo: 574, f: 'ggml-large-v3-turbo-q5_0.bin', sha: '394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2' } });
const LANGUES = new Set(['auto', 'fr', 'en', 'es', 'de', 'it', 'pt', 'nl', 'pl', 'ar', 'tr', 'ru', 'ja', 'ko', 'zh']);
const voixDir = () => path.join(app.getPath('userData'), 'voix'), voixFile = m => path.join(voixDir(), m.f), getVoix = id => { const m = VOIX[id]; if (!m) throw Error('Modèle inconnu.'); return m; };
const moteur = () => path.join(app.isPackaged ? process.resourcesPath : path.join(__dirname, '..'), 'moteur', process.platform === 'win32' ? 'whisper-cli.exe' : 'whisper-cli');
let travail = null;
const avance = o => { if (win && !win.isDestroyed()) win.webContents.send('voix', o); };
const voixEtat = () => ({ moteur: fs.existsSync(moteur()), modeles: Object.entries(VOIX).map(([id, m]) => ({ id, nom: m.nom, mo: m.mo, pret: fs.existsSync(voixFile(m)) })) });
async function seul(f) { if (travail) throw Error('Un travail est déjà en cours.'); travail = { stop: false, fin: null }; const t = travail; try { return await f(t); } catch (e) { if (t.stop) throw Error('Annulé'); throw e; } finally { travail = null; } }
const voixGet = id => seul(async t => {
  const m = getVoix(id), but = voixFile(m), part = but + '.part', ctl = new AbortController(); t.fin = () => ctl.abort();
  if (fs.existsSync(but)) return true;
  fs.mkdirSync(voixDir(), { recursive: true });
  let r; try { r = await fetch('https://huggingface.co/ggerganov/whisper.cpp/resolve/main/' + m.f, { signal: ctl.signal, credentials: 'omit' }); } catch { throw Error("Impossible de télécharger l'IA. Vérifie ta connexion internet."); }
  if (!r.ok || (r.url && !/^https:\/\/([a-z0-9.-]+\.)?(huggingface\.co|hf\.co)\//.test(r.url))) throw Error("Le téléchargement de l'IA a été refusé. Réessaie plus tard.");
  const h = crypto.createHash('sha256'), max = m.mo * 1.2e6, out = fs.createWriteStream(part), total = +r.headers.get('content-length') || m.mo * 1e6; let n = 0, vu = -1, casse = null; out.on('error', e => { casse = e; });
  try {
    for await (const b of r.body) { n += b.length; if (n > max) throw Error("Fichier inattendu, téléchargement arrêté."); h.update(b); if (casse) throw casse; if (!out.write(b)) await new Promise(k => { out.once('drain', k); out.once('error', k); }); const p = Math.min(99, Math.floor(n / total * 100)); if (p !== vu) avance({ etape: 'telecharge', pct: vu = p }); }
    await new Promise((k, j) => out.end(e => (e || casse) ? j(e || casse) : k()));
    if (h.digest('hex') !== m.sha) throw Error("Le fichier reçu n'est pas le bon, il a été supprimé. Réessaie.");
    fs.renameSync(part, but); return true;
  } catch (e) { out.destroy(); setTimeout(() => fs.rm(part, { force: true }, () => {}), 300); if (e?.code === 'ENOSPC') throw Error("Il n'y a plus assez de place sur le disque."); if (/inattendu|pas le bon/.test(e?.message)) throw e; throw Error('Le téléchargement a été coupé. Réessaie.'); }
});
function wav16(pcm) { const h = Buffer.alloc(44), n = pcm.length; h.write('RIFF', 0); h.writeUInt32LE(36 + n, 4); h.write('WAVEfmt ', 8); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22); h.writeUInt32LE(16000, 24); h.writeUInt32LE(32000, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(n, 40); return Buffer.concat([h, pcm]); }
const voixRun = (id, langue, son) => seul(async t => {
  const m = getVoix(id); if (!fs.existsSync(voixFile(m))) throw Error("Télécharge d'abord l'IA.");
  if (!LANGUES.has(langue)) throw Error('Langue inconnue.');
  if (!(son instanceof ArrayBuffer) || son.byteLength < 3200 || son.byteLength > 16000 * 2 * 3600 * 3) throw Error('Cette vidéo est trop longue pour les sous-titres (3 heures maximum).');
  const d = fs.mkdtempSync(path.join(os.tmpdir(), 'zapcut-voix-')), f = path.join(d, 'son.wav'), res = path.join(d, 'mots');
  try {
    fs.writeFileSync(f, wav16(Buffer.from(son)));
    const fils = Math.max(1, Math.min(8, Math.ceil(os.cpus().length / 2)));
    const code = await new Promise((k, j) => {
      const p = cp.spawn(moteur(), ['-m', voixFile(m), '-f', f, '-l', langue, '-t', String(fils), '-ml', '1', '-sow', '-sns', '-oj', '-of', res, '-np', '-pp'], { windowsHide: true, stdio: ['ignore', 'ignore', 'pipe'] });
      t.fin = () => p.kill(); try { os.setPriority(p.pid, 10); } catch {}
      let vu = -1; p.stderr.on('data', b => { for (const x of String(b).matchAll(/progress\s*=\s*(\d+)%/g)) if (+x[1] !== vu) avance({ etape: 'ecoute', pct: Math.min(100, vu = +x[1]) }); });
      p.on('error', () => j(Error("Le moteur des sous-titres n'a pas démarré. Réinstalle Zapcut."))); p.on('exit', k);
    });
    if (t.stop) throw Error('Annulé');
    if (code !== 0) throw Error(code === 3221225501 ? 'Ce processeur est trop ancien pour les sous-titres automatiques.' : "L'IA n'a pas pu lire le son. Essaie un modèle plus léger.");
    const l = JSON.parse(fs.readFileSync(res + '.json', 'utf8')).transcription;
    return (Array.isArray(l) ? l : []).slice(0, 60000).map(x => [+x.offsets?.from / 1000, +x.offsets?.to / 1000, String(x.text ?? '')]).filter(x => Number.isFinite(x[0]) && Number.isFinite(x[1]) && x[2]);
  } finally { fs.rmSync(d, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); }
});
const voixStop = () => { if (travail) { travail.stop = true; travail.fin?.(); } return true; };
app.on('before-quit', voixStop);

/* Bibliothèques d'effets : de simples fichiers de réglages (JSON), relus et bornés par la page. Jamais de code. */
const MAXFX = 1024 * 1024, fxDir = () => path.join(app.getPath('userData'), 'effets'), fxFile = id => { if (typeof id !== 'string' || !/^[a-z0-9-]{1,40}$/.test(id) || id === 'zapcut') throw Error('Nom de bibliothèque refusé.'); return path.join(fxDir(), `x-${id}.json`); };
const fxText = s => { s = String(s).replace(/^\uFEFF/, ''); if (s.length > MAXFX) throw Error('Cette bibliothèque est trop lourde (1 Mo maximum).'); return s; };
async function fxUrl(u) {
  let x; try { x = new URL(String(u)); } catch { throw Error("Ce lien n'est pas valide."); }
  if (x.protocol !== 'https:' || x.username || x.password) throw Error('Le lien doit commencer par https://');
  if (x.hostname === 'github.com') { x.hostname = 'raw.githubusercontent.com'; x.pathname = x.pathname.replace('/blob/', '/'); }
  if (!/\.[a-z]{2,}$/i.test(x.hostname) || /\.(local|localhost|internal|lan|home|arpa)$/i.test(x.hostname)) throw Error('Le lien doit mener à un site public.');
  let r; try { r = await fetch(x, { redirect: 'error', credentials: 'omit', signal: AbortSignal.timeout(20000) }); } catch { throw Error("Impossible d'ouvrir ce lien."); }
  if (!r.ok) throw Error(`Ce lien ne répond pas (${r.status}).`);
  let n = 0; const parts = [];
  for await (const b of r.body) { n += b.length; if (n > MAXFX) throw Error('Cette bibliothèque est trop lourde (1 Mo maximum).'); parts.push(b); }
  return fxText(Buffer.concat(parts).toString('utf8'));
}
async function saveText(text, name, filters) { const r = await dialog.showSaveDialog(win, { defaultPath: name, filters }); if (r.canceled) return false; fs.writeFileSync(r.filePath, text); return path.basename(r.filePath); }
const baseFx = () => fs.readFileSync(path.join(__dirname, '..', 'app', 'effets', 'base.json'), 'utf8');

/* Projets */
async function hydrate(p, trusted) {
  if (!p || typeof p !== 'object' || !p.S || typeof p.src !== 'object' || !p.src) return null;
  const net = Object.values(p.src).concat(p.perso || []).map(s => s?.path).filter(x => typeof x === 'string' && /^[\\/]{2}/.test(x));
  if (net.length && !trusted) {
    const { response } = await dialog.showMessageBox(win, { type: 'question', message: 'Ce projet utilise des fichiers du réseau', detail: `${[...new Set(net)].slice(0, 4).join('\n')}\n\nOuvre-les seulement si tu connais cet emplacement.`, buttons: ['Ouvrir', 'Annuler'], defaultId: 1, cancelId: 1 });
    if (response) return null;
  }
  const media = {};
  for (const [k, s] of Object.entries(p.src).slice(0, 500)) if (/^s\d+$/.test(k) && typeof s?.path === 'string' && fs.existsSync(s.path)) media[k] = register(s.path);
  return { project: p, media, perso: typeof p.perso?.path === 'string' && fs.existsSync(p.perso.path) ? register(p.perso.path) : null };
}
const handle = (n, f) => ipcMain.handle(n, async (e, ...a) => {
  if (!e.senderFrame?.url.startsWith(ORIGIN + '/')) throw Error('refusé');
  try { return { ok: await f(...a) }; } catch (x) { return { error: x.message }; }
});
handle('media', p => register(p));
handle('ai:get', pub);
handle('ai:models', (provider, key) => { if (!NAMES[provider]) throw Error('Choisis une IA.'); const k = String(key || '').trim() || (getAI().provider === provider && getAI().key); if (!k) throw Error('Colle ta clé.'); return models(provider, k); });
handle('ai:set', (provider, key, model) => {
  if (!NAMES[provider]) throw Error('Choisis une IA.');
  const old = getAI(), k = String(key || '').trim() || (old.provider === provider ? old.key : '');
  if (!k) throw Error('Colle ta clé.');
  ai = { provider, model: String(model), key: k };
  if (safeStorage.isEncryptionAvailable()) writeSafe(conf(), JSON.stringify({ provider, model: ai.model, key: safeStorage.encryptString(k).toString('base64') }));
  return pub();
});
handle('ai:clear', () => { fs.rmSync(conf(), { force: true }); ai = { provider: '', model: '', key: '' }; return pub(); });
handle('ai:ask', (prompt, images) => ask(String(prompt), (Array.isArray(images) ? images : []).slice(0, 8).map(String)));
handle('fx:list', () => {
  const l = [baseFx()];
  let f = []; try { f = fs.readdirSync(fxDir()).filter(n => /^x-[a-z0-9-]{1,40}\.json$/.test(n)).slice(0, 60); } catch {}
  for (const n of f) try { l.push(fxText(fs.readFileSync(path.join(fxDir(), n), 'utf8'))); } catch {}
  return l;
});
handle('fx:open', async () => {
  const r = await dialog.showOpenDialog(win, { properties: ['openFile'], filters: [{ name: "Bibliothèque d'effets", extensions: ['json', 'zapfx'] }] });
  if (r.canceled) return null;
  if (fs.statSync(r.filePaths[0]).size > MAXFX) throw Error('Cette bibliothèque est trop lourde (1 Mo maximum).');
  return fxText(fs.readFileSync(r.filePaths[0], 'utf8'));
});
handle('fx:url', fxUrl);
handle('fx:add', (id, s) => { const f = fxFile(id), t = fxText(s); if (JSON.parse(t).id !== id) throw Error('Bibliothèque refusée.'); fs.mkdirSync(fxDir(), { recursive: true }); writeSafe(f, t); return true; });
handle('fx:remove', id => { fs.rmSync(fxFile(id), { force: true }); return true; });
handle('fx:save', (s, id) => saveText(fxText(s), `${/^[a-z0-9-]{1,40}$/.test(id) ? id : 'effets'}.json`, [{ name: "Bibliothèque d'effets", extensions: ['json'] }]));
handle('fx:model', async () => { const n = await saveText(fs.readFileSync(path.join(__dirname, '..', 'app', 'effets', 'modele.json'), 'utf8'), 'mes-premiers-effets.json', [{ name: "Bibliothèque d'effets", extensions: ['json'] }]); return n; });
handle('voix:etat', voixEtat);
handle('voix:get', voixGet);
handle('voix:run', voixRun);
handle('voix:stop', voixStop);
handle('voix:remove', id => { fs.rmSync(voixFile(getVoix(id)), { force: true }); return voixEtat(); });
handle('voix:srt', s => saveText(fxText(s), 'sous-titres.srt', [{ name: 'Sous-titres', extensions: ['srt'] }]));
handle('project:auto', s => writeSafe(auto(), String(s)));
handle('project:last', () => hydrate(readJSON(auto()), true));
handle('project:save', async s => {
  const r = await dialog.showSaveDialog(win, { defaultPath: 'mon-projet.zapcut', filters: [{ name: 'Projet Zapcut', extensions: ['zapcut'] }] });
  if (r.canceled) return false;
  writeSafe(r.filePath, String(s)); return path.basename(r.filePath);
});
handle('project:open', async () => {
  const r = await dialog.showOpenDialog(win, { properties: ['openFile'], filters: [{ name: 'Projet Zapcut', extensions: ['zapcut'] }] });
  if (r.canceled) return null;
  const p = readJSON(r.filePaths[0]);
  if (!p?.S || !p.src) throw Error("Ce fichier n'est pas un projet Zapcut.");
  return hydrate(p, false);
});

/* Mises à jour : cherchées dans les Releases GitHub, jamais installées sans l'accord de la personne. */
const prefs = () => path.join(app.getPath('userData'), 'reglages.json');
const up = { step: 'idle', version: app.getVersion(), next: '', percent: 0, message: '', auto: readJSON(prefs())?.autoCheck !== false };
let updater = null;
const setUp = o => { Object.assign(up, o); if (win && !win.isDestroyed()) win.webContents.send('update', { ...up }); };
function initUpdates() {
  if (!app.isPackaged || process.platform !== 'win32') return setUp({ step: 'off', message: 'Les mises à jour marchent dans la version installée sur Windows.' });
  updater = require('electron-updater').autoUpdater;
  updater.autoDownload = false;
  updater.autoInstallOnAppQuit = false;
  updater.on('checking-for-update', () => setUp({ step: 'checking', message: '' }));
  updater.on('update-available', i => setUp({ step: 'available', next: i.version }));
  updater.on('update-not-available', () => setUp({ step: 'latest' }));
  updater.on('download-progress', p => setUp({ step: 'downloading', percent: Math.round(p.percent) }));
  updater.on('update-downloaded', () => setUp({ step: 'ready' }));
  updater.on('error', e => {
    const m = String(e?.message || e);
    setUp({ step: 'error', message: /404|latest\.yml|No published/i.test(m) ? "Les mises à jour ne sont pas encore accessibles au public." : /net::|ENOTFOUND|ECONN|ETIMEDOUT/i.test(m) ? 'Pas de connexion internet. Réessaie plus tard.' : "La mise à jour n'a pas marché. Réessaie plus tard." });
  });
}
const check = () => { if (updater && !['checking', 'downloading', 'ready'].includes(up.step)) updater.checkForUpdates().catch(() => {}); return { ...up }; };
const download = () => { if (updater && up.step === 'available') { setUp({ step: 'downloading', percent: 0 }); updater.downloadUpdate().catch(() => {}); } return { ...up }; };
const install = () => { if (updater && up.step === 'ready') setImmediate(() => updater.quitAndInstall(true, !UPTEST)); };
handle('update:state', () => ({ ...up }));
handle('update:check', check);
handle('update:download', download);
handle('update:install', install);
handle('update:auto', on => { up.auto = !!on; writeSafe(prefs(), JSON.stringify({ autoCheck: up.auto })); return { ...up }; });

function create() {
  win = new BrowserWindow({ width: 1280, height: 820, minWidth: 420, minHeight: 600, backgroundColor: '#0c2a2e', title: 'Zapcut', icon: path.join(__dirname, 'icon.png'), autoHideMenuBar: true, show: !SMOKE,
    webPreferences: { preload: path.join(__dirname, 'preload.js'), contextIsolation: true, sandbox: true, nodeIntegration: false, backgroundThrottling: false, autoplayPolicy: 'no-user-gesture-required' } });
  win.removeMenu();
  win.webContents.setWindowOpenHandler(({ url }) => { if (/^https:\/\//.test(url)) shell.openExternal(url); return { action: 'deny' }; });
  win.webContents.on('will-navigate', e => e.preventDefault());
  if (SMOKE) {
    setTimeout(() => app.exit(2), 45000);
    win.webContents.on('did-finish-load', async () => {
      await new Promise(r => setTimeout(r, 2500));
      const ok = await win.webContents.executeJavaScript("document.querySelectorAll('.tile').length>=14 && document.querySelector('#store video')?.videoWidth>0 && !!window.zapcut && !document.getElementById('gear').hidden").catch(() => false);
      const formats = await win.webContents.executeJavaScript("['avc1.640028,mp4a.40.2','avc1.640028,opus','avc1.42E01F,mp4a.40.2'].map(c=>c+' : '+MediaRecorder.isTypeSupported('video/mp4;codecs='+c))").catch(() => []);
      fs.writeFileSync('smoke.txt', formats.join('\n'));
      app.exit(ok ? 0 : 1);
    });
  }
  win.loadURL(ORIGIN + '/index.html');
  initUpdates();
  if (UPTEST) {
    updater?.on('update-available', () => setTimeout(download, 100));
    updater?.on('update-downloaded', () => setTimeout(install, 100));
    updater?.on('error', e => { fs.writeFileSync('update-error.txt', String(e?.stack || e)); app.exit(3); });
    check();
  } else if (!SMOKE && up.auto) setTimeout(check, 4000);
}
if (!SMOKE && !UPTEST && !app.requestSingleInstanceLock()) app.quit();
else {
  app.on('second-instance', () => { if (win) { if (win.isMinimized()) win.restore(); win.focus(); } });
  app.whenReady().then(() => {
    protocol.handle('zapcut', serve);
    session.defaultSession.setPermissionRequestHandler((_, p, cb) => cb(p === 'clipboard-sanitized-write'));
    session.defaultSession.setPermissionCheckHandler((_, p) => p === 'clipboard-sanitized-write');
    session.defaultSession.on('will-download', (e, item) => { if (!item.getURL().startsWith('blob:' + ORIGIN)) e.preventDefault(); });
    create();
  });
  app.on('web-contents-created', (_, c) => c.on('will-attach-webview', e => e.preventDefault()));
  app.on('window-all-closed', () => app.quit());
}
