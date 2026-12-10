(() => {
  const CH = window.__cheat;
  if (!CH || !CH.ready) return JSON.stringify({ ok: false, error: 'Модуль не инициализирован' });
  const s = CH.state();
  if (!s || !s.store || !s.store.scene || s.store.scene.active !== 4) return JSON.stringify({ ok: false, error: 'Сначала загрузите мир (сохранение).' });
  const c = CH.mouseCell(s);
  const r = CH.spawnFluxite(s, c.x, c.y, %%COUNT%%);
  return JSON.stringify({ ok: true, placed: r.placed, cell: r.cell });
})()
