'use strict';
// Space World of Dark Age look: the player's ship standing in a hangar bay. Hook: swHangar(shipBox, save), called by saves.js (the Saves
// page's .se-scene-ship and the character editor's .se-ship-scene) and panel.js (the in-game Hangar page's .hg-bay).
// The bay is a picture rendered for this panel (2026-12-12, user: "ангар ... ты сам нарисуй не копируй с других"): images/scene/
// hangar_bay.webp, a long hall seen from a gallery under its roof, a glossy deck with a landing circle, light strips on the ribs, a
// catwalk, and a window at the far end onto a planet. It covers the box (anchored so the landing circle stays in view); the ship is the
// game's own top view cut from its atlas at 1:1 device pixels, laid on the circle (tilted to the deck's perspective) with a soft
// contact shadow and a pool of light in the company's colour under it. Without a sprite (no game pictures, unknown ship) the circle
// stays empty and the vacant box keeps the item tooltip. One ResizeObserver for every bay; a second call on the same box adds nothing;
// no timers, no animation, no network but the page's own pictures.

var SWH = window.__swHangar || (window.__swHangar = { n: 0, ro: null, boxes: new Set() });
var SWH_TONE = { eic: '79, 156, 242', mmo: '226, 90, 90', vru: '69, 189, 120' };
// the picture: its size and where its landing circle is (centre and radii as shares of the picture; measured from the render's camera)
var SWH_BAY = { src: 'images/scene/hangar_bay.webp', w: 1600, h: 1200, cx: .5, cy: .6954, rx: .2074, ry: .1519, posX: .5, posY: .58 };

function swhPx(n) { return Math.round(n * 10000) / 10000 + 'px'; }
function swhGI() { return typeof GI !== 'undefined' && GI && GI.index && GI.index.sprite && GI.index.pages ? GI.index : null; }
function swhFirm(save) {
  const c = save ? save.company : null;
  let f = '';
  try { f = typeof companyLower === 'function' ? companyLower(c) : String(c || '').toLowerCase(); } catch (e) { f = ''; }
  return SWH_TONE[f] ? f : 'eic';
}
// the ship's sprite (saves.js shipSprite: the design's own top view first), only if its atlas page is known
function swhSpriteName(lid, f) {
  const gi = swhGI();
  if (!gi || !lid || typeof shipSprite !== 'function') return null;
  let n = null;
  try { n = shipSprite(lid, f); } catch (e) { n = null; }
  const e = n && gi.sprite[n];
  return e && gi.pages[e[0]] ? n : null;
}
// a crop of the atlas: the frame (full size) with the trimmed picture inside, 1 texel = 1 device pixel
function swhCrop(cls, lid) {
  const el = document.createElement('span'), img = document.createElement('span');
  el.className = cls;
  if (lid) el.dataset.loot = lid;                  // the item tooltip (panel.js itemHint) reads it
  img.className = 'sw-bay-img';
  el.append(img);
  return el;
}
function swhFit(el, e, gi, d) {
  const [page, x, y, w, h, W, H, ox, oy] = e, [pw, ph] = gi.pages[page], img = el.firstElementChild;
  el.style.width = swhPx(W / d);
  el.style.height = swhPx(H / d);
  if (!img) return;
  img.style.left = swhPx(ox / d);
  img.style.top = swhPx(oy / d);
  img.style.width = swhPx(w / d);
  img.style.height = swhPx(h / d);
  img.style.background = 'url("/game_images/' + page + '.png") ' + swhPx(-x / d) + ' ' + swhPx(-y / d) + ' / ' + swhPx(pw / d) + ' ' + swhPx(ph / d) + ' no-repeat';
}

// ------------------------------------------------------------------ the hook (before the box is in the document)
function swHangar(box, save) {
  if (!box || box.nodeType !== 1) return;
  const st = box._swh || (box._swh = { key: '', drawn: false });
  st.save = save || st.save || {};
  st.f = swhFirm(st.save);
  box.classList.add('sw-bay');
  box.dataset.swBay = st.f;
  box.style.setProperty('--bay-tone', SWH_TONE[st.f]);
  let bg = box.querySelector(':scope > img.sw-bay-bg');
  if (!bg) {
    bg = document.createElement('img');
    bg.className = 'sw-bay-bg'; bg.alt = ''; bg.decoding = 'async'; bg.draggable = false;
    bg.src = SWH_BAY.src;
    bg.style.objectPosition = SWH_BAY.posX * 100 + '% ' + SWH_BAY.posY * 100 + '%';
    box.prepend(bg);
  }
  let pool = box.querySelector(':scope > .sw-bay-pool');
  if (!pool) { pool = document.createElement('span'); pool.className = 'sw-bay-pool'; bg.after(pool); }
  const old = box.querySelector(':scope > .sprite:not(.sw-bay-ship)');
  let ship = box.querySelector(':scope > .sw-bay-ship'), shade = box.querySelector(':scope > .sw-bay-shade');
  const lid = (old && old.dataset.loot) || (ship && ship.dataset.loot) || st.save.ship_appearance || '';
  st.sprite = swhSpriteName(lid, st.f);
  if (st.sprite) {                                 // the page's picture (250 px, enlarged) -> our 1:1 crop, same data-loot
    if (!ship) ship = swhCrop('sprite sw-bay-ship', lid);
    else if (lid) ship.dataset.loot = lid;
    if (old) old.replaceWith(ship); else if (ship.parentNode !== box) box.append(ship);
    if (!shade) shade = swhCrop('sw-bay-shade', '');
    if (shade.nextElementSibling !== ship) ship.before(shade);
  } else {                                         // no picture: the vacant box stays as the tooltip's target over the empty circle
    let ghost = old;
    if (!ghost) {
      ghost = document.createElement('span');
      ghost.className = 'sprite vacant';
      if (lid) ghost.dataset.loot = lid;
      box.append(ghost);
    }
    ghost.classList.add('sw-bay-ghost');
    if (ship) ship.remove();
    if (shade) shade.remove();
  }
  const plate = box.querySelector(':scope > .se-scene-ship-name');
  if (plate && !plate.title && plate.textContent) plate.title = plate.textContent;    // the plaque ends in "…" when it is long
  st.key = '';
  swhWatch(box);
  if (box.isConnected) swhDraw(box);
}

// ------------------------------------------------------------------ watching the box's size (one observer for every bay)
function swhWatch(box) {
  if (!SWH.ro) SWH.ro = new ResizeObserver(swhOnResize);
  for (const b of SWH.boxes) if (b !== box && !b.isConnected) { SWH.ro.unobserve(b); SWH.boxes.delete(b); }
  if (SWH.boxes.has(box)) return;
  SWH.boxes.add(box);
  try { SWH.ro.observe(box, { box: 'device-pixel-content-box' }); } catch (e) { SWH.ro.observe(box); }   // device px: also a new DPR
}
function swhOnResize(entries) {
  for (const en of entries) {
    const box = en.target;
    if (box.isConnected) { swhDraw(box); continue; }
    if (box._swh && box._swh.drawn) { SWH.ro.unobserve(box); SWH.boxes.delete(box); }    // shown once, now gone
  }
}

// ------------------------------------------------------------------ placing the ship on the landing circle
function swhDraw(box) {
  const st = box._swh;
  if (!st || !box.isConnected) return;
  const d = window.devicePixelRatio || 1, cs = getComputedStyle(box);
  const cw = box.clientWidth, ch = box.clientHeight;
  if (cw < 80 || ch < 80) return;
  const gi = swhGI(), e = st.sprite && gi ? gi.sprite[st.sprite] : null;
  const key = cw + 'x' + ch + '@' + d + ':' + (st.sprite || '-');
  if (key === st.key) { st.drawn = true; return; }
  st.key = key;
  // where the landing circle falls: the picture covers the box (object-fit: cover) at SWH_BAY.posX / posY
  const B = SWH_BAY, k = Math.max(cw / B.w, ch / B.h), dw = B.w * k, dh = B.h * k;
  const ox = (cw - dw) * B.posX, oy = (ch - dh) * B.posY;
  const px = ox + B.cx * dw, py = oy + B.cy * dh, prx = B.rx * dw, pry = B.ry * dh;
  const tilt = Math.acos(Math.min(1, pry / prx)) * 180 / Math.PI;      // the deck's slant at the circle (about 57 degrees)
  const pool = box.querySelector(':scope > .sw-bay-pool');
  if (pool) {
    pool.style.left = swhPx(px - prx * 1.15); pool.style.top = swhPx(py - pry * 1.15);
    pool.style.width = swhPx(prx * 2.3); pool.style.height = swhPx(pry * 2.3);
  }
  const ship = box.querySelector(':scope > .sw-bay-ship'), shade = box.querySelector(':scope > .sw-bay-shade');
  const bl = parseFloat(cs.borderLeftWidth) || 0, bt = parseFloat(cs.borderTopWidth) || 0;
  if (ship && e) {
    swhFit(ship, e, gi, d);
    const sw = e[5] / d, sh = e[6] / d;
    // the ship covers about 60 % of the circle's width; at most 1.25 x its 1:1 size (sharp at 125 % screen scaling), at least 0.7 x
    const s = Math.max(.7, Math.min(1.25, prx * 2 * .6 / sw));
    // its frame's corner on a whole device pixel (the tilt then turns it about its centre, which stays on the circle's centre)
    const r = box.getBoundingClientRect(), X = (r.left + bl) * d, Y = (r.top + bt) * d;
    const left = (Math.round(X + (px - sw / 2) * d) - X) / d, top = (Math.round(Y + (py - sh / 2) * d) - Y) / d;
    const tf = 'perspective(' + swhPx(Math.max(600, dh * 1.6)) + ') rotateX(' + tilt.toFixed(2) + 'deg) scale(' + s.toFixed(4) + ')';
    ship.style.left = swhPx(left); ship.style.top = swhPx(top); ship.style.transform = tf;
    if (shade) {
      swhFit(shade, e, gi, d);
      shade.style.left = swhPx(left + 2); shade.style.top = swhPx(top + 5); shade.style.transform = tf;
    }
  }
  const ghost = box.querySelector(':scope > .sw-bay-ghost');
  if (ghost) {
    const gw = prx * 1.2, gh = pry * 1.6;
    ghost.style.left = swhPx(px - gw / 2); ghost.style.top = swhPx(py - gh / 2);
    ghost.style.width = swhPx(gw); ghost.style.height = swhPx(gh);
  }
  st.drawn = true;
}
