'use strict';
// Space World of Dark Age look (2026-12-09): the scenery. Hooks called by panel.js: swSceneInit(), swSceneOnPage(id), swSceneOnImages(), swSceneOnState(state).
// One layer, #sw-sky: the first child of .main, behind the header band and the page (it does not scroll with the page; theme_scene.css):
//  - the header band (.sw-band): the active save's own ship (the game's top-down sprite, a sharp 1 device px rim light so a dark design
//    still reads as the leader) leading two escorts toward a waypoint named after the save's map; range rings with bearing ticks, a
//    course line, targeting brackets, the pilot tag, 1 px engine trails. A small search places it so that it fits the band at any width
//    and stays clear of the title block (left) and the status pills (top right)
//  - the backdrop (.sw-back): a picture rendered for this panel (2026-12-12, images/scene/backdrop.webp, theme_scene.css): an artificial
//    moon half built over by a city rising behind the header band, a planet's night side with its lit atmosphere low on the right, a
//    dark green and blue nebula; here only its planet's limb is known (BACK), for the low formation
//  - the low formation (.sw-low): game ships in their own colours over the limb, with a 1 px rim light from the atmosphere. Only where
//    the page leaves room for the whole group: the content's children are measured (a page that scrolls covers its whole column, so
//    then only the gutter beside the column is free); else it is left out. Never cut by a plate's edge
//  - the page badge: a hexagonal plate with the page's detailed icon, the first item of the title block
//  - the status pills (#top-right, rebuilt by panel.js on every poll): each gets its whole text as its title
// The vector parts are drawn at the layer's real size on the DEVICE pixel grid (viewBox = device pixels), so 1 px lines stay one
// screen pixel at any Windows scaling; the game's sprites are never shown above their native size; vector ships without GI.index.
// Static: no animation, no timers; redrawn only when the size, the active save's ship / pilot / map / company, the room in the band or
// the room the page leaves changes (observers: the layer's size, the content's children and their sizes). Idempotent: a second call
// reuses the layer, the badge and the observers.
(function () {
  const NS = 'http://www.w3.org/2000/svg';
  const st = window.__swScene || (window.__swScene = {});
  const q1 = v => Math.round(v * 10) / 10, q2 = v => Math.round(v * 100) / 100, q3 = v => Math.round(v * 1000) / 1000;
  const rng = seed => { let s = seed >>> 0; return () => (s = (Math.imul(s, 1664525) + 1013904223) >>> 0) / 4294967296; };
  const hasGI = () => typeof GI !== 'undefined' && !!(GI && GI.index && GI.index.sprite) && typeof sprite === 'function';
  const entry = n => (n && hasGI() && GI.index.sprite[n]) || null;
  const pick = list => list.find(entry) || null;
  const hit = (a, b) => a[0] < b[2] && a[2] > b[0] && a[1] < b[3] && a[3] > b[1];
  const grow = (b, m) => [b[0] - m, b[1] - m, b[2] + m, b[3] + m];
  const shift = (b, x, y) => [b[0] + x, b[1] + y, b[2] + x, b[3] + y];
  const union = bs => bs.reduce((e, b) => [Math.min(e[0], b[0]), Math.min(e[1], b[1]), Math.max(e[2], b[2]), Math.max(e[3], b[3])],
    [Infinity, Infinity, -Infinity, -Infinity]);

  // ------------------------------------------------------------------ the device pixel grid
  // F: the layer's frame (CSS size, device pixel ratio, the fraction of a device pixel its corner sits off the grid)
  function frameOf(el) {
    const dpr = window.devicePixelRatio || 1, r = el.getBoundingClientRect(), ox = r.left * dpr, oy = r.top * dpr;
    return { dpr, W: r.width, H: r.height, left: r.left, top: r.top, fx: ox - Math.floor(ox), fy: oy - Math.floor(oy) };
  }
  // CSS px (from the layer's corner) -> device px of the drawing; P*: the centre of that device pixel (a crisp 1 px line);
  // css*: back to CSS px on a whole device pixel (labels)
  function gridOf(F) {
    const X = x => x * F.dpr + F.fx, Y = y => y * F.dpr + F.fy;
    return { X, Y, D: v => v * F.dpr, PX: x => Math.floor(X(x)) + .5, PY: y => Math.floor(Y(y)) + .5,
      cssX: x => (Math.round(X(x)) - F.fx) / F.dpr, cssY: y => (Math.round(Y(y)) - F.fy) / F.dpr };
  }
  function svgOpen(F, w, h, cls) {
    return '<svg class="' + cls + '" xmlns="' + NS + '" width="' + q3(w) + '" height="' + q3(h) + '" viewBox="' + q3(F.fx) + ' ' + q3(F.fy) + ' '
      + q3(w * F.dpr) + ' ' + q3(h * F.dpr) + '" preserveAspectRatio="none" fill="none" aria-hidden="true">';
  }

  // ------------------------------------------------------------------ ships
  // vector hulls (40 x 56, nose up) for when the game's pictures are missing: plates in two tones, cockpit, engines, nav lights
  const VEC = {
    heavy: '<path d="M20 1.6 23.3 10.4 25.3 20.4 33.4 26.6 37.6 37.2 30.4 40.4 28 49.8 23.4 53.8h-6.8L12 49.8 9.6 40.4 2.4 37.2 6.6 26.6 14.7 20.4 16.7 10.4z" fill="#1a2c41" stroke="#4d7cab" stroke-width=".7" stroke-linejoin="round"/>'
      + '<path d="M6.8 27.4 14.8 21.6 15.8 32.6 10 39 3.2 36.8z" fill="#24425f"/><path d="M33.2 27.4 25.2 21.6 24.2 32.6 30 39 36.8 36.8z" fill="#1d3651"/>'
      + '<path d="M20 4.8 22.2 11.6 23.2 23.6 21.8 43.4h-3.6L16.8 23.6 17.8 11.6z" fill="#2c4a69"/>'
      + '<path d="M12.6 41h5v8.8h-5zM22.4 41h5v8.8h-5z" fill="#0e1b29" stroke="#3a6590" stroke-width=".5"/><path d="M13.4 49.8h3.4v1.8h-3.4zM23.2 49.8h3.4v1.8h-3.4z" fill="#a6e0ff"/>'
      + '<path d="M9.4 30.2l4.6-3.4M30.6 30.2 26 26.8M17.6 26h4.8M17.4 32h5.2M17.8 38h4.4" stroke="#0d1a28" stroke-width=".6"/>'
      + '<path d="M20 8.8 21.7 14.8 20 17.8 18.3 14.8z" fill="#8fd0ff"/><path d="M19.3 10.8 20 9.6" stroke="#effaff" stroke-width=".5" stroke-linecap="round"/>'
      + '<path d="M20 1.6 16.7 10.4 14.7 20.4 6.6 26.6 2.4 37.2" stroke="#93c1ea" stroke-width=".6" stroke-opacity=".75" stroke-linejoin="round"/>'
      + '<circle cx="3.6" cy="36.6" r=".95" fill="#e5615f"/><circle cx="36.4" cy="36.6" r=".95" fill="#4dbb8a"/>',
    slim: '<path d="M20 2.2 22.5 13 23.5 23.8 30.6 34.4 31.4 41 24.6 40.2 23.2 49.4h-6.4l-1.4-9.2-6.8.8.8-6.6 7.1-10.6 1-10.8z" fill="#1b2e44" stroke="#4d7cab" stroke-width=".7" stroke-linejoin="round"/>'
      + '<path d="M16.2 28.4 9.6 37.8l.2 1.8 5.6-1.2z" fill="#24425f"/><path d="M23.8 28.4l6.6 9.4-.2 1.8-5.6-1.2z" fill="#1d3651"/>'
      + '<path d="M20 6.2 21.4 14.2 21.6 30.8 20 36.2 18.4 30.8 18.6 14.2z" fill="#2d4b6b"/>'
      + '<path d="M17.4 44.4h5.2v3.6h-5.2z" fill="#0e1b29" stroke="#3a6590" stroke-width=".5"/><path d="M18 48h4v1.6h-4z" fill="#a6e0ff"/>'
      + '<path d="M20 10.6 21.3 15.6 20 17.8 18.7 15.6z" fill="#8fd0ff"/>'
      + '<path d="M20 2.2 17.5 13 16.5 23.8 9.4 34.4" stroke="#93c1ea" stroke-width=".6" stroke-opacity=".75" stroke-linejoin="round"/>'
      + '<circle cx="9.4" cy="40.4" r=".85" fill="#e5615f"/><circle cx="30.6" cy="40.4" r=".85" fill="#4dbb8a"/>',
  };
  // a ship at `size` px for its longer side: the game's top view (never above its native size in DEVICE pixels) or a vector hull.
  // rect: the visible part around the box centre (nose up; the game's frames are tight: wing tips touch them); eng: the engines
  // (local points) for the trails
  function geo(name, size, kind) {
    const e = entry(name);
    if (e) {
      const big = Math.max(e[5], e[6]), dpr = window.devicePixelRatio || 1;
      const sz = Math.max(10, Math.min(Math.round(size), Math.floor(big / dpr))), k = sz / big;
      const rect = [(e[7] - e[5] / 2) * k, (e[8] - e[6] / 2) * k, (e[7] + e[3] - e[5] / 2) * k, (e[8] + e[4] - e[6] / 2) * k];
      const w = rect[2] - rect[0], ey = rect[3] - (rect[3] - rect[1]) * .05, cx = (rect[0] + rect[2]) / 2;
      return { name, kind, sz, rect, eng: w > (rect[3] - rect[1]) * .66 ? [[cx - w * .17, ey], [cx + w * .17, ey]] : [[cx, ey]] };
    }
    const sz = Math.max(10, Math.round(size)), u = sz / 56;
    return kind === 'slim'
      ? { name: null, kind, sz, rect: [-11.4 * u, -25.8 * u, 11.4 * u, 21.6 * u], eng: [[0, 21.4 * u]] }
      : { name: null, kind: 'heavy', sz, rect: [-17.6 * u, -26.4 * u, 17.6 * u, 25.8 * u], eng: [[-4.9 * u, 23.4 * u], [4.9 * u, 23.4 * u]] };
  }
  const rpt = (cx, cy, deg, px, py) => { const t = deg * Math.PI / 180, c = Math.cos(t), s = Math.sin(t); return [cx + px * c - py * s, cy + px * s + py * c]; };
  function rbox(g, cx, cy, deg) {          // the screen box of the turned ship
    const r = g.rect, ps = [rpt(cx, cy, deg, r[0], r[1]), rpt(cx, cy, deg, r[2], r[1]), rpt(cx, cy, deg, r[2], r[3]), rpt(cx, cy, deg, r[0], r[3])];
    return [Math.min(...ps.map(p => p[0])), Math.min(...ps.map(p => p[1])), Math.max(...ps.map(p => p[0])), Math.max(...ps.map(p => p[1]))];
  }
  function shipNode(g) {
    if (g.name) return sprite(g.name, g.sz);
    const s = document.createElementNS(NS, 'svg');
    s.setAttribute('viewBox', '0 0 40 56'); s.setAttribute('width', g.sz); s.setAttribute('height', g.sz); s.setAttribute('aria-hidden', 'true');
    s.innerHTML = VEC[g.kind] || VEC.heavy;
    return s;
  }
  // a ship on a layer: centre x, y (CSS px), heading in degrees (0 = up, clockwise); the wrapper is not turned, so its filter (rim
  // light, hologram tint) works in screen directions
  function placeShip(layer, g, x, y, deg, cls, filter) {
    const wrap = document.createElement('div');
    wrap.className = 'sw-hull' + (cls ? ' ' + cls : '');
    wrap.style.cssText = 'left:' + q2(x - g.sz / 2) + 'px;top:' + q2(y - g.sz / 2) + 'px;width:' + g.sz + 'px;height:' + g.sz + 'px' + (filter ? ';filter:' + filter : '');
    const rot = document.createElement('div');
    rot.className = 'sw-rot';
    rot.style.transform = 'rotate(' + q1(deg) + 'deg)';
    rot.append(shipNode(g));
    wrap.append(rot);
    layer.append(wrap);
  }

  // ------------------------------------------------------------------ the active save
  function activeOf() {
    const s = st.state !== undefined ? st.state : (typeof S !== 'undefined' && S ? S.state : null);
    return (s && s.active) || null;
  }
  const firmOf = a => { const f = String((a && a.company) || 'eic').toLowerCase(); return /^(eic|mmo|vru)$/.test(f) ? f : 'eic'; };
  const activeKey = a => a ? [a.ship_appearance, a.company, a.pilot, a.map, a.level].join('|') : '';
  function leadName(a) {
    if (!hasGI()) return null;
    if (a && a.ship_appearance) {
      const f = firmOf(a);
      let n = null;
      try { n = typeof shipSprite === 'function' ? shipSprite(a.ship_appearance, f) : null; } catch (e) { n = null; }
      if (n && /_top$/.test(n) && entry(n)) return n;
      const base = String(a.ship_appearance).replace(/^ship_/, '').split('_')[0];
      const own = pick([base + '_top', base + '-' + f + '_top']);
      if (own) return own;
    }
    return pick(['goliath_top']);
  }
  // escorts in the company's colours: the elite sentinel (dark dart, edges lit in the company colour) and the spearhead; slim
  // silhouettes that leave the lead the largest mass of the group
  const escNames = f => [pick(['s-elite-' + f + '_top', 's-elite-eic_top', 'solaris_top']), pick(['spearhead-' + f + '_top', 'spearhead-eic_top', 'vengeance_top'])];

  // ------------------------------------------------------------------ measuring the header band
  function measure() {
    const sky = st.sky, main = sky && sky.parentElement;
    if (!main || !sky.isConnected) return null;
    const F = frameOf(sky);
    if (F.W < 200 || F.H < 120) return null;
    const rel = b => [b.left - F.left, b.top - F.top, b.right - F.left, b.bottom - F.top];
    const top = main.querySelector(':scope > .topbar');
    const band = top ? rel(top.getBoundingClientRect()) : [0, 0, F.W, 132];
    // the title block: where its text ends (heading, subtitle, page badge)
    let tx = band[0] + 28;
    const rg = document.createRange();
    for (const id of ['page-title', 'page-sub']) {
      const el = document.getElementById(id);
      if (!el || !el.firstChild) continue;
      rg.selectNodeContents(el);
      const b = rg.getBoundingClientRect();
      if (b.width > 0) tx = Math.max(tx, b.right - F.left);
    }
    if (st.badge && st.badge.isConnected) tx = Math.max(tx, st.badge.getBoundingClientRect().right - F.left);
    // the title block's scrim (theme.css .topbar > div::before) darkens whatever is under it: the fleet stays right of it
    const block = document.getElementById('page-title') && document.getElementById('page-title').parentElement;
    if (block) {
      const ps = getComputedStyle(block, '::before'), right = parseFloat(ps.right);
      if (ps.content && ps.content !== 'none' && ps.position === 'absolute' && isFinite(right))
        tx = Math.max(tx, block.getBoundingClientRect().right - F.left - right - 40);
    }
    // the status pills (top right) and the room kept for them: theme.css --sw-pills-h (the pills' strip), --sw-ruler-h (the tick
    // ruler at the bottom), --sw-pill-reserve (the least width kept for them, else 300 px); 30 px to spare beside the pills there
    // are now (when their text changes, swSceneOnState measures again: the fleet gives way to longer pills and grows back after)
    const tr = document.getElementById('top-right');
    const pr = tr && tr.childElementCount ? rel(tr.getBoundingClientRect()) : null;
    st.pillsText = tr ? tr.textContent : '';
    const cs = top ? getComputedStyle(top) : null, num = (n, d) => { const v = cs && parseFloat(cs.getPropertyValue(n)); return isFinite(v) && v > 0 ? v : d; };
    const padR = (cs && parseFloat(cs.paddingRight)) || 18;
    const zone = [Math.min(pr ? pr[0] - 30 : Infinity, band[2] - padR - num('--sw-pill-reserve', 300)) - 14, band[1] - 10, band[2] + 10,
      Math.max(pr ? pr[3] : 0, band[1] + num('--sw-pills-h', 44)) + 6];
    return { F, band, tx, zone, ruler: num('--sw-ruler-h', 8) };
  }

  // ------------------------------------------------------------------ the fleet's place in the band
  const HEADINGS = [72, 80, 88, 64, 96, 104];
  // escort formations: [x, y] of each escort from the lead (in lead sizes); a staggered line (the band's full height) and a step
  // climbing to the upper left (the lead under the pills, the escorts beside them); escort sizes
  const FORMS = [[[-1.04, .2], [-2.02, -.12]], [[-1.02, -.36], [-1.96, -.72]]], ESC_K = [.7, .62];
  function segHits(p, q, b) {
    for (let i = 0; i <= 16; i++) {
      const x = p[0] + (q[0] - p[0]) * i / 16, y = p[1] + (q[1] - p[1]) * i / 16;
      if (x > b[0] && x < b[2] && y > b[1] && y < b[3]) return true;
    }
    return false;
  }
  function planBand(M, a, tagWH, wpW) {
    const { band, tx, zone } = M;
    const xMin = tx + 34, xMax = band[2] - 12, yMin = band[1] + 4, yMax = band[3] - M.ruler - 5;
    if (xMax - xMin < 90 || yMax - yMin < 40) return null;
    const free = b => b[0] >= xMin && b[2] <= xMax && b[1] >= yMin && b[3] <= yMax && !hit(b, zone);
    const lead = leadName(a), esc = escNames(firmOf(a));
    // the formation at size s with ne escorts: the first formation and heading that fits; of its free places the middle one
    // (the group sits centred in its room instead of pressed to an edge)
    const fitAt = (s, ne) => {
      const g0 = geo(lead, s, 'heavy'), gs = ESC_K.slice(0, ne).map((k, i) => geo(esc[i], s * k, 'slim'));
      for (const form of FORMS) for (const hd of HEADINGS) {
        const off = form.slice(0, ne).map(([u, v]) => [u * s, v * s]);
        const rel = [grow(rbox(g0, 0, 0, hd), 6)].concat(gs.map((g, i) => grow(rbox(g, off[i][0], off[i][1], hd), 3)));
        const ext = union(rel), x0 = xMin - ext[0], x1 = xMax - ext[2], y0 = yMin - ext[1], y1 = yMax - ext[3];
        if (x1 < x0 || y1 < y0) continue;
        const yc = (y0 + y1) / 2, near = [], bare = [];
        for (let x = x1; x >= x0; x -= 6) for (const dy of [0, -8, 8, -16, 16, -24, 24, -32, 32]) {
          const y = yc + dy;
          if (y < y0 || y > y1) continue;
          const boxes = rel.map(b => shift(b, x, y));
          if (boxes.some(b => hit(b, zone))) continue;
          const wp = placeWp([x, y], s, hd, g0, boxes, free, wpW, zone);
          if (!wp) continue;
          const tag = tagWH ? placeTag(boxes[0], tagWH, boxes, wp, free) : null;
          (tag || !tagWH ? near : bare).push({ x, y, boxes, wp, tag });
          break;                                  // one place per x is enough
        }
        let c = near.length ? near[near.length >> 1] : null;
        if (!c && bare.length) {                  // no room beside the brackets: the nearest free spot, joined by a leader line
          c = bare[bare.length >> 1];
          c.tag = placeTagFar(c.boxes[0], tagWH, c.boxes, c.wp, free);
          if (!c.tag) c = null;
        }
        if (!c) continue;
        const plan = { s, hd, lead: { g: g0, x: c.x, y: c.y }, esc: gs.map((g, i) => ({ g, x: c.x + off[i][0], y: c.y + off[i][1] })), wp: c.wp, tag: c.tag,
          xMin, xMax, yMin, yMax };
        plan.keep = c.boxes.concat([c.wp.keep], c.tag ? [c.tag] : []);
        return plan;
      }
      return null;
    };
    // the largest size that fits (coarse steps, then fine)
    const fitBest = (ne, lo, hi) => {
      if (lo > hi) return null;
      let p = null, s = hi;
      const steps = [];
      for (let t = hi; t > lo; t -= 8) steps.push(t);
      steps.push(lo);
      for (s of steps) if ((p = fitAt(s, ne))) break;
      if (!p) return null;
      for (let t = Math.min(hi, s + 6); t > s; t -= 2) { const q = fitAt(t, ne); if (q) return q; }
      return p;
    };
    const sMax = Math.max(34, Math.min(100, Math.round(yMax - yMin - 4)));
    // two escorts unless one escort allows a clearly bigger fleet (+15 %); none only when nothing else fits
    let plan = fitBest(2, 48, sMax);
    const one = fitBest(1, Math.max(42, plan ? Math.ceil(plan.s * 1.15) : 42), sMax);
    if (one && (!plan || one.s * 1.18 > plan.s * 1.36)) plan = one;
    if (!plan) plan = fitBest(0, 30, sMax);
    if (plan && xMax - xMin >= 560) plan.far = placeFar(plan, free);
    return plan;
  }
  // the waypoint: straight ahead of the lead, its label (the save's map) beside it; the course line must not run under the pills.
  // Never closer than the heading mark on the inner ring (0.98 s + 9 px) plus the diamond's ticks (10 px) and some air
  function placeWp(L, s, hd, g0, boxes, free, wpW, zone) {
    const t = hd * Math.PI / 180, fx = Math.sin(t), fy = -Math.cos(t), nose = rpt(L[0], L[1], hd, 0, g0.rect[1]), kMin = .98 + 25 / s;
    for (const k of [1.45, 1.3, 1.6, 1.15, 1.8, 1.02, 2.05, 2.35]) {
      if (k < kMin) continue;
      const wx = L[0] + fx * s * k, wy = L[1] + fy * s * k, dia = [wx - 11, wy - 11, wx + 11, wy + 11];   // the diamond and its ticks
      for (const side of wpW ? [1, -1] : [0]) {
        const lab = side > 0 ? [wx + 13, wy - 9, wx + 13 + wpW, wy + 9] : side < 0 ? [wx - 13 - wpW, wy - 9, wx - 13, wy + 9] : null;
        const all = lab ? [dia, lab] : [dia];
        if (!all.every(free) || all.some(b => boxes.some(o => hit(o, b)))) continue;
        if (segHits(nose, [wx, wy], zone)) continue;
        return { x: wx, y: wy, lab, nose, fx, fy, keep: union(all) };
      }
    }
    return null;
  }
  // the pilot tag: beside a corner of the lead's brackets, off the course line
  const tagOk = (b, boxes, wp, free) => free(b) && !boxes.some(o => hit(o, b)) && !hit(b, grow(wp.keep, 4)) && !segHits(wp.nose, [wp.x, wp.y], grow(b, 3));
  function placeTag(lb, [tw, th], boxes, wp, free) {
    const C = [[lb[2] + 2, lb[3] - th - 4], [lb[2] - tw, lb[3] + 3], [lb[0] + 4, lb[3] + 3], [lb[2] + 2, lb[1] + 4],
      [lb[2] - tw, lb[1] - th - 3], [lb[0] + 4, lb[1] - th - 3], [lb[0] - tw - 2, lb[3] - th - 4], [lb[0] - tw - 2, lb[1] + 4]];
    for (const [x, y] of C) {
      const b = [x, y, x + tw, y + th];
      if (tagOk(b, boxes, wp, free)) return b;
    }
    return null;
  }
  // ... or the free spot nearest to the brackets (within 72 px), joined to them by a leader line
  function placeTagFar(lb, [tw, th], boxes, wp, free) {
    let best = null, bd = 72;
    for (let x = lb[0] - tw - 72; x <= lb[2] + 72; x += 6) for (let y = lb[1] - th - 40; y <= lb[3] + 40; y += 4) {
      const b = [x, y, x + tw, y + th];
      const d = Math.hypot(Math.max(lb[0] - b[2], b[0] - lb[2], 0), Math.max(lb[1] - b[3], b[1] - lb[3], 0));
      if (d < bd && tagOk(b, boxes, wp, free)) { best = b; bd = d; }
    }
    return best;
  }
  // a distant contact under lock (hologram tint): only where there is room to spare, well away from the formation
  function placeFar(plan, free) {
    const g = geo(pick(['hammerclaw_top', 'zephyr_top', 'hecate_top']), 28, 'slim'), hd = 248;
    const rel = grow(rbox(g, 0, 0, hd), 13), L = plan.lead, away = plan.keep.map(b => grow(b, 34));
    for (let x = plan.xMax - rel[2]; x >= plan.xMin - rel[0]; x -= 8) {
      for (const y of [plan.yMin - rel[1], (plan.yMin + plan.yMax) / 2, plan.yMax - rel[3]]) {
        const b = shift(rel, x, y);
        if (!free(b) || away.some(o => hit(o, b)) || Math.hypot(x - L.x, y - L.y) < plan.s * 2.4) continue;
        if (segHits(plan.wp.nose, [plan.wp.x, plan.wp.y], grow(b, 10))) continue;
        return { g, x, y, hd, box: grow(rbox(g, x, y, hd), 5) };
      }
    }
    return null;
  }

  // ------------------------------------------------------------------ drawing the header band
  function crispBox(G, b, w) {   // a box on the device grid for lines of w device px
    const o = w % 2 ? .5 : 0;
    return [Math.round(G.X(b[0])) + o, Math.round(G.Y(b[1])) + o, Math.round(G.X(b[2])) - o, Math.round(G.Y(b[3])) - o];
  }
  function brackets(G, b, len, color, op, w) {
    const [x0, y0, x1, y1] = crispBox(G, b, w), l = Math.round(len);
    return '<path d="M' + x0 + ' ' + (y0 + l) + 'V' + y0 + 'H' + (x0 + l) + 'M' + (x1 - l) + ' ' + y0 + 'H' + x1 + 'V' + (y0 + l)
      + 'M' + x1 + ' ' + (y1 - l) + 'V' + y1 + 'H' + (x1 - l) + 'M' + (x0 + l) + ' ' + y1 + 'H' + x0 + 'V' + (y1 - l)
      + '" stroke="' + color + '" stroke-opacity="' + op + '" stroke-width="' + w + '" stroke-linecap="square"/>';
  }
  function makeLabel(cls, parts) {
    const d = document.createElement('div');
    d.className = cls;
    for (const [tag, text] of parts) { const e = document.createElement(tag); if (text) e.textContent = text; d.append(e); }
    return d;
  }
  function drawBand(M, a) {
    const layer = st.band;
    layer.textContent = '';
    const { F, band } = M, G = gridOf(F), W = F.W, bb = band[3], dpr = F.dpr;
    // the labels first: their size is part of the plan (real data only: the pilot and level, the save's map)
    const tag = a && a.pilot ? makeLabel('sw-tag', [['span', String(a.pilot)]].concat(a.level ? [['i', ''], ['b', String(a.level)]] : [])) : null;
    const wpl = a && a.map ? makeLabel('sw-wp', [['span', String(a.map)]]) : null;
    for (const e of [tag, wpl]) if (e) { e.classList.add('sw-measure'); layer.append(e); }
    const tagWH = tag ? [Math.ceil(tag.offsetWidth), Math.ceil(tag.offsetHeight)] : null, wpW = wpl ? Math.ceil(wpl.offsetWidth) : 0;
    let plan = planBand(M, a, tagWH, wpW);
    if (!plan && tag) { tag.remove(); plan = planBand(M, a, null, wpW); }      // no room for the pilot tag: the fleet without it
    if (!plan && wpl) { wpl.remove(); plan = planBand(M, a, null, 0); }
    st.keep = plan ? plan.keep : [];                  // for checks: the boxes the fleet, its waypoint and its tag hold (layer px)
    st.lastPlan = plan ? { size: plan.s, heading: plan.hd, escorts: plan.esc.length, far: !!plan.far, lead: [q1(plan.lead.x), q1(plan.lead.y)],
      lead_sprite: plan.lead.g.name, tag: plan.tag && plan.tag.map(q1), waypoint: [q1(plan.wp.x), q1(plan.wp.y)], room: [q1(plan.xMin), q1(plan.xMax), q1(plan.yMin), q1(plan.yMax)],
      zone: M.zone.map(q1) } : null;
    const xMin = plan ? plan.xMin : M.tx + 34;
    let defs = '', s = '';
    // the tactical area: fades in right of the title block, ends at the band's lower edge
    defs += '<linearGradient id="sws-h-fade" gradientUnits="userSpaceOnUse" x1="' + q1(G.X(xMin - 70)) + '" y1="0" x2="' + q1(G.X(xMin + 6)) + '" y2="0">'
      + '<stop offset="0" stop-color="#000"/><stop offset="1" stop-color="#fff"/></linearGradient>'
      + '<mask id="sws-h-mask" maskUnits="userSpaceOnUse" x="0" y="0" width="' + q1(G.D(W) + 2) + '" height="' + q1(G.Y(bb)) + '">'
      + '<rect x="0" y="' + q1(G.Y(band[1])) + '" width="' + q1(G.D(W) + 2) + '" height="' + q1(G.D(bb - band[1])) + '" fill="url(#sws-h-fade)"/></mask>';
    // sparse sector marks and a few faint points of light
    const R = rng(7 + Math.round(W));
    let cross = '', dots = '';
    for (let x = xMin + 60; x < W - 20; x += 128) for (const y of [band[1] + 28, bb - 34]) {
      const cx = G.PX(x), cy = G.PY(y), l = Math.round(G.D(3));
      cross += 'M' + (cx - l) + ' ' + cy + 'h' + (2 * l) + 'M' + cx + ' ' + (cy - l) + 'v' + (2 * l);
    }
    for (let i = 0; i < Math.round(W / 70); i++) {
      const x = xMin + R() * (W - xMin), y = band[1] + 6 + R() * (bb - band[1] - 22);
      dots += 'M' + Math.floor(G.X(x)) + ' ' + Math.floor(G.Y(y)) + 'h1v1h-1z';
    }
    s += '<path d="' + cross + '" stroke="#5a9bef" stroke-opacity=".16"/><path d="' + dots + '" fill="#cfe4ff" fill-opacity=".42"/>';
    if (plan) {
      const L = plan.lead, S = plan.s, LX = G.X(L.x), LY = G.Y(L.y);
      // range rings around the lead, bearing ticks on the inner one, a heading mark
      for (const [k, op, dash] of [[.98, .26, 0], [1.96, .15, 1], [2.96, .11, 0], [3.96, .08, 1]])
        s += '<circle cx="' + q1(LX) + '" cy="' + q1(LY) + '" r="' + q1(G.D(S * k)) + '" stroke="#5a9bef" stroke-opacity="' + op + '"'
          + (dash ? ' stroke-dasharray="' + q1(G.D(2)) + ' ' + q1(G.D(6)) + '"' : '') + '/>';
      let tk = '', mj = '';
      const r0 = G.D(S * .98);
      for (let k = 0; k < 36; k++) {
        const t = k * 10 * Math.PI / 180, major = k % 9 === 0, l = G.D(major ? 7 : 3.5), c = Math.sin(t), d = -Math.cos(t);
        const seg = 'M' + q1(LX + c * r0) + ' ' + q1(LY + d * r0) + 'L' + q1(LX + c * (r0 + l)) + ' ' + q1(LY + d * (r0 + l));
        if (major) mj += seg; else tk += seg;
      }
      s += '<path d="' + tk + '" stroke="#5a9bef" stroke-opacity=".34"/><path d="' + mj + '" stroke="#8cc6ff" stroke-opacity=".6"/>';
      const ht = plan.hd * Math.PI / 180, hr = r0 + G.D(3);
      const bug = [[0, 0], [-4, -6], [4, -6]].map(([u, v]) => { const x = u * dpr, y = v * dpr - hr; return [LX + x * Math.cos(ht) - y * Math.sin(ht), LY + x * Math.sin(ht) + y * Math.cos(ht)]; });
      s += '<path d="M' + bug.map(p => q1(p[0]) + ' ' + q1(p[1])).join('L') + 'z" fill="#8cc6ff" fill-opacity=".85"/>';
      // engine trails: 1 px, fading
      let n = 0;
      const trail = (g, x, y, hd, len, op) => {
        for (const [ex, ey] of g.eng) {
          const p = rpt(x, y, hd, ex, ey), t = hd * Math.PI / 180, q = [p[0] - Math.sin(t) * len, p[1] + Math.cos(t) * len], id = 'sws-h-t' + (n++);
          defs += '<linearGradient id="' + id + '" gradientUnits="userSpaceOnUse" x1="' + q1(G.X(p[0])) + '" y1="' + q1(G.Y(p[1])) + '" x2="' + q1(G.X(q[0])) + '" y2="' + q1(G.Y(q[1])) + '">'
            + '<stop offset="0" stop-color="#b4dcff" stop-opacity="' + op + '"/><stop offset=".3" stop-color="#5a9bef" stop-opacity="' + q2(op * .4) + '"/>'
            + '<stop offset="1" stop-color="#5a9bef" stop-opacity="0"/></linearGradient>';
          s += '<path d="M' + q1(G.X(p[0])) + ' ' + q1(G.Y(p[1])) + 'L' + q1(G.X(q[0])) + ' ' + q1(G.Y(q[1])) + '" stroke="url(#' + id + ')"/>';
        }
      };
      trail(L.g, L.x, L.y, plan.hd, S * 2.6, .7);
      plan.esc.forEach(e => trail(e.g, e.x, e.y, plan.hd, S * 2.1, .55));
      if (plan.far) trail(plan.far.g, plan.far.x, plan.far.y, plan.far.hd, 46, .4);
      // the course line to the waypoint, the waypoint diamond
      const wp = plan.wp, a0 = [wp.nose[0] + wp.fx * 5, wp.nose[1] + wp.fy * 5], a1 = [wp.x - wp.fx * 10, wp.y - wp.fy * 10];
      s += '<path d="M' + q1(G.X(a0[0])) + ' ' + q1(G.Y(a0[1])) + 'L' + q1(G.X(a1[0])) + ' ' + q1(G.Y(a1[1])) + '" stroke="#8cc6ff" stroke-opacity=".55" stroke-dasharray="'
        + q1(G.D(3)) + ' ' + q1(G.D(4)) + '"/>';
      const wx = G.PX(wp.x), wy = G.PY(wp.y), r = Math.round(G.D(5)), t1 = Math.round(G.D(7.5)), t2 = Math.round(G.D(10));
      s += '<path d="M' + wx + ' ' + (wy - r) + 'L' + (wx + r) + ' ' + wy + 'L' + wx + ' ' + (wy + r) + 'L' + (wx - r) + ' ' + wy + 'z" fill="#08121d" stroke="#9fd0ff"/>'
        + '<path d="M' + wx + ' ' + (wy - t2) + 'V' + (wy - t1) + 'M' + wx + ' ' + (wy + t1) + 'V' + (wy + t2) + 'M' + (wx - t2) + ' ' + wy + 'H' + (wx - t1)
        + 'M' + (wx + t1) + ' ' + wy + 'H' + (wx + t2) + '" stroke="#8cc6ff" stroke-opacity=".6"/>'
        + '<rect x="' + (wx - 1.5) + '" y="' + (wy - 1.5) + '" width="3" height="3" fill="#e6f4ff"/>';
      // targeting brackets on the lead; a lock on the distant contact
      const bw = Math.max(1, Math.round(dpr * 1.1));
      const lb = grow(rbox(L.g, L.x, L.y, plan.hd), 4);
      s += brackets(G, lb, Math.min(G.D(10), G.D((lb[2] - lb[0]) * .2)), '#a9d4ff', .95, bw);
      if (plan.tag) {        // a tag set apart: a leader line from the nearest bracket corner
        const t = plan.tag, gx = Math.max(lb[0] - t[2], t[0] - lb[2], 0), gy = Math.max(lb[1] - t[3], t[1] - lb[3], 0);
        if (Math.hypot(gx, gy) > 9) {
          const cxs = (t[0] + t[2]) / 2 < (lb[0] + lb[2]) / 2 ? lb[0] : lb[2], cys = (t[1] + t[3]) / 2 < (lb[1] + lb[3]) / 2 ? lb[1] : lb[3];
          const ex = Math.max(t[0], Math.min(t[2], cxs)), ey = Math.max(t[1], Math.min(t[3], cys));
          const X0 = G.PX(cxs), Y0 = G.PY(cys), X1 = G.PX(ex), Y1 = G.PY(ey);
          s += '<path d="M' + X0 + ' ' + Y0 + 'H' + X1 + 'V' + Y1 + '" stroke="#5a9bef" stroke-opacity=".6"/><rect x="' + (X0 - 1.5) + '" y="' + (Y0 - 1.5) + '" width="3" height="3" fill="#a9d4ff"/>';
        }
      }
      if (plan.far) {
        const f = plan.far, fr = (f.box[2] - f.box[0]) / 2 + 4;
        s += brackets(G, f.box, G.D(4), '#4dbb8a', .9, Math.max(1, Math.round(dpr)))
          + '<circle cx="' + q1(G.X(f.x)) + '" cy="' + q1(G.Y(f.y)) + '" r="' + q1(G.D(fr)) + '" stroke="#4dbb8a" stroke-opacity=".5" stroke-dasharray="'
          + q1(G.D(2)) + ' ' + q1(G.D(3)) + '"/>';
      }
    }
    const holder = document.createElement('div');
    holder.innerHTML = svgOpen(F, W, bb, 'sw-band-plot') + '<defs>' + defs + '</defs><g mask="url(#sws-h-mask)">' + s + '</g></svg>';
    layer.prepend(holder.firstChild);
    if (!plan) { for (const e of [tag, wpl]) if (e) e.remove(); return; }
    // the ships (the lead last: on top). The lead carries a rim light, one device pixel wide and without blur: bright along its upper
    // edge, faint along its rear, cool blue along its lower edge, so a dark design keeps its outline on the dark band
    if (plan.far) placeShip(layer, plan.far.g, plan.far.x, plan.far.y, plan.far.hd, 'far');
    plan.esc.slice().reverse().forEach(e => placeShip(layer, e.g, e.x, e.y, plan.hd, 'escort'));
    const px = q3(1 / dpr);
    placeShip(layer, plan.lead.g, plan.lead.x, plan.lead.y, plan.hd, 'lead', 'drop-shadow(0 -' + px + 'px 0 rgba(214, 236, 255, .95)) drop-shadow(-'
      + px + 'px 0 0 rgba(170, 214, 255, .55)) drop-shadow(0 ' + px + 'px 0 rgba(70, 130, 210, .6))');
    // the labels on whole device pixels
    const put = (e, x, y) => { e.style.left = q3(G.cssX(x)) + 'px'; e.style.top = q3(G.cssY(y)) + 'px'; e.classList.remove('sw-measure'); layer.append(e); };
    if (tag && plan.tag) put(tag, plan.tag[0], plan.tag[1]); else if (tag) tag.remove();
    if (wpl && plan.wp.lab) put(wpl, plan.wp.lab[0], plan.wp.lab[1]); else if (wpl) wpl.remove();
  }

  // ------------------------------------------------------------------ the backdrop: the rendered picture (images/scene/backdrop.webp)
  // An original render made for this panel (2026-12-12, user: "фон сделай красиво как я просил", in the style of their reference
  // pictures): the night side of a planet with its lit atmosphere at the lower right, an artificial moon half built over by a city at
  // the upper right, a dark green and blue nebula. theme_scene.css paints it on .sw-back (cover, anchored top right); here only its
  // planet is known, so the low formation flies over the real limb. In the 2400 x 1600 picture the limb is a circle: centre
  // (1914, 1833), radius 1065.
  const BACK = { w: 2400, h: 1600, cx: 1914, cy: 1833, r: 1065 };
  function planetOf(W, H) {
    const k = Math.max(W / BACK.w, H / BACK.h), ox = W - BACK.w * k;     // cover, anchored to the top right
    const Rp = BACK.r * k, cx = ox + BACK.cx * k, cy = BACK.cy * k;
    return { Rp, lift: Math.max(0, H - (cy - Rp)), cx, cy, limb: x => cy - Math.sqrt(Math.max(0, Rp * Rp - (x - cx) * (x - cx))) };
  }
  function drawBack() {
    st.back.textContent = '';                    // the picture is the layer's own background (theme_scene.css)
  }

  // ------------------------------------------------------------------ the low formation: only where the page leaves room for all of it
  const LOW = [   // [names], size, x from the leader, height above the limb, vector kind (a loose echelon flying right along the orbit)
    [['goliath-x-ocean_top', 'goliath-x_top', 'goliath_top'], 58, 0, 28, 'heavy'],
    [['solace-ocean_top', 'solace_top', 'goliath_top'], 48, -86, 48, 'heavy'],
    [['hyperion_top', 'pusat-ocean_top', 'zephyr_top'], 40, -78, 6, 'slim'],
  ];
  const LOW_FITS = [[1, 2.4], [1, 1.4], [.82, 1]];       // [scale, trail length in ship sizes], the first that fits somewhere
  const LOW_DY = [0, -14, -28, -42, -56, -70, -84, 12];   // the group's height over the limb: as drawn, lower over the planet, a little higher
  // the room the page leaves: the content's children (its plates and rows) in layer px, 14 px around each. A page that scrolls brings
  // each of them past every height of its column, so then each one stands for its whole column (only the gutter beside it is free).
  // null while the page is still loading (only panel.js's spinner): what is drawn stays until the page is there
  function roomOf(F) {
    const c = document.getElementById('content');
    if (!c || !c.isConnected) return null;
    const one = c.childElementCount === 1 ? c.firstElementChild : null;
    if (one && one.matches('.empty') && one.querySelector('.spin')) return null;
    const scrolls = c.scrollHeight > c.clientHeight + 1 || c.scrollWidth > c.clientWidth + 1;
    const r = c.getBoundingClientRect(), boxes = [];
    for (const el of c.children) {
      const b = el.getBoundingClientRect();
      if (!b.width || !b.height) continue;
      boxes.push(scrolls ? [b.left - F.left - 14, -1e6, b.right - F.left + 14, 1e6]
        : [b.left - F.left - 14, b.top - F.top - 14, b.right - F.left + 14, b.bottom - F.top + 14]);
    }
    // the free frame: under the header band, left of the content's scroll bar, 8 px from the layer's other edges
    return { boxes, scrolls, frame: [8, r.top - F.top + 10, r.right - F.left - (c.offsetWidth - c.clientWidth) - 10, F.H - 8] };
  }
  // the first place where the ships and the visible part of their trails (3/4: the rest has faded out) touch nothing: the largest
  // scale first, then the place nearest to the group's own spot (91.5 % of the width, as high over the limb as drawn; 1 px lower
  // counts as 6 px aside, so it rather flies a little lower than far from the right); null: no room, the formation is left out
  function planLow(F, room) {
    const P = planetOf(F.W, F.H), fr = room.frame;
    const free = b => b[0] >= fr[0] && b[1] >= fr[1] && b[2] <= fr[2] && b[3] <= fr[3] && !room.boxes.some(o => hit(o, b));
    const pref = F.W * .915, spots = [];
    for (let x = pref % 8; x < F.W; x += 8) for (const dy of LOW_DY) spots.push([x, dy, Math.abs(x - pref) + 6 * Math.abs(dy)]);
    spots.sort((p, q) => p[2] - q[2]);
    for (const [k, tk] of LOW_FITS) {
      const gs = LOW.map(([names, size, , , kind]) => geo(pick(names), size * k, kind));
      const at = (x0, dy) => {
        const ships = [];
        for (let i = 0; i < LOW.length; i++) {
          const g = gs[i], x = x0 + LOW[i][2] * k, rr = P.Rp + LOW[i][3] * k + dy;
          const th = Math.asin(Math.max(-1, Math.min(1, (x - P.cx) / rr))), y = P.cy - rr * Math.cos(th), hd = 90 + th * 180 / Math.PI;
          if (!free(grow(rbox(g, x, y, hd), 3))) return null;
          const len = LOW[i][1] * k * tk, t = hd * Math.PI / 180, tr = [];
          for (const [ex, ey] of g.eng) {
            const p = rpt(x, y, hd, ex, ey), q = [p[0] - Math.sin(t) * len * .75, p[1] + Math.cos(t) * len * .75];
            if (!free(grow([Math.min(p[0], q[0]), Math.min(p[1], q[1]), Math.max(p[0], q[0]), Math.max(p[1], q[1])], 2))) return null;
            tr.push(p);
          }
          ships.push({ g, x, y, hd, len, eng: tr });
        }
        return ships;
      };
      for (const [x0, dy] of spots) {
        const ships = at(x0, dy);
        if (ships) return { k, tk, dy, x0, ships };
      }
    }
    return null;
  }
  function drawLow(M, plan) {
    const layer = st.low;
    layer.textContent = '';
    if (!plan) return;
    const { F } = M, G = gridOf(F);
    let defs = '', s = '';
    plan.ships.forEach((sh, i) => sh.eng.forEach((p, j) => {     // 1 px trails, fading
      const t = sh.hd * Math.PI / 180, q = [p[0] - Math.sin(t) * sh.len, p[1] + Math.cos(t) * sh.len], id = 'sws-l-t' + i + '-' + j;
      defs += '<linearGradient id="' + id + '" gradientUnits="userSpaceOnUse" x1="' + q1(G.X(p[0])) + '" y1="' + q1(G.Y(p[1])) + '" x2="' + q1(G.X(q[0])) + '" y2="' + q1(G.Y(q[1])) + '">'
        + '<stop offset="0" stop-color="#b8fff0" stop-opacity=".6"/><stop offset=".3" stop-color="#4dbb8a" stop-opacity=".22"/><stop offset="1" stop-color="#4dbb8a" stop-opacity="0"/></linearGradient>';
      s += '<path d="M' + q1(G.X(p[0])) + ' ' + q1(G.Y(p[1])) + 'L' + q1(G.X(q[0])) + ' ' + q1(G.Y(q[1])) + '" stroke="url(#' + id + ')"/>';
    }));
    const holder = document.createElement('div');
    holder.innerHTML = svgOpen(F, F.W, F.H, 'sw-low-plot') + '<defs>' + defs + '</defs>' + s + '</svg>';
    layer.append(holder.firstChild);
    // the ships in their own colours, lit from below by the atmosphere: a sharp 1 device px rim (no blur)
    const rim = 'drop-shadow(0 ' + q3(1 / F.dpr) + 'px 0 rgba(95, 227, 184, .75))';
    for (const sh of plan.ships) placeShip(layer, sh.g, sh.x, sh.y, sh.hd, 'low', rim);
  }

  // ------------------------------------------------------------------ the page badge (first item of the title block)
  function drawBadge(id) {
    const h1 = document.getElementById('page-title'), block = h1 && h1.parentElement;
    if (!block) return;
    let b = block.querySelector(':scope > .sw-pagebadge');
    if (!b) { b = document.createElement('div'); b.className = 'sw-pagebadge'; b.setAttribute('aria-hidden', 'true'); block.prepend(b); }
    st.badge = b;
    const dpr = window.devicePixelRatio || 1, key = id + '|' + dpr + '|' + (typeof navIcon === 'function' ? 1 : 0);
    if (b.dataset.key !== key) {
      b.dataset.key = key;
      // a hexagonal plate (pointed at the sides, flat on top, like the buttons and the sidebar's sockets; user 2026-12-12: "в гексагонах")
      // drawn on the device grid: outer and inner rims, a lit top edge, rim ticks, a status light (theme_scene.css colours it by the
      // badge's data-live: dark, green while the game runs, blue while it starts, red when something crashed)
      const D = Math.round(48 * dpr), c = Math.round(D * .25), i4 = Math.max(3, Math.round(dpr * 4)), ci = c - Math.round(i4 * .5);
      const oct = (o, cut) => 'M' + (cut + o) + ' ' + o + 'H' + (D - cut - o) + 'L' + (D - o) + ' ' + (D / 2) + 'L' + (D - cut - o) + ' ' + (D - o)
        + 'H' + (cut + o) + 'L' + o + ' ' + (D / 2) + 'z';
      const tl = Math.max(2, Math.round(dpr * 3)), mid = Math.floor(D / 2) + .5;
      const ls = Math.max(3, Math.round(dpr * 2.4)), lx = Math.round(D / 2 + c * .55), ly = i4 + Math.round(dpr * 2), core = ls > 3 ? 2 : 1, co = Math.floor((ls - core) / 2);
      b.innerHTML = '<svg class="sw-pb-plate" xmlns="' + NS + '" width="48" height="48" viewBox="0 0 ' + D + ' ' + D + '" fill="none" aria-hidden="true">'
        + '<path d="' + oct(.5, c) + '" fill="#0a1624" stroke="#2c4f74"/>'
        + '<path d="' + oct(i4 + .5, ci) + '" fill="#0d1d2e" stroke="#18314b"/>'
        + '<path d="M' + (c + .5) + ' .5H' + (D - c - .5) + '" stroke="#7dbdff"/><path d="M' + (c + 1.5) + ' 1.5H' + (D - c - 1.5) + '" stroke="#3d78b8" stroke-opacity=".7"/>'
        + '<path d="M' + mid + ' ' + (D - 1 - tl) + 'v' + tl + 'M1 ' + mid + 'h' + tl + 'M' + (D - 1 - tl) + ' ' + mid + 'h' + tl + '" stroke="#3a6a99"/>'
        + '<rect class="sw-pb-led" x="' + lx + '" y="' + ly + '" width="' + ls + '" height="' + ls + '" fill="#10202f"/>'
        + '<rect class="sw-pb-core" x="' + (lx + co) + '" y="' + (ly + co) + '" width="' + core + '" height="' + core + '" fill="#1d3a55"/>'
        + '</svg>';
      const p = typeof PAGES !== 'undefined' && Array.isArray(PAGES) ? PAGES.find(x => x.id === id) : null;
      let ic = null;
      try { ic = typeof navIcon === 'function' ? navIcon(id, p ? p.ic : '') : null; } catch (err) { ic = null; }
      if (!ic && typeof icon === 'function') ic = icon(p ? p.ic : 'play');
      if (ic) {
        const isz = Math.round(30 * dpr / 2) * 2 / dpr, off = (D - isz * dpr) / 2 / dpr;    // whole device pixels, centred
        const box = document.createElement('span');
        box.className = 'sw-pb-icon';
        box.style.cssText = 'left:' + q3(off) + 'px;top:' + q3(off) + 'px;width:' + q3(isz) + 'px;height:' + q3(isz) + 'px';
        box.append(ic);
        b.append(box);
      }
    }
    setLive(b);
    snapBadge(b);
  }
  // the game's state from the last status poll, for the status lights: 'on' the client runs, 'srv' only the game server runs, 'busy'
  // the game is starting, 'err' a process crashed, '' all off. The badge's light shows it (data-live) and so do the launch console's
  // lights (theme.css reads body[data-sw-live])
  function liveOf(d) {
    const p = d && d.processes, g = p && p.servers && p.servers.game, w = p && p.servers && p.servers.web, c = p && p.client;
    if (!p) return '';
    if (d.play && d.play.running) return 'busy';
    if ([g, w, c].some(x => x && x.state === 'crashed')) return 'err';
    return c && c.state === 'on' ? 'on' : g && g.state === 'on' ? 'srv' : '';
  }
  function setLive(b) {
    const v = liveOf(st.state !== undefined ? st.state : (typeof S !== 'undefined' && S ? S.state : null));
    if (b && (b.dataset.live || '') !== v) b.dataset.live = v;
    if ((document.body.dataset.swLive || '') !== v) document.body.dataset.swLive = v;
  }
  // keep the plate on whole device pixels (its 1 px rims stay sharp)
  function snapBadge(b) {
    const dpr = window.devicePixelRatio || 1;
    b.style.transform = '';
    const r = b.getBoundingClientRect();
    const dx = (Math.round(r.left * dpr) - r.left * dpr) / dpr, dy = (Math.round(r.top * dpr) - r.top * dpr) / dpr;
    if (Math.abs(dx) > .005 || Math.abs(dy) > .005) b.style.transform = 'translate(' + q3(dx) + 'px,' + q3(dy) + 'px)';
  }

  // ------------------------------------------------------------------ keeping it current
  function ensureSky() {
    const main = document.querySelector('.main');
    if (!main) return false;
    let sky = document.getElementById('sw-sky');
    if (sky && sky.parentElement !== main) { sky.remove(); sky = null; }
    if (!sky) {
      sky = document.createElement('div');
      sky.id = 'sw-sky';
      sky.setAttribute('aria-hidden', 'true');
      main.prepend(sky);
    } else if (main.firstElementChild !== sky) main.prepend(sky);
    // the sub-layers, back to front: the backdrop, the low formation, the header band (a new one is drawn from scratch)
    ['sw-back', 'sw-low', 'sw-band'].forEach((cls, i) => {
      let d = sky.querySelector(':scope > .' + cls);
      if (!d) { d = document.createElement('div'); d.className = cls; st.backKey = st.bandKey = st.lowKey = st.roomKey = ''; }
      if (sky.children[i] !== d) sky.insertBefore(d, sky.children[i] || null);
      st[cls.slice(3)] = d;
    });
    if (!st.ro) st.ro = new ResizeObserver(() => st.schedule && st.schedule());
    if (st.sky !== sky) {
      if (st.sky) st.ro.unobserve(st.sky);
      st.sky = sky;
      st.backKey = st.bandKey = st.lowKey = st.roomKey = '';
      st.ro.observe(sky);
    }
    watchContent();
    return true;
  }
  // the page's room for the low formation changes when the content gets other children (a page drawn, a card added) or one of them
  // changes its size: a MutationObserver on the content's own child list, the ResizeObserver on each child
  function watchContent() {
    const c = document.getElementById('content');
    if (!c) return;
    if (!st.mo) st.mo = new MutationObserver(() => { watchKids(); if (st.schedule) st.schedule(); });
    if (st.moTarget !== c) { st.mo.disconnect(); st.mo.observe(c, { childList: true }); st.moTarget = c; }
    watchKids();
  }
  function watchKids() {
    const c = st.moTarget, old = st.kids || new Set(), now = new Set(c && c.isConnected ? c.children : []);
    for (const el of old) if (!now.has(el)) st.ro.unobserve(el);
    for (const el of now) if (!old.has(el)) st.ro.observe(el);
    st.kids = now;
  }
  // every status pill gets its whole text as its title (a pill is capped with an ellipsis; in a crowded row the save's pill drops its
  // label); a title panel.js gave itself (the panel's error message in full) stays
  function titlePills() {
    const tr = document.getElementById('top-right');
    if (!tr) return;
    for (const p of tr.children) {
      if (!p.classList.contains('pill') || (p.hasAttribute('title') && p.title !== p.dataset.swTitle)) continue;
      const t = p.textContent.replace(/\s+/g, ' ').trim();
      if (t && t !== p.title) { p.title = t; p.dataset.swTitle = t; }
    }
  }
  function redraw() {
    if (!ensureSky()) return;
    if (st.badge && st.badge.isConnected) snapBadge(st.badge);
    const M = measure();
    if (!M) return;
    const gi = hasGI() ? 1 : 0, F = M.F;
    const backKey = [q1(F.W), q1(F.H), F.dpr, q2(F.fx), q2(F.fy), Math.round(M.band[3]), gi].join(':');
    if (st.backKey !== backKey) { st.backKey = backKey; drawBack(M); }
    // the low formation: planned again only when the room the page leaves changed; drawn again only when its place changed
    const room = roomOf(F);
    if (room) {
      const roomKey = [backKey, room.scrolls ? 1 : 0, room.frame.concat(...room.boxes).map(v => Math.round(v)).join(',')].join('|');
      if (st.roomKey !== roomKey) {
        st.roomKey = roomKey;
        const t0 = performance.now(), plan = planLow(F, room), ms = q2(performance.now() - t0);
        st.lastLow = plan ? { scale: plan.k, trail: plan.tk, dy: plan.dy, x: q1(plan.x0), scrolls: room.scrolls, ms,
          boxes: plan.ships.map(sh => grow(rbox(sh.g, sh.x, sh.y, sh.hd), 0).map(q1)) } : { hidden: true, scrolls: room.scrolls, ms };
        const lowKey = backKey + '|' + (plan ? [plan.k, plan.tk, plan.dy, q1(plan.x0)].join(',') : '-');
        if (st.lowKey !== lowKey) { st.lowKey = lowKey; drawLow(M, plan); }
      }
    }
    const a = activeOf();
    const bandKey = [backKey, Math.round(M.band[1]), Math.round(M.tx), M.zone.map(v => Math.round(v)).join(','), activeKey(a)].join(':');
    if (st.bandKey !== bandKey) { st.bandKey = bandKey; drawBand(M, a); }
  }
  function schedule() {
    if (st.raf) return;
    st.raf = requestAnimationFrame(() => {
      st.raf = 0;
      if (st.sky && !st.sky.isConnected) { if (st.ro) st.ro.unobserve(st.sky); st.sky = null; }
      redraw();
    });
  }
  st.schedule = schedule;      // the observer calls the newest copy (a second run of this file replaces it)

  // ------------------------------------------------------------------ the hooks (panel.js)
  window.swSceneInit = function () {
    if (ensureSky()) schedule();
  };
  window.swSceneOnPage = function (id) {
    drawBadge(id);
    schedule();
  };
  window.swSceneOnImages = function () {
    schedule();
  };
  // after every status poll: cheap unless the active save's ship / pilot / map / company changed or the status pills changed. panel.js
  // rebuilds the pills on every poll; only a change of their text (server started or stopped, a friend's server...) measures the band
  // again, and the fleet is drawn again only if the room the pills leave it changed (redraw compares the keys). A quiet poll reads no
  // layout and draws nothing
  window.swSceneOnState = function (state) {
    titlePills();
    st.state = state || null;
    setLive(st.badge && st.badge.isConnected ? st.badge : null);
    const key = activeKey(state && state.active);
    if (key !== st.activeKey) { st.activeKey = key; schedule(); return; }
    const tr = document.getElementById('top-right'), txt = tr ? tr.textContent : '';
    if (txt !== st.pillsText) { st.pillsText = txt; schedule(); }
  };
})();
