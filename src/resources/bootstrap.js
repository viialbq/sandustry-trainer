// Sandustry Trainer bootstrap. Cached on window.__cheat.
(async () => {
  const CH = window.__cheat || (window.__cheat = { ready: false });

  function getReq() {
    if (window.__wk) return Promise.resolve(window.__wk);
    return new Promise((resolve, reject) => {
      const name = Object.keys(window).find(k => /^webpackChunk/.test(k));
      if (!name) { reject(new Error('webpack chunk not found')); return; }
      const chunk = window[name];
      const timer = setTimeout(() => reject(new Error('webpack require timeout')), 4000);
      chunk.push([[('cheat_probe_' + Math.random())], {}, (req) => {
        clearTimeout(timer);
        window.__wk = req;
        resolve(req);
      }]);
    });
  }

  if (CH.ready && CH.version === 2 && CH.FH && CH.E && CH.Hooks && CH.CID && CH.EL && CH.Gz) {
    return JSON.stringify({ ok: true, cached: true });
  }

  const req = await getReq();
  let FH = null, E = null, Hooks = null, CID = null, EL = null, Gz = null;
  const ids = Object.keys(req.m);
  for (let i = 0; i < ids.length; i++) {
    let exp;
    try { exp = req(ids[i]); } catch (e) { continue; }
    if (!exp || typeof exp !== 'object') continue;
    if (!FH && exp.FH && exp.FH.elements && exp.FH.world && exp.FH.terrains) FH = exp.FH;
    if (!E && exp.RJ && exp.vZ && exp.xQ) E = exp;
    if (!Hooks && typeof exp.JP === 'function' && typeof exp.Zc === 'function') Hooks = exp;
    if (!CID && typeof exp.t2 === 'function' && exp.on && typeof exp.on.getCellId === 'function') CID = exp;
    if (!EL && exp.m5 && typeof exp.n === 'function') EL = exp;
    if (!Gz && typeof exp.Gz === 'function' && String(exp.Gz).indexOf('skipShadow') >= 0) Gz = exp.Gz;
  }
  if (!FH || !E || !Hooks || !CID || !EL || !Gz) {
    return JSON.stringify({ ok: false, error: 'modules not found', FH: !!FH, E: !!E, Hooks: !!Hooks, CID: !!CID, EL: !!EL, Gz: !!Gz });
  }

  CH.FH = FH; CH.E = E; CH.Hooks = Hooks; CH.CID = CID; CH.EL = EL; CH.Gz = Gz;
  CH.MIN = 1000001;
  CH.version = 2;

  // Terrain (fog) table.
  const fogSet = new Set();
  const fogTarget = {};
  for (let t = 0; t <= 1000; t++) {
    let cfg = null;
    try { cfg = FH.terrains.getConfig(t); } catch (e) { cfg = null; }
    if (!cfg || !cfg.fog) continue;
    fogSet.add(t);
    let target = 0;
    if (t === 6) target = E.RJ.Water;
    else if (t === 13) target = E.RJ.Lava;
    else if (typeof cfg.fogElementType === 'number') target = cfg.fogElementType;
    fogTarget[t] = target;
  }
  CH.fogSet = fogSet;
  CH.fogTarget = fogTarget;

  CH.state = function () {
    const d = window.__debug;
    return d && d.state ? d.state : null;
  };

  CH.mouseCell = function (s) {
    const m = s.session && s.session.input && s.session.input.mouse;
    if (m && m.cellPosition) return { x: m.cellPosition.x | 0, y: m.cellPosition.y | 0 };
    const p = s.store.player;
    return { x: Math.floor((p.x + p.width / 2) / 4), y: Math.floor((p.y + p.height / 2) / 4) };
  };

  CH.ringCells = function (cx, cy, r) {
    const out = [];
    if (r === 0) { out.push([cx, cy]); return out; }
    for (let dx = -r; dx <= r; dx++) { out.push([cx + dx, cy - r]); out.push([cx + dx, cy + r]); }
    for (let dy = -r + 1; dy <= r - 1; dy++) { out.push([cx - r, cy + dy]); out.push([cx + r, cy + dy]); }
    return out;
  };

  CH.spawnGold = function (s, cx, cy, count) {
    const sim = s.shared.sim;
    const W = sim.width, H = sim.height;
    const maxR = Math.max(10, Math.ceil(Math.sqrt(count / Math.PI)) * 4);
    let placed = 0;
    for (let r = 0; r <= maxR && placed < count; r++) {
      const cells = CH.ringCells(cx, cy, r);
      for (let i = 0; i < cells.length && placed < count; i++) {
        const x = cells[i][0], y = cells[i][1];
        if (x < 0 || y < 0 || x >= W || y >= H) continue;
        if (!FH.world.isCellEmpty(s, x, y)) continue;
        if (FH.elements.createAt(s, x, y, E.RJ.Gold, { isFreeFalling: true })) placed++;
      }
    }
    return { placed: placed, cell: { x: cx, y: cy } };
  };

  CH.spawnFluxite = function (s, cx, cy, count) {
    const sim = s.shared.sim;
    const W = sim.width, H = sim.height;
    const type = E.vZ.Fluxite;
    const maxR = Math.max(4, Math.ceil(Math.sqrt(count) / 2) + 2);
    let placed = 0;
    for (let r = 0; r <= maxR && placed < count; r++) {
      const cells = CH.ringCells(cx, cy, r);
      for (let i = 0; i < cells.length && placed < count; i++) {
        const x = cells[i][0], y = cells[i][1];
        if (x < 0 || y < 0 || x >= W || y >= H) continue;
        if (FH.elements.getElementTypeAtPos(s, x, y) !== null) FH.elements.removeAt(s, x, y);
        FH.terrains.createAt(s, x, y, type);
        placed++;
      }
    }
    return { placed: placed, cell: { x: cx, y: cy } };
  };

  // Спавн произвольного элемента (ресурса) в точку курсора.
  CH.spawnElement = function (s, cx, cy, type, count) {
    const sim = s.shared.sim;
    const W = sim.width, H = sim.height;
    const maxR = Math.max(8, Math.ceil(Math.sqrt(count / Math.PI)) * 4);
    let placed = 0;
    for (let r = 0; r <= maxR && placed < count; r++) {
      const cells = CH.ringCells(cx, cy, r);
      for (let i = 0; i < cells.length && placed < count; i++) {
        const x = cells[i][0], y = cells[i][1];
        if (x < 0 || y < 0 || x >= W || y >= H) continue;
        if (!FH.world.isCellEmpty(s, x, y)) continue;
        let ok = false;
        try { ok = FH.elements.createAt(s, x, y, type, { isFreeFalling: true }); } catch (e) { ok = false; }
        if (ok) placed++;
      }
    }
    return { placed: placed, cell: { x: cx, y: cy }, type: type };
  };

  CH.revealAll = async function (s) {
    if (CH.reveal && CH.reveal.sim === s.shared.sim) {
      return { ok: true, already: true, revealed: CH.reveal.idx.length };
    }
    const sim = s.shared.sim;
    const idsArr = sim.cellIds;
    const W = sim.width;
    const n0 = idsArr.length;
    let n = 0;
    for (let i = 0; i < n0; i++) if (fogSet.has(idsArr[i])) n++;
    const idx = new Int32Array(n);
    const val = new Uint32Array(n);
    let k = 0;
    for (let i = 0; i < n0; i++) {
      const v = idsArr[i];
      if (fogSet.has(v)) { idx[k] = i; val[k] = v; k++; }
    }
    const sm = s.shared.shadowMap;
    const SW = sm.width;
    const shadow = new Uint8Array(n);
    const created = [];
    const batch = 50000;
    for (let a = 0; a < n; a += batch) {
      const end = Math.min(n, a + batch);
      for (let j = a; j < end; j++) {
        const i = idx[j], v = val[j];
        const x = i % W, y = (i / W) | 0;
        const si = x + y * SW;
        shadow[j] = sm.data[si];
        sm.data[si] = 0;
        const target = fogTarget[v] | 0;
        if (target) {
          const info = CH.EL.n(target, x, y);
          const cellId = info ? CID.t2(sim, info) : 0;
          if (cellId) { Gz(s, x, y, cellId, { skipShadow: true }); created.push(cellId); }
          else Gz(s, x, y, 0, { skipShadow: true });
        } else {
          Gz(s, x, y, 0, { skipShadow: true });
        }
      }
      await new Promise(r => setTimeout(r, 0));
    }
    CH.reveal = { sim: sim, idx: idx, val: val, shadow: shadow, sw: SW, elems: Uint32Array.from(created) };
    sim.chunkShouldUpdate.fill(1);
    if (sim.chunkShouldUpdateNext) sim.chunkShouldUpdateNext.fill(1);
    return { ok: true, revealed: n, elements: created.length };
  };

  CH.undoReveal = async function (s) {
    const R = CH.reveal;
    if (!R) return { ok: false, error: 'nothing to undo' };
    if (R.sim !== s.shared.sim) { CH.reveal = null; return { ok: false, error: 'world changed, snapshot discarded' }; }
    const sim = s.shared.sim;
    const idsArr = sim.cellIds;
    const ED = sim.elementData;
    const W = sim.width;
    const removeType = {};
    removeType[E.RJ.Water] = 1;
    removeType[E.RJ.Lava] = 1;
    removeType[12] = 1;
    removeType[54] = 1;
    for (let j = 0; j < R.elems.length; j++) {
      const ei = R.elems[j] - CH.MIN;
      if (ei < 0) continue;
      const t = ED.type[ei];
      if (!removeType[t]) continue;
      const x = ED.x[ei], y = ED.y[ei];
      if (x >= 0 && y >= 0) {
        try { FH.elements.removeAt(s, x, y); } catch (e) {}
      }
    }
    const sm = s.shared.shadowMap;
    const SW = sm.width;
    const batch = 50000;
    for (let a = 0; a < R.idx.length; a += batch) {
      const end = Math.min(R.idx.length, a + batch);
      for (let j = a; j < end; j++) {
        const i = R.idx[j];
        const x = i % W, y = (i / W) | 0;
        if (idsArr[i] >= CH.MIN) { try { FH.elements.removeAt(s, x, y); } catch (e) {} }
        Gz(s, x, y, R.val[j], { skipShadow: true });
        if (R.shadow) sm.data[x + y * SW] = R.shadow[j];
      }
      await new Promise(r => setTimeout(r, 0));
    }
    sim.chunkShouldUpdate.fill(1);
    if (sim.chunkShouldUpdateNext) sim.chunkShouldUpdateNext.fill(1);
    const restored = R.idx.length;
    CH.reveal = null;
    return { ok: true, restored: restored };
  };

  CH.stamina = function (on) {
    if (CH.staminaTimer) { clearInterval(CH.staminaTimer); CH.staminaTimer = null; }
    if (!on) return { on: false };
    CH.staminaTimer = setInterval(() => {
      const s = CH.state();
      if (!s || !s.session || !s.session.sprintBoost) return;
      s.store.player.tech[E.xQ.SprintBoost] = true;
      s.session.sprintBoost.meter = 1;
      s.session.sprintBoost.recharging = false;
    }, 40);
    return { on: true };
  };

  CH.noclip = function (on) {
    const s = CH.state();
    if (!s) return { ok: false, error: 'no state' };
    if (!CH.noclipDispose) {
      CH.noclipOn = false;
      CH.noclipDispose = Hooks.JP(s, 'player:collision:prepare', function (state, data) {
        if (!window.__cheat || !window.__cheat.noclipOn) return;
        data.phaseThroughTerrain = true;
        data.phaseThroughStructures = true;
        data.maxStepCells = 4;
      }, { priority: 100000, modId: 'trainer_noclip' });
    }
    CH.noclipOn = !!on;
    s.store.player.tech[E.xQ.Hover] = true;
    if (on) {
      if (!FH.player.setMovementMode(s, 'hover')) s.store.player.isHovering = true;
    } else {
      s.store.player.isHovering = false;
    }
    return { ok: true, on: !!on, hovering: !!s.store.player.isHovering };
  };

  CH.ready = true;
  return JSON.stringify({ ok: true, fog: fogSet.size, ready: true });
})()
