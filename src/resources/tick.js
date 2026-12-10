(() => {
  const CH = window.__cheat;
  if (!CH || !CH.ready) return JSON.stringify({ ok: false, error: 'Модуль не инициализирован' });
  const s = CH.state();
  if (!s) return JSON.stringify({ ok: false, error: 'Сначала загрузите мир (сохранение).' });
  const wantStam = %%STAM%%;
  const wantClip = %%CLIP%%;
  if (wantStam && !CH.staminaTimer) CH.stamina(true);
  if (!wantStam && CH.staminaTimer) CH.stamina(false);
  s.store.player.tech[CH.E.xQ.SprintBoost] = true;
  s.store.player.tech[CH.E.xQ.Hover] = true;
  if (wantClip) {
    if (!CH.noclipOn) CH.noclip(true);
    else if (!s.store.player.isHovering) {
      try { CH.FH.player.setMovementMode(s, 'hover'); } catch (e) {}
    }
  } else if (CH.noclipOn) {
    CH.noclip(false);
  }
  if (wantStam && s.session.sprintBoost) {
    s.session.sprintBoost.meter = 1;
    s.session.sprintBoost.recharging = false;
  }
  return JSON.stringify({
    ok: true,
    scene: s.store.scene.active,
    stamina: !!CH.staminaTimer,
    noclip: !!CH.noclipOn,
    hovering: !!s.store.player.isHovering,
    reveal: !!(CH.reveal && CH.reveal.sim === s.shared.sim),
    player: { x: Math.round(s.store.player.x), y: Math.round(s.store.player.y) }
  });
})()
