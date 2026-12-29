const { app, BrowserWindow, ipcMain, dialog, protocol, safeStorage, shell, session } = require('electron');
const path = require('path'), fs = require('fs'), { Readable } = require('stream');

const SMOKE = process.argv.includes('--smoke-test'), UPTEST = process.argv.includes('--update-test');
const ORIGIN = 'zapcut://app';
const TYPES = { mp4: 'video/mp4', m4v: 'video/mp4', mov: 'video/quicktime', webm: 'video/webm', mkv: 'video/x-matroska', avi: 'video/x-msvideo', ogv: 'video/ogg',
  jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', webp: 'image/webp', gif: 'image/gif', bmp: 'image/bmp', avif: 'image/avif',
  mp3: 'audio/mpeg', wav: 'audio/wav', m4a: 'audio/mp4', aac: 'audio/aac', ogg: 'audio/ogg', flac: 'audio/flac', opus: 'audio/ogg' };
const typeOf = p => TYPES[path.extname(p).slice(1).toLowerCase()];
const CSP = "default-src 'none'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src https://fonts.gstatic.com; img-src 'self' data: blob:; media-src 'self' blob:; connect-src 'self' blob:; base-uri 'none'; form-action 'none'";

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
  if (u.pathname === '/' || u.pathname === '/index.html')
    return new Response(await fs.promises.readFile(path.join(__dirname, '..', 'app', 'index.html')), { headers: { 'content-type': 'text/html; charset=utf-8', 'content-security-policy': CSP } });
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
const NAMES = { anthropic: 'Claude', openai: 'ChatGPT', gemini: 'Gemini' };
const pub = () => { const a = getAI(); return { provider: a.provider, model: a.model, hasKey: !!a.key }; };
async function call(url, headers, body) {
  let r;
  try { r = await fetch(url, { method: body ? 'POST' : 'GET', headers: { ...headers, ...(body ? { 'content-type': 'application/json' } : {}) }, body: body && JSON.stringify(body), signal: AbortSignal.timeout(180000) }); }
  catch { throw Error("Impossible de joindre l'IA. Vérifie ta connexion internet."); }
  if (r.ok) return r.json();
  const t = await r.text();
  let d = ''; try { d = JSON.parse(t).error?.message || ''; } catch {}
  if (r.status === 401 || r.status === 403 || /api key/i.test(d)) throw Error("Cette clé est refusée. Vérifie-la dans les réglages.");
  if (r.status === 429) throw Error("Limite ou crédit atteint chez ton fournisseur d'IA.");
  throw Error(`L'IA a répondu une erreur (${r.status}). ${d.slice(0, 120)}`);
}
const H = { anthropic: k => ({ 'x-api-key': k, 'anthropic-version': '2023-06-01' }), openai: k => ({ authorization: `Bearer ${k}` }), gemini: k => ({ 'x-goog-api-key': k }) };
async function models(provider, key) {
  if (provider === 'anthropic') return (await call('https://api.anthropic.com/v1/models?limit=50', H.anthropic(key))).data.map(m => ({ id: m.id, name: m.display_name || m.id }));
  if (provider === 'openai') return (await call('https://api.openai.com/v1/models', H.openai(key))).data.filter(m => /^(gpt|o\d|chatgpt)/.test(m.id) && !/audio|realtime|image|tts|transcribe|search|instruct|codex|3\.5/.test(m.id)).sort((a, b) => b.created - a.created).map(m => ({ id: m.id, name: m.id }));
  return ((await call('https://generativelanguage.googleapis.com/v1beta/models?pageSize=200', H.gemini(key))).models || []).filter(m => /gemini/.test(m.name) && m.supportedGenerationMethods?.includes('generateContent') && !/image|tts|audio|embedding|live|robotics|computer/.test(m.name)).map(m => ({ id: m.name.replace('models/', ''), name: m.displayName || m.name }));
}
async function ask(prompt, images) {
  const { provider, model, key } = getAI();
  if (!key || !model) throw Error("Ajoute la clé de ton IA dans les réglages.");
  let out;
  if (provider === 'anthropic') {
    const r = await call('https://api.anthropic.com/v1/messages', H.anthropic(key), { model, max_tokens: 16000, messages: [{ role: 'user', content: [...images.map(data => ({ type: 'image', source: { type: 'base64', media_type: 'image/jpeg', data } })), { type: 'text', text: prompt }] }] });
    out = r.content?.filter(b => b.type === 'text').map(b => b.text).join('');
  } else if (provider === 'openai') {
    const r = await call('https://api.openai.com/v1/chat/completions', H.openai(key), { model, messages: [{ role: 'user', content: [...images.map(d => ({ type: 'image_url', image_url: { url: `data:image/jpeg;base64,${d}` } })), { type: 'text', text: prompt }] }] });
    out = r.choices?.[0]?.message?.content;
  } else {
    const r = await call(`https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(model)}:generateContent`, H.gemini(key), { contents: [{ role: 'user', parts: [...images.map(data => ({ inline_data: { mime_type: 'image/jpeg', data } })), { text: prompt }] }] });
    out = r.candidates?.[0]?.content?.parts?.filter(p => !p.thought).map(p => p.text || '').join('');
  }
  if (!out) throw Error("L'IA n'a rien répondu. Réessaie.");
  return out;
}

/* Projets */
async function hydrate(p, trusted) {
  if (!p || typeof p !== 'object' || !p.S || typeof p.src !== 'object' || !p.src) return null;
  const net = Object.values(p.src).concat(p.perso || []).map(s => s?.path).filter(x => typeof x === 'string' && /^[\\/]{2}/.test(x));
  if (net.length && !trusted) {
    const { response } = await dialog.showMessageBox(win, { type: 'question', message: 'Ce projet utilise des fichiers du réseau', detail: `${[...new Set(net)].slice(0, 4).join('\n')}\n\nOuvre-les seulement si tu connais cet emplacement.`, buttons: ['Ouvrir', 'Annuler'], defaultId: 1, cancelId: 1 });
    if (response) return null;
  }
  const media = {};
  for (const [k, s] of Object.entries(p.src)) if (typeof s?.path === 'string' && fs.existsSync(s.path)) media[k] = register(s.path);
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
    create();
  });
  app.on('window-all-closed', () => app.quit());
}
