// The panel's company planets and its window icon (2026-12-13), rendered from code for this build: nothing in them is copied from
// other games or photos. User: "поменяй на планеты под стиль марса земли и венеры" (MMO Mars, EIC Earth, VRU Venus in place of the
// shields) and "поменяй значки" (the panel window's title bar and taskbar icon).
//   window.__planet(kind, size, ss) -> data: URL of a PNG (straight alpha). kind: 'mars' | 'earth' | 'venus' | 'emblem'; size in px;
//   ss = samples per pixel side (max 8). The same settings give the same bytes every time.
//   window.__planetAll() -> { name: dataURL } of every file the panel uses (images/res and images/app; see README.txt).
const VS = `#version 300 es
in vec2 a;
void main() { gl_Position = vec4(a, 0., 1.); }`;

const FS = `#version 300 es
precision highp float;
uniform vec2 uRes;       // picture size (px)
uniform vec2 uOff;       // this tile's offset (px)
uniform float uTS, uSS;  // tile size, samples per pixel side
uniform int uKind;       // 0 mars, 1 earth, 2 venus, 3 emblem
uniform float uR;        // planet radius / half the picture
uniform vec3 uL;         // light direction (view space, unit)
uniform float uSmall;    // 1 at small sizes: simpler surface, stronger contrast
out vec4 o;

float h31(vec3 p) { p = fract(p * .3183099 + .1); p *= 17.; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float vn(vec3 x) {
  vec3 i = floor(x), f = fract(x);
  f = f * f * f * (f * (f * 6. - 15.) + 10.);
  return mix(mix(mix(h31(i), h31(i + vec3(1, 0, 0)), f.x), mix(h31(i + vec3(0, 1, 0)), h31(i + vec3(1, 1, 0)), f.x), f.y),
             mix(mix(h31(i + vec3(0, 0, 1)), h31(i + vec3(1, 0, 1)), f.x), mix(h31(i + vec3(0, 1, 1)), h31(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float fbm(vec3 p, int oct) {
  float a = .5, s = 0., n = 0.;
  for (int i = 0; i < 8; i++) { if (i >= oct) break; s += a * vn(p); n += a; p = p * 2.03 + vec3(1.7, 9.2, 3.1); a *= .5; }
  return s / n;
}
vec3 lin(vec3 c) { return pow(c, vec3(2.2)); }
mat3 rotY(float a) { float c = cos(a), s = sin(a); return mat3(c, 0, -s, 0, 1, 0, s, 0, c); }
mat3 rotX(float a) { float c = cos(a), s = sin(a); return mat3(1, 0, 0, 0, c, s, 0, -s, c); }
mat3 rotZ(float a) { float c = cos(a), s = sin(a); return mat3(c, s, 0, -s, c, 0, 0, 0, 1); }

// a crater on the unit sphere: depth shading and a rim lit from the light's side
vec3 crater(vec3 p, vec3 c, float r, vec3 L, vec3 col, float sm) {
  float d = acos(clamp(dot(p, c), -1., 1.));
  if (d > r * 1.35) return col;
  float t = d / r;
  vec3 tang = normalize(p - c * dot(p, c) + 1e-5);              // outwards from the crater's centre
  float side = dot(tang, L);
  float floorK = smoothstep(1., .55, t);
  float rim = smoothstep(.78, 1., t) * smoothstep(1.32, 1., t);
  vec3 c2 = col * mix(1., .72 - .18 * side, floorK);             // the floor: darker on the light's side (the wall's shadow)
  c2 = mix(c2, col * (1.18 + .25 * side), rim * .8);             // the rim: brighter where it faces the light
  return mix(col, c2, sm);
}

// surface colour (linear) for a point on the unit sphere in the planet's own frame; also how glossy (ocean) it is
vec3 surface(vec3 p, int kind, vec3 L, out float gloss) {
  gloss = 0.;
  float sm = uSmall;
  if (kind == 0) {                                               // Mars: rust and ochre, dark basalt plains, craters, a polar cap
    float n1 = fbm(p * 2.2 + 3.1, sm > .5 ? 4 : 6);
    float n2 = fbm(p * 5.5 + 11., sm > .5 ? 3 : 5);
    vec3 rust = lin(vec3(.73, .30, .13)), sand = lin(vec3(.86, .52, .28)), dark = lin(vec3(.40, .16, .09));
    vec3 col = mix(rust, sand, smoothstep(.35, .75, n2));
    float plains = smoothstep(.50, .62, fbm(p * 1.4 + 7.3, 5));
    col = mix(col, dark, plains * (sm > .5 ? .55 : .62));
    col *= .88 + .24 * n1;
    // a long canyon across the middle (a valley system), only at sizes where it reads
    float can = abs(p.y + .08 + .12 * (fbm(p * 3. + 2., 3) - .5));
    col = mix(col, dark * .8, (1. - sm) * smoothstep(.035, .0, can) * smoothstep(-.6, .1, p.x) * smoothstep(.75, .1, p.x) * .55);
    vec3 cs[7] = vec3[7](normalize(vec3(.35, .25, .9)), normalize(vec3(-.4, -.3, .85)), normalize(vec3(.1, -.55, .8)),
                         normalize(vec3(-.55, .35, .75)), normalize(vec3(.6, -.25, .75)), normalize(vec3(-.15, .6, .8)), normalize(vec3(.2, .05, 1.)));
    float rs[7] = float[7](.16, .11, .09, .13, .08, .07, .05);
    for (int i = 0; i < 7; i++) col = crater(p, cs[i], rs[i], L, col, sm > .5 ? (i < 3 ? 1. : 0.) : 1.);
    float cap = smoothstep(.925, .955, p.y + .035 * (fbm(p * 6., 3) - .5));
    col = mix(col, lin(vec3(.96, .92, .88)), cap);
    return col;
  }
  if (kind == 1) {                                               // Earth: oceans, continents, ice, clouds
    vec3 q = p * 1.55;
    q += .35 * vec3(fbm(p * 2.3 + 1., 4), fbm(p * 2.3 + 5., 4), fbm(p * 2.3 + 9., 4));
    float land = fbm(q + 2.7, sm > .5 ? 4 : 6);
    float lat = abs(p.y);
    vec3 deep = lin(vec3(.03, .16, .42)), sea = lin(vec3(.06, .33, .70)), shallow = lin(vec3(.18, .55, .78));
    vec3 col = mix(deep, sea, smoothstep(.30, .50, land));
    col = mix(col, shallow, smoothstep(.49, .53, land));
    float isLand = smoothstep(.525, .545, land);
    vec3 green = lin(vec3(.20, .47, .20)), dry = lin(vec3(.55, .50, .28)), desert = lin(vec3(.80, .68, .44)), mount = lin(vec3(.42, .36, .27));
    float hum = fbm(p * 4. + 20., 4);
    vec3 lc = mix(green, dry, smoothstep(.45, .65, hum));
    lc = mix(lc, desert, smoothstep(.30, .12, lat) * smoothstep(.5, .7, hum));
    lc = mix(lc, mount, smoothstep(.66, .78, land) * .7);
    col = mix(col, lc, isLand);
    gloss = 1. - isLand;
    float ice = smoothstep(.83, .88, lat + .05 * (fbm(p * 7., 3) - .5));
    col = mix(col, lin(vec3(.93, .96, 1.)), ice);
    gloss *= 1. - ice;
    return col;
  }
  if (kind == 2) {                                               // Venus: thick pale-gold cloud deck in sheared bands
    vec3 w = vec3(fbm(p * 2.5 + 4., 4), fbm(p * 2.5 + 8., 4), fbm(p * 2.5 + 12., 4)) - .5;
    float band = fbm(vec3(p.x * 1.6, p.y * 6.5 + 2.2 * w.x, p.z * 1.6) + w * 1.3, sm > .5 ? 4 : 6);
    float fine = fbm(p * 9. + w * 2., 3);
    vec3 cream = lin(vec3(.97, .91, .74)), ochre = lin(vec3(.86, .69, .40)), tan = lin(vec3(.74, .56, .31));
    vec3 col = mix(ochre, cream, smoothstep(.38, .64, band));
    col = mix(col, tan, smoothstep(.62, .80, 1. - band) * .55);
    col *= .93 + .12 * fine;
    // the Y-shaped dark band the clouds show near the equator
    float y = smoothstep(.10, .0, abs(p.y - .12 * p.x + .05 * (w.y))) * smoothstep(-.2, .5, p.x);
    col = mix(col, tan * .85, y * .35 * (1. - sm * .5));
    return col;
  }
  return vec3(0.);
}

// the window icon: a ringed planet in the panel's colours (teal and blue), its ring tilted; the planet's shadow falls on the ring
vec4 emblem(vec2 uv) {
  vec3 L = uL;
  vec3 ro = vec3(uv, 3.), rd = vec3(0, 0, -1);
  mat3 R = rotZ(-.42) * rotX(1.18);                              // the ring plane's tilt (normal ~ towards the viewer and up)
  vec3 rn = R * vec3(0, 0, 1);
  float pr = uR * .56;                                           // planet radius in uv (the ring reaches 1.72 x it)
  vec3 col = vec3(0.); float a = 0.;
  // ring: where the view ray crosses the ring plane
  float tp = -dot(ro, rn) / dot(rd, rn);
  vec3 hp = ro + rd * tp;
  float rr = length(hp) / pr;
  float ring = smoothstep(1.22, 1.27, rr) * smoothstep(1.72, 1.67, rr);
  float gap = smoothstep(1.44, 1.47, rr) * smoothstep(1.53, 1.50, rr);
  ring *= 1. - gap * .75;
  float bands = .82 + .18 * sin(rr * 46.);
  vec3 ringCol = mix(lin(vec3(.62, .95, .84)), lin(vec3(.36, .72, .98)), smoothstep(1.25, 1.72, rr)) * bands;
  // the planet's shadow on the ring (light from the upper left): the ring point is in shadow if the sphere blocks the light
  vec3 lp = hp; float b = dot(lp, L), c = dot(lp, lp) - pr * pr;
  float shadow = (b < 0. && b * b - c > 0.) ? .25 : 1.;
  shadow = mix(1., shadow, smoothstep(0., .02, b * b - c));
  vec3 ringLit = ringCol * (.55 + .55 * max(dot(rn, L), .0) + .25) * shadow;
  float ringFront = step(0., hp.z);                              // the ring's near half (in front of the planet)
  // planet
  float d = length(uv) / pr;
  vec4 planet = vec4(0.);
  if (d <= 1.) {
    vec3 n = vec3(uv / pr, sqrt(max(0., 1. - d * d)));
    vec3 pn = rotY(.6) * n;
    float bandsP = fbm(vec3(pn.x * 1.8, pn.y * 7. + 1.2 * fbm(pn * 3., 3), pn.z * 1.8), 4);
    vec3 base = mix(lin(vec3(.11, .44, .55)), lin(vec3(.42, .90, .72)), smoothstep(.3, .75, bandsP));
    base = mix(base, lin(vec3(.10, .27, .55)), smoothstep(.62, .8, 1. - bandsP) * .5);
    float ndl = dot(n, L);
    float lit = smoothstep(-.25, .55, ndl);
    vec3 pc = base * (.12 + 1.0 * lit);
    pc += lin(vec3(.55, 1., .85)) * pow(1. - n.z, 3.) * .55 * smoothstep(-.3, .4, ndl);   // rim light
    // the ring's shadow on the planet: the light ray from this point crosses the ring
    vec3 sp = n * pr; float ts = -dot(sp, rn) / dot(L, rn);
    if (ts > 0.) { float sr = length(sp + L * ts) / pr; float sh = smoothstep(1.22, 1.27, sr) * smoothstep(1.72, 1.67, sr); pc *= 1. - .45 * sh * lit; }
    planet = vec4(pc, 1.);                                       // a hard edge: the samples smooth it
  }
  // composite: back half of the ring, planet, front half of the ring
  vec4 rb = vec4(ringLit, ring * (1. - ringFront));
  vec4 rf = vec4(ringLit, ring * ringFront);
  col = rb.rgb * rb.a; a = rb.a;
  col = planet.rgb * planet.a + col * (1. - planet.a); a = planet.a + a * (1. - planet.a);
  col = rf.rgb * rf.a + col * (1. - rf.a); a = rf.a + a * (1. - rf.a);
  // a soft teal glow around it
  float g = exp(-max(0., length(uv) / pr - .95) * 5.) * .35;
  vec3 gc = lin(vec3(.30, .85, .75));
  col = col + gc * g * (1. - a); a = a + g * (1. - a) * .6;
  return vec4(col, a);
}

vec4 shadePlanet(vec2 uv) {
  float d = length(uv) / uR;
  vec3 L = uL;
  vec3 atm = uKind == 0 ? lin(vec3(1., .55, .35)) : uKind == 1 ? lin(vec3(.45, .75, 1.)) : lin(vec3(1., .90, .62));
  float atmK = uKind == 0 ? .35 : uKind == 1 ? 1. : .8;
  vec4 res = vec4(0.);
  if (d <= 1.) {
    vec3 n = vec3(uv / uR, sqrt(max(0., 1. - d * d)));
    mat3 R = uKind == 0 ? rotY(.9) * rotX(-.38) : uKind == 1 ? rotY(2.1) * rotX(.35) : rotY(.4) * rotX(.1);
    vec3 p = R * n, Lp = R * L;
    float gloss;
    vec3 c = surface(p, uKind, Lp, gloss);
    float ndl = dot(n, L);
    float lit = smoothstep(-.18, .45, ndl);
    float limb = uKind == 2 ? mix(.55, 1., pow(n.z, .35)) : mix(.75, 1., pow(n.z, .25));
    vec3 col = c * (.07 + 1.0 * lit) * limb;
    if (uKind == 1) {                                            // Earth: clouds above the surface, their shadow, the sun's glint on the sea
      vec3 q = R * n;
      vec3 w = vec3(fbm(q * 3. + 30., 3), fbm(q * 3. + 40., 3), 0.) - .5;
      float cl = fbm(q * 2.6 + vec3(w.x, w.y, 0.) * 1.6 + 50., uSmall > .5 ? 4 : 6);
      float cov = smoothstep(.52, .70, cl) * (uSmall > .5 ? .75 : .9);
      col *= 1. - cov * .35;                                     // a little shade under them
      col = mix(col, lin(vec3(.97, .98, 1.)) * (.05 + 1.1 * lit), cov);
      vec3 hv = normalize(L + vec3(0, 0, 1));
      float sp = pow(max(dot(n, hv), 0.), 60.) * gloss * (1. - cov);
      col += lin(vec3(1., .96, .85)) * sp * .9;
    }
    // atmosphere: a rim on the lit side
    float rim = pow(1. - n.z, uKind == 1 ? 2.4 : 3.) * smoothstep(-.35, .5, ndl);
    col += atm * rim * atmK * (uKind == 1 ? .9 : .6);
    res = vec4(col, 1.);
  }
  // the halo outside the disc, brighter on the lit side
  float out1 = max(0., d - 1.);
  vec2 dir = normalize(uv + 1e-6);
  float side = smoothstep(-.6, .8, dot(dir, normalize(L.xy)));
  float g = exp(-out1 * (uKind == 1 ? 20. : 24.)) * (uKind == 1 ? .55 : .38) * (.25 + .75 * side) * step(1., d);
  vec3 col = res.rgb * res.a + atm * g * (1. - res.a);
  float a = res.a + g * (1. - res.a);
  return vec4(col, a);
}

void main() {
  vec2 px = gl_FragCoord.xy + uOff;
  vec3 acc = vec3(0.); float aa = 0.;
  int n = int(uSS);
  for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) {
    if (i >= n || j >= n) continue;
    vec2 s = px - .5 + (vec2(i, j) + .5) / uSS;
    vec2 uv = (s / uRes) * 2. - 1.;                              // y up (GL rows run bottom-up)
    vec4 c = uKind == 3 ? emblem(uv) : shadePlanet(uv);
    acc += c.rgb; aa += c.a;                                     // c.rgb is premultiplied already
  }
  acc /= float(n * n); aa /= float(n * n);
  vec3 c = aa > 1e-5 ? acc / aa : vec3(0.);
  o = vec4(pow(clamp(c, 0., 1.), vec3(1. / 2.2)), aa);
}`;

// ---------------------------------------------------------------- PNG (straight alpha, written here: no canvas premultiply round trip)
const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(b) { let c = 0xffffffff; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; }
async function pngDataUrl(w, h, px) {
  const st = w * 4 + 1, raw = new Uint8Array(st * h);
  for (let y = 0; y < h; y++) {
    raw[y * st] = 1;
    for (let x = 0; x < w * 4; x++) raw[y * st + 1 + x] = (px[y * w * 4 + x] - (x >= 4 ? px[y * w * 4 + x - 4] : 0)) & 255;
  }
  const z = new Uint8Array(await new Response(new Blob([raw]).stream().pipeThrough(new CompressionStream('deflate'))).arrayBuffer());
  const chunk = (type, data) => {
    const out = new Uint8Array(12 + data.length), dv = new DataView(out.buffer);
    dv.setUint32(0, data.length);
    for (let i = 0; i < 4; i++) out[4 + i] = type.charCodeAt(i);
    out.set(data, 8);
    dv.setUint32(8 + data.length, crc32(out.subarray(4, 8 + data.length)));
    return out;
  };
  const ih = new Uint8Array(13), dv = new DataView(ih.buffer);
  dv.setUint32(0, w); dv.setUint32(4, h); ih[8] = 8; ih[9] = 6;
  const parts = [new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', z), chunk('IEND', new Uint8Array(0))];
  let s = '';
  for (const p of parts) for (let i = 0; i < p.length; i += 0x8000) s += String.fromCharCode.apply(null, p.subarray(i, i + 0x8000));
  return 'data:image/png;base64,' + btoa(s);
}

const TS = 64;
let G = null;
function gl0() {
  if (G) return G;
  const c = document.createElement('canvas'); c.width = TS; c.height = TS;
  const gl = c.getContext('webgl2', { preserveDrawingBuffer: true, antialias: false, premultipliedAlpha: false, alpha: true });
  const sh = (t, s) => { const x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); return x; };
  const pr = gl.createProgram(); gl.attachShader(pr, sh(gl.VERTEX_SHADER, VS)); gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, FS)); gl.linkProgram(pr);
  if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(pr));
  gl.useProgram(pr);
  const buf = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  const loc = gl.getAttribLocation(pr, 'a'); gl.enableVertexAttribArray(loc); gl.vertexAttribPointer(loc, 2, gl.FLOAT, false, 0, 0);
  gl.disable(gl.BLEND); gl.viewport(0, 0, TS, TS);
  G = { gl, U: n => gl.getUniformLocation(pr, n) };
  return G;
}
const KINDS = { mars: 0, earth: 1, venus: 2, emblem: 3 };
// the planet's radius as a share of half the picture: room for the halo (planets), for the ring (emblem)
const RADIUS = { mars: .86, earth: .84, venus: .86, emblem: 1.0 };
async function render(kind, S, ss) {
  const { gl, U } = gl0();
  const L = [-.68, .52, .40], n = Math.hypot(...L);             // from the upper left, a little from the side: a soft terminator
  gl.uniform2f(U('uRes'), S, S); gl.uniform1f(U('uTS'), TS); gl.uniform1f(U('uSS'), Math.max(1, Math.min(8, ss | 0)));
  gl.uniform1i(U('uKind'), KINDS[kind]); gl.uniform1f(U('uR'), RADIUS[kind]); gl.uniform3f(U('uL'), L[0] / n, L[1] / n, L[2] / n);
  gl.uniform1f(U('uSmall'), S <= 40 ? 1 : 0);
  const out = new Uint8Array(S * S * 4), tile = new Uint8Array(TS * TS * 4);
  for (let ty = 0; ty < S; ty += TS) for (let tx = 0; tx < S; tx += TS) {
    gl.uniform2f(U('uOff'), tx, S - Math.min(S, ty + TS));
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.readPixels(0, 0, TS, TS, gl.RGBA, gl.UNSIGNED_BYTE, tile);
    const h = Math.min(TS, S - ty), w = Math.min(TS, S - tx);
    for (let r = 0; r < h; r++) {
      // GL rows run bottom-up: tile row r (from the bottom) is picture row (S - 1) - (offset.y + r)
      const y = S - 1 - ((S - Math.min(S, ty + TS)) + r);
      out.set(tile.subarray(r * TS * 4, r * TS * 4 + w * 4), (y * S + tx) * 4);
    }
    await new Promise(r => setTimeout(r, 0));
  }
  return out;
}
window.__planet = async (kind, size, ss = 6) => pngDataUrl(size, size, await render(kind, size, ss));
// every file the panel uses: company planets as 256 px pictures and small masters (icons.js ART_RES_PX), the window icon's sizes
const RES_PX = [20, 24, 25, 28, 30, 33, 36, 38, 39, 43, 45, 48, 50, 51, 57, 60, 64, 72];
const APP_PX = [16, 20, 24, 32, 40, 48, 64, 128, 256];
window.__planetAll = async (ss = 6) => {
  const out = {};
  for (const [k, f] of [['mars', 'mmo'], ['earth', 'eic'], ['venus', 'vru']]) {
    out['res/company_' + f + '.png'] = await window.__planet(k, 256, ss);
    for (const p of RES_PX) out['res/small/company_' + f + '_' + p + '.png'] = await window.__planet(k, p, 8);
  }
  for (const p of APP_PX) out['app/icon_' + p + '.png'] = await window.__planet('emblem', p, p <= 64 ? 8 : ss);
  return out;
};
