const { contextBridge, ipcRenderer, webUtils } = require('electron');
const call = async (n, ...a) => { const r = await ipcRenderer.invoke(n, ...a); if (r.error) throw Error(r.error); return r.ok; };
contextBridge.exposeInMainWorld('zapcut', {
  media: async file => { const path = webUtils.getPathForFile(file); const m = path && await call('media', path); return m ? { ...m, path } : null; },
  ai: () => call('ai:get'), models: (p, k) => call('ai:models', p, k), setAI: (p, k, m) => call('ai:set', p, k, m), clearAI: () => call('ai:clear'), ask: (t, i) => call('ai:ask', t, i),
  autosave: s => call('project:auto', s), last: () => call('project:last'), save: s => call('project:save', s), open: () => call('project:open'),
  fx: { list: () => call('fx:list'), open: () => call('fx:open'), url: u => call('fx:url', u), add: (i, s) => call('fx:add', i, s), remove: i => call('fx:remove', i), save: (s, i) => call('fx:save', s, i), model: () => call('fx:model') },
  voix: { etat: () => call('voix:etat'), get: id => call('voix:get', id), run: (id, l, son) => call('voix:run', id, l, son), stop: () => call('voix:stop'), remove: id => call('voix:remove', id), srt: s => call('voix:srt', s), onChange: f => ipcRenderer.on('voix', (_, s) => f(s)) },
  update: { state: () => call('update:state'), check: () => call('update:check'), download: () => call('update:download'), install: () => call('update:install'), auto: on => call('update:auto', on), onChange: f => ipcRenderer.on('update', (_, s) => f(s)) },
});
