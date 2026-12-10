(() => {
  const CH = window.__cheat;
  if (!CH || !CH.FH) return JSON.stringify({ error: 'no cheat' });
  const FH = CH.FH;
  const s = window.__debug && window.__debug.state;
  let ids = [];
  try { ids = FH.elements.getRegisteredTypes(s) || []; } catch (e) {}
  const out = [];
  for (let i = 0; i < ids.length; i++) {
    const id = ids[i];
    let name = '';
    try { name = FH.elements.getName(s, id); } catch (e) {}
    if (!name || name === 'undefined' || name.indexOf('[MISSING') === 0) continue;
    let cfg = null;
    try { cfg = FH.elements.getConfig(id); } catch (e) {}
    out.push({ id: id, name: name, matter: cfg ? (cfg.matterType || 0) : 0 });
  }
  out.sort((a, b) => a.name.localeCompare(b.name, 'ru'));
  return JSON.stringify(out);
})()
