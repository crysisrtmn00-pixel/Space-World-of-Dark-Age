// Discord Rich Presence pictures for "Space World of Dark Age" (2026-12-13), composed from this build's own renders: the panel backdrop
// (tools/panel_art/art_bg.js -> backdrop.webp) and render.js's company planets and emblem. Nothing is copied from other games.
// window.__makeAll(ss) renders every picture, saves it through artsrv.py (POST /save/<name>) and shows a contact sheet.
//   1024 x 1024 for the Discord application (asset key = file name without extension): oo_rp_logo, oo_rp_region_<mmo|eic|vru|battle|upper|gate>
//   (JPEG) and oo_rp_badge_<mmo|eic|vru>_r2 (PNG, transparent); previews for the panel: 168 px (64 px for badges) WebP.
(function () {
const S = 1024;
const loadImg = src => new Promise((res, rej) => { const i = new Image(); i.onload = () => res(i); i.onerror = rej; i.src = src; });
const mk = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h || w; return c; };
let BG = null;
const bg = async () => BG || (BG = await loadImg('backdrop.webp'));

async function backdrop(ctx, cx, cy, side, dark) {          // a square of the backdrop: centre (shares), side (share of its height)
  const b = await bg(), W = b.naturalWidth, H = b.naturalHeight, s = side * H;
  const x = Math.max(0, Math.min(W - s, cx * W - s / 2)), y = Math.max(0, Math.min(H - s, cy * H - s / 2));
  ctx.drawImage(b, x, y, s, s, 0, 0, S, S);
  if (dark) { ctx.fillStyle = 'rgba(0,0,0,' + dark + ')'; ctx.fillRect(0, 0, S, S); }
}
function tint(ctx, color, alpha, mode) {
  ctx.save(); ctx.globalCompositeOperation = mode || 'overlay'; ctx.globalAlpha = alpha; ctx.fillStyle = color; ctx.fillRect(0, 0, S, S); ctx.restore();
}
function glow(ctx, x, y, r, color, alpha) {
  const g = ctx.createRadialGradient(x, y, 0, x, y, r);
  g.addColorStop(0, color); g.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.save(); ctx.globalCompositeOperation = 'screen'; ctx.globalAlpha = alpha; ctx.fillStyle = g; ctx.fillRect(0, 0, S, S); ctx.restore();
}
function vignette(ctx, a) {
  const g = ctx.createRadialGradient(S / 2, S / 2, S * .38, S / 2, S / 2, S * .78);
  g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, 'rgba(0,0,0,' + a + ')');
  ctx.fillStyle = g; ctx.fillRect(0, 0, S, S);
}
async function planet(ctx, kind, x, y, d, ss) {             // centre and picture size in px
  const img = await loadImg(await window.__planet(kind, Math.round(d), ss));
  ctx.drawImage(img, x - d / 2, y - d / 2, d, d);
}
function streak(ctx, x0, y0, x1, y1, col, w) {              // a laser bolt
  ctx.save(); ctx.globalCompositeOperation = 'screen'; ctx.lineCap = 'round';
  ctx.shadowColor = col; ctx.shadowBlur = 28; ctx.strokeStyle = col; ctx.lineWidth = w; ctx.globalAlpha = .9;
  ctx.beginPath(); ctx.moveTo(x0, y0); ctx.lineTo(x1, y1); ctx.stroke();
  ctx.shadowBlur = 0; ctx.strokeStyle = '#ffffff'; ctx.lineWidth = w * .35; ctx.globalAlpha = .9;
  ctx.beginPath(); ctx.moveTo(x0, y0); ctx.lineTo(x1, y1); ctx.stroke(); ctx.restore();
}
function gate(ctx, x, y, r) {                                // a ring gate: dark plates, glowing rings, a bright swirling eye
  glow(ctx, x, y, r * 1.7, 'rgba(50,190,255,1)', .32);
  ctx.save();
  ctx.lineWidth = r * .16; ctx.strokeStyle = '#1a3246'; ctx.lineCap = 'butt';
  ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.stroke();
  ctx.strokeStyle = '#2b4d66';
  for (let i = 0; i < 16; i++) { const a0 = i * Math.PI / 8 + .04; ctx.beginPath(); ctx.arc(x, y, r, a0, a0 + .30); ctx.stroke(); }
  ctx.globalCompositeOperation = 'screen';
  for (const [rr, w, a, col] of [[r * 1.09, 5, .75, '#bff4ff'], [r * .91, 10, .9, '#47c2ff'], [r * .84, 3, .6, '#8fe8ff']]) {
    ctx.lineWidth = w; ctx.strokeStyle = col; ctx.globalAlpha = a; ctx.shadowColor = '#4cc9ff'; ctx.shadowBlur = 36;
    ctx.beginPath(); ctx.arc(x, y, rr, 0, Math.PI * 2); ctx.stroke();
  }
  for (let i = 0; i < 16; i++) {                             // lights on the plates
    const a = i * Math.PI / 8 + .19, px = x + Math.cos(a) * r, py = y + Math.sin(a) * r;
    ctx.globalAlpha = .95; ctx.fillStyle = '#9ff0ff'; ctx.shadowBlur = 18; ctx.beginPath(); ctx.arc(px, py, 5, 0, Math.PI * 2); ctx.fill();
  }
  ctx.shadowBlur = 0; ctx.globalAlpha = 1;
  const g = ctx.createRadialGradient(x, y, 0, x, y, r * .82);
  g.addColorStop(0, 'rgba(235,252,255,.95)'); g.addColorStop(.2, 'rgba(120,215,255,.6)'); g.addColorStop(.65, 'rgba(30,100,210,.28)'); g.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, r * .82, 0, Math.PI * 2); ctx.fill();
  ctx.lineWidth = 3;
  for (let k = 0; k < 6; k++) {
    ctx.strokeStyle = 'rgba(170,235,255,' + (.25 + .08 * (k % 3)) + ')'; ctx.beginPath();
    for (let t = 0; t <= 1.0001; t += .01) {
      const ang = k * Math.PI / 3 + t * 4.2, rr = r * .8 * t, px = x + Math.cos(ang) * rr, py = y + Math.sin(ang) * rr;
      if (t) ctx.lineTo(px, py); else ctx.moveTo(px, py);
    }
    ctx.stroke();
  }
  ctx.restore();
}

const SCENES = {
  oo_rp_logo: async (ctx, ss) => {
    await backdrop(ctx, .22, .55, 1.0, .25);
    glow(ctx, S / 2, S / 2, S * .55, 'rgba(40,200,190,1)', .35);
    await planet(ctx, 'emblem', S / 2, S / 2, 900, ss);
    vignette(ctx, .55);
  },
  oo_rp_region_mmo: async (ctx, ss) => {
    await backdrop(ctx, .30, .45, .8, .1); tint(ctx, '#e0442e', .55); glow(ctx, 760, 760, 620, 'rgba(255,90,50,1)', .3);
    await planet(ctx, 'mars', 690, 700, 1080, ss); vignette(ctx, .5);
  },
  oo_rp_region_eic: async (ctx, ss) => {
    await backdrop(ctx, .50, .55, .8, .1); tint(ctx, '#2f8bff', .55); glow(ctx, 760, 760, 620, 'rgba(60,150,255,1)', .3);
    await planet(ctx, 'earth', 690, 700, 1080, ss); vignette(ctx, .5);
  },
  oo_rp_region_vru: async (ctx, ss) => {
    await backdrop(ctx, .18, .62, .8, .1); tint(ctx, '#2fd06a', .55); glow(ctx, 760, 760, 620, 'rgba(70,220,120,1)', .3);
    await planet(ctx, 'venus', 690, 700, 1080, ss); vignette(ctx, .5);
  },
  oo_rp_region_battle: async (ctx, ss) => {
    await backdrop(ctx, .40, .40, .85, .15); tint(ctx, '#b0306a', .5);
    await planet(ctx, 'mars', 250, 290, 430, ss); await planet(ctx, 'earth', 790, 330, 400, ss); await planet(ctx, 'venus', 520, 800, 380, ss);
    streak(ctx, 330, 360, 700, 380, '#ff4b3a', 9); streak(ctx, 740, 420, 560, 720, '#3aa0ff', 9); streak(ctx, 470, 740, 300, 390, '#4be07a', 9);
    glow(ctx, 520, 470, 220, 'rgba(255,220,180,1)', .25); vignette(ctx, .55);
  },
  oo_rp_region_upper: async (ctx, ss) => {
    await backdrop(ctx, .70, .31, .62, .05); tint(ctx, '#6a3cc8', .45); vignette(ctx, .5);
  },
  oo_rp_region_gate: async (ctx, ss) => {
    await backdrop(ctx, .55, .75, .7, .35); tint(ctx, '#1a6fd0', .35); gate(ctx, S / 2, S / 2, 330); vignette(ctx, .55);
  },
};
const BADGES = { oo_rp_badge_mmo_r2: 'mars', oo_rp_badge_eic_r2: 'earth', oo_rp_badge_vru_r2: 'venus' };

function down(src, size) {                                   // high-quality downscale by halves
  let c = src;
  while (c.width / 2 >= size) { const n = mk(c.width / 2); const x = n.getContext('2d'); x.imageSmoothingQuality = 'high'; x.drawImage(c, 0, 0, n.width, n.height); c = n; }
  const n = mk(size); const x = n.getContext('2d'); x.imageSmoothingQuality = 'high'; x.drawImage(c, 0, 0, size, size); return n;
}
const blob = (c, type, q) => new Promise(r => c.toBlob(r, type, q));
async function save(name, b) {
  const r = await fetch('/save/' + name, { method: 'POST', body: b });
  return name + ' ' + (await r.text());
}
function show(c, name) {
  const d = document.createElement('div'); d.style.cssText = 'display:flex;flex-direction:column;align-items:center;gap:4px';
  const v = mk(240); v.getContext('2d').drawImage(c, 0, 0, 240, 240);
  const t = document.createElement('span'); t.textContent = name; d.append(v, t); document.getElementById('out').append(d);
}

window.__makeAll = async (ss = 4) => {
  const log = [];
  for (const [name, fn] of Object.entries(SCENES)) {
    const c = mk(S), ctx = c.getContext('2d'); ctx.fillStyle = '#000'; ctx.fillRect(0, 0, S, S);
    await fn(ctx, ss);
    log.push(await save(name + '.jpg', await blob(c, 'image/jpeg', .93)));
    log.push(await save('preview_' + name + '.webp', await blob(down(c, 168), 'image/webp', .9)));
    show(c, name);
  }
  for (const [name, kind] of Object.entries(BADGES)) {
    const img = await loadImg(await window.__planet(kind, S, ss));
    const c = mk(S); c.getContext('2d').drawImage(img, 0, 0);
    log.push(await save(name + '.png', await blob(c, 'image/png')));
    log.push(await save('preview_' + name + '.webp', await blob(down(c, 64), 'image/webp', .9)));
    show(c, name);
  }
  return log;
};
})();
