(() => {
  const CH = window.__cheat;
  if (!CH || !CH.ready || !CH.spawnElement) return JSON.stringify({ ok: false, error: 'Модуль не инициализирован' });
  const s = CH.state();
  if (!s || !s.store || !s.store.scene || s.store.scene.active !== 4) return JSON.stringify({ ok: false, error: 'Сначала загрузите мир (сохранение).' });
  const c = CH.mouseCell(s);
  const r = CH.spawnElement(s, c.x, c.y, %%TYPE%%, %%COUNT%%);
  return JSON.stringify({ ok: true, placed: r.placed, type: r.type, cell: r.cell });
})()
