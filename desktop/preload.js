const { contextBridge, ipcRenderer, webUtils } = require('electron');
const call = async (n, ...a) => { const r = await ipcRenderer.invoke(n, ...a); if (r.error) throw Error(r.error); return r.ok; };
contextBridge.exposeInMainWorld('zapcut', {
  media: async file => { const path = webUtils.getPathForFile(file); const m = path && await call('media', path); return m ? { ...m, path } : null; },
  ai: () => call('ai:get'), models: (p, k) => call('ai:models', p, k), setAI: (p, k, m) => call('ai:set', p, k, m), clearAI: () => call('ai:clear'), ask: (t, i) => call('ai:ask', t, i),
  autosave: s => call('project:auto', s), last: () => call('project:last'), save: s => call('project:save', s), open: () => call('project:open'),
  update: { state: () => call('update:state'), check: () => call('update:check'), download: () => call('update:download'), install: () => call('update:install'), auto: on => call('update:auto', on), onChange: f => ipcRenderer.on('update', (_, s) => f(s)) },
});
