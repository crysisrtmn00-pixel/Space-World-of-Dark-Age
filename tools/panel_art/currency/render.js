// Space World of Dark Age: the two currency icons, final version (grown from variant b, "hard surface"). An original ray-marched
// render: each letter is a machined body (anodised azure metal for uridium's U, yellow gold for credits' C) with a wide light channel
// inlaid along its stroke under glass (a narrow pale core, a wide saturated plateau, deeper toward the walls, seen with refraction
// parallax); a flush band of polished metal rings the stroke on each arm (U: level, a third of the way down; C: upright, across the top
// and bottom of the bowl), with a fine seam either side and a contact shadow on the face beside it. The letterforms are built here from
// circles and lines (no font, no picture): the U is two arms on a half circle with flat-cut tops; the C a half circle bowl and two short
// arms leaning in 3 degrees, cut by vertical planes. Both letters: one stroke section (29 % of the height), the same depth, chamfers,
// rounded end corners, channel and bands.
// Camera: a shift-lens view (the letter square to the picture, the camera a little right of and below it, so the right and lower sides
// show; verticals stay vertical and the U's tops level). Studio: soft box up left, strips overhead and at the left, a rim light right,
// a near panel in front (flat faces show a glossy gradient), a dim back panel and floor bounce in the letter's own colour (they light
// the side faces and lower bevels, so the outline never sinks into the panel's navy). Traced reflections with one capped bounce,
// ambient occlusion. Tone curve per sample (hue-keeping ACES with a little per-channel burn), then the average of 8 x 8 samples.
// The halo is made afterwards in JS from the letter's coverage and the light its glass shows (two Gaussians), windowed to zero alpha
// well inside the picture; the PNG is written here (straight alpha, no canvas premultiply round trip).
//   window.__icon(kind, size, ss, opt) -> data: URL of the PNG. kind 'U' or 'C'; size in px; ss = samples per pixel side (max 8);
//     opt.over = CFG overrides; opt.fill = the letter's height share (default .82, fitted from coverage and centred);
//     opt.snap = true for a small master: geometry and placement on whole pixels (snapFit), with window.__smallOver(kind, size).
//   window.__iconInfo = measurements of the last render (letter box, padding, halo reach and peak, edge contrast, arm tops, ...).
(function () {
const VS = `#version 300 es
in vec2 a; void main() { gl_Position = vec4(a, 0., 1.); }`;
const FS = `#version 300 es
precision highp float;
uniform vec2 uRes;      // image size (px)
uniform vec2 uOff;      // this tile's offset in the image (px)
uniform float uTS;      // tile size (px)
uniform float uSS;      // samples per pixel side
uniform int uKind;      // 0 = uridium U, 1 = credits C
uniform int uMode;      // 0 beauty, 1 coverage (fitting), 2 glow source (the light seen through the glass)
uniform vec2 uShift;    // the letter point at the picture's centre (letter units, plane z = 0)
uniform float uVH;      // half the picture height in letter units (plane z = 0)
uniform vec3 uCam;      // camera: right per unit of distance (tan yaw), down per unit (tan pitch), distance
uniform vec4 uG;        // stroke half width H, channel half width W, U: outer half width | C: lean of the arms (rad), C: x of the end cuts
uniform vec4 uB;        // band: centre (U: y of a level band; C: x of an upright band, across the top and bottom strokes); half length; stands proud; edge round
uniform vec4 uE;        // end corner round, seams (0 / 1), glass edge roll, contact shadow (strength; sign = side: - toward the bowl)
uniform vec3 uF0B;      // body metal (reflectance)
uniform vec3 uF0S;      // band metal
uniform vec3 uPanel;    // the studio's front panel: level, level at its foot; clear coat on the body (0 / 1)
uniform vec4 uLite;     // back panel, floor bounce, rim light, light spill on the metal beside the channel
uniform vec3 uEC;       // the light behind the glass: its core
uniform vec3 uEP;       //   its plateau
uniform vec3 uEA;       //   toward the walls
uniform vec3 uED;       //   at the walls
uniform vec4 uGlow;     // core sigma (channel half widths), plateau -> walls from, to; per-channel burn of the tone curve (0..1)
uniform vec3 uHC;       // the letter's own light (studio tint)
uniform vec3 uOwn;      // the colour of the back panel and floor bounce (the letter's light thrown back on its sides)
uniform vec3 uShade;    // the band's contact shadow: what the face beside it keeps, per channel (a deep tone of the letter's own colour)
uniform float uBounce;  // cap on a reflected ray's light (the one bounce)
uniform float uBarrel;  // the band's face rounded along the stroke (a ring's profile: proud in the middle)
uniform float uBandGain;   // the band's polish (how much of the studio it gives back)
uniform float uBandFill;   // the letter's own light on the band (from the glass beside it)
out vec4 o;

const float D = .40;            // depth
const float CF = .045;          // front chamfer
const float CB = .012;          // back chamfer
const float CG = .016;          // channel lip chamfer
const float GT = .012;          // glass face below the front face
const float GF = .17;           // channel floor
const float ZE = .09;           // the light's plane behind the glass
const float SG = .0065;         // seam half width
const float GE = .075;          // end cut -> channel end
float H, W, RC, SB, TB, BR, GS;
float gR, gYc;                  // U: the arms' centre line (x), the bowl's centre (y)
float cR, cXe;                  // C: centre-line radius, end cut x
vec2 cA, cD, cN;                // C: the upper arm's start, direction toward the end, outward normal

void setup() {
  H = uG.x; W = uG.y; RC = uE.x; SB = uB.y; TB = uB.z; BR = uB.w; GS = uE.z;
  if (uKind == 0) { gR = uG.z - H; gYc = -1. + uG.z; return; }
  float phi = uG.z;
  cR = 1. - H; cXe = uG.w;
  cA = cR * vec2(sin(phi), cos(phi)); cD = vec2(cos(phi), -sin(phi)); cN = vec2(sin(phi), cos(phi));
}
// the stroke's own coordinates at q: x = offset from the centre line (+ outward), y = distance in from the end cut,
// z = position along the stroke from the band's middle (+ toward the end)
vec3 frame(vec2 q) {
  if (uKind == 0) {
    float ax = abs(q.x);
    return vec3(q.y > gYc ? ax - gR : length(q - vec2(0., gYc)) - gR, 1. - q.y, q.y - uB.x);
  }
  vec2 m = vec2(q.x, abs(q.y));
  float t = dot(m - cA, cD);
  float fx = t > 0. ? dot(m - cA, cN) : length(m) - cR;
  return vec3(fx, cXe - m.x, m.x - uB.x);
}
float box2(vec2 d) { return length(max(d, 0.)) + min(max(d.x, d.y), 0.); }
// the solid with its chamfers (no channel): the outline's corners at the end cut rounded by RC
float body0(vec3 f, float z) {
  float d2 = box2(vec2(abs(f.x) - H + RC, RC - f.y)) - RC;
  float b = max(d2, max(-z, z - D));
  b = max(b, (d2 - z + CF) * .70710678);
  return max(b, (d2 + z - D + CB) * .70710678);
}
float chan2(vec3 f) { float r = min(RC, W * .6); return box2(vec2(abs(f.x) - W + r, GE + r - f.y)) - r; }
// x: distance, y: material (0 body, 1 band, 2 glass)
vec2 map(vec3 p) {
  vec3 f = frame(p.xy);
  float z = p.z;
  float b0 = body0(f, z), c2 = chan2(f);
  float b = max(b0, -max(min(c2, (c2 - CG + z) * .70710678), z - GF));
  float seam = uE.y > .5 ? max(max(abs(abs(f.z) - SB - SG) - SG, z - .04), abs(f.x) - H + CF) : 1.;
  b = max(b, -seam);
  float x = abs(f.x) / W, sl = 4. * GS * x * x * x / W;
  float gl = max(max(c2 - .003, (GT + GS * x * x * x * x - z) / sqrt(1. + sl * sl)), z - GF - .01);
  gl = max(gl, -seam);
  float ba = b0 - TB + uBarrel * f.z * f.z + BR, bs = abs(f.z) - SB + BR;   // the band: the body's own surface stood proud by TB
  float s = length(max(vec2(ba, bs), 0.)) + min(max(ba, bs), 0.) - BR;
  vec2 res = vec2(b, 0.);
  if (s < res.x) res = vec2(s, 1.);
  if (gl < res.x) res = vec2(gl, 2.);
  return res;
}
vec3 normal(vec3 p) {
  const vec2 k = vec2(1., -1.);
  const float e = .0004;
  return normalize(k.xyy * map(p + k.xyy * e).x + k.yyx * map(p + k.yyx * e).x + k.yxy * map(p + k.yxy * e).x + k.xxx * map(p + k.xxx * e).x);
}
// the studio (letter space: x right, y up, z into the picture; the camera is at -z)
vec3 env(vec3 p, vec3 r) {
  vec3 c = mix(vec3(.025, .03, .04), vec3(.07, .085, .10), smoothstep(-.4, .8, r.y)) * mix(vec3(1.), uHC * 1.3, .45);
  c += vec3(2.6) * smoothstep(.80, .93, dot(r, normalize(vec3(-.62, .70, -.30))));             // soft box up left
  c += vec3(1.5) * smoothstep(.84, .96, r.y) * smoothstep(.75, .35, abs(r.x));                // strip overhead
  c += vec3(.85, .93, 1.) * uLite.z * smoothstep(.86, .96, dot(r, normalize(vec3(.92, .22, .35))));   // rim light right
  if (r.z < -.05) {                                                                            // the near panel in front
    vec2 P = p.xy + r.xy * ((-3.5 - p.z) / r.z);
    c += vec3(1.) * uPanel.x * mix(uPanel.y, 1., smoothstep(.3, 1.9, P.y)) * smoothstep(4.2, 2.8, abs(P.x + .6));
  }
  c += vec3(1.3) * smoothstep(.88, .97, dot(r, normalize(vec3(-.9, .25, .35))));              // strip at the left
  vec3 own = uOwn;
  c += own * uLite.x * smoothstep(.45, .95, r.z);                                              // back panel (the side faces see it)
  c += own * uLite.y * smoothstep(-.30, -.85, r.y);                                            // floor bounce (the lower bevels)
  return c;
}
// the light seen through the glass: a narrow pale core, a wide saturated plateau, deeper toward the walls, dimmer at the ends
vec3 emitAt(vec2 q) {
  vec3 f = frame(q);
  float x = abs(f.x) / W;
  vec3 e = mix(uEP, uEA, smoothstep(uGlow.y, uGlow.z, x));
  e = mix(e, uED, smoothstep(.86, 1.04, x));
  e += uEC * exp(-x * x / (2. * uGlow.x * uGlow.x));
  return e * (.42 + .58 * smoothstep(GE, GE + .08, f.y));
}
vec3 reflTrace(vec3 ro, vec3 rd) {
  float t = .002;
  for (int i = 0; i < 40; i++) {
    vec3 p = ro + rd * t;
    vec2 h = map(p);
    if (h.x < .0006) {
      vec3 c;
      if (h.y > 1.5) c = emitAt(p.xy) * .7;
      else c = (h.y > .5 ? uF0S : uF0B) * env(p, reflect(rd, normal(p))) * .8;
      float m = max(max(c.r, c.g), c.b);                    // the one bounce, capped (no hot streaks on inner bevels)
      return m > uBounce ? c * (uBounce / m) : c;
    }
    t += h.x;
    if (t > 1.5) break;
  }
  return env(ro, rd);
}
float occl(vec3 p, vec3 n) {
  float s = 0., w = 1.;
  for (int i = 1; i <= 4; i++) { float h = .014 * float(i); s += w * (h - map(p + n * h).x); w *= .55; }
  return clamp(1. - 5. * s, 0., 1.);
}
// the band's contact shadow on the front face beside it (on the side away from the light)
vec3 bandShadow(vec3 f, vec3 n) {
  float s = sign(uE.w) * f.z - SB - 2. * SG;                  // past the seam
  return mix(vec3(1.), uShade, abs(uE.w) * (1. - smoothstep(.010, .036, s)) * step(-2. * SG - .001, s) * smoothstep(-.93, -.99, n.z));
}
vec3 shadeMetal(vec3 p, vec3 rd, vec3 n, vec3 f0, bool body) {
  vec3 r = reflect(rd, n);
  float fr = pow(1. - clamp(dot(-rd, n), 0., 1.), 5.);
  vec3 F = f0 + (1. - f0) * fr;
  float cc = (.04 + .96 * fr) * uPanel.z;                    // a clear coat over the anodised blue (bare gold has none)
  float oc = occl(p, n);
  vec3 c = (F * (1. - cc) + cc) * reflTrace(p + n * .002, r) * oc;
  if (body) {
    vec3 f = frame(p.xy);
    c += uEP * f0 * uLite.w * exp(-max(box2(vec2(abs(f.x) - W, GE - f.y)), 0.) / .03) * oc;   // the channel's light on the metal beside it
  } else c = c * uBandGain + uEP * f0 * uBandFill * oc;
  return c;
}
vec3 shadeGlass(vec3 p, vec3 rd, vec3 n) {
  float F = .04 + .96 * pow(1. - clamp(dot(-rd, n), 0., 1.), 5.);
  vec3 refl = env(p, reflect(rd, n));
  vec3 rt = refract(rd, n, 1. / 1.5);
  vec3 pe = p + rt * max((ZE - p.z) / max(rt.z, .25), 0.);
  return refl * F + emitAt(pe.xy) * (1. - F);
}
float aces1(float x) { return clamp((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14), 0., 1.); }
vec3 aces(vec3 x) { return clamp((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14), 0., 1.); }
vec3 tone(vec3 c) {
  c = max(c, 0.);
  float m = max(max(c.r, c.g), c.b);
  vec3 h = m > 1e-6 ? c * (aces1(m) / m) : vec3(0.);       // hue and saturation kept
  return mix(h, aces(c), uGlow.w);                          // a little per-channel burn toward white
}
vec4 samp(vec2 px) {
  vec2 sp = vec2(px.x - uRes.x * .5, uRes.y * .5 - px.y) / (uRes.y * .5) * uVH;
  vec3 ro = vec3(uShift.x + uCam.z * uCam.x, uShift.y - uCam.z * uCam.y, -uCam.z);
  vec3 rd = normalize(vec3(sp + uShift, 0.) - ro);
  vec3 inv = 1. / rd, t0 = (vec3(-1.15, -1.15, -.05) - ro) * inv, t1 = (vec3(1.15, 1.15, D + .05) - ro) * inv;
  vec3 tn = min(t0, t1), tf = max(t0, t1);
  float tN = max(max(tn.x, tn.y), tn.z), tF = min(min(tf.x, tf.y), tf.z), t = -1.;
  if (tF > tN && tF > 0.) {
    float tt = max(tN, 0.);
    for (int i = 0; i < 200; i++) {
      float d = map(ro + rd * tt).x;
      if (d < .0002) { t = tt; break; }
      tt += d * .9;
      if (tt > tF) break;
    }
  }
  if (t < 0.) return vec4(0.);
  if (uMode == 1) return vec4(1.);
  vec3 p = ro + rd * t, n = normal(p);
  float m = map(p).y;
  if (uMode == 2) {
    if (m < 1.5) return vec4(0.);
    vec3 e = emitAt(p.xy);
    return vec4(1., 1., 1., clamp(dot(e, vec3(.2126, .7152, .0722)) / max(dot(uEP, vec3(.2126, .7152, .0722)), 1e-3), 0., 1.5) / 1.5);
  }
  vec3 col = m > 1.5 ? shadeGlass(p, rd, n) : shadeMetal(p, rd, n, m > .5 ? uF0S : uF0B, m < .5);
  // the band's contact shadow, laid on the finished colour of the face beside it (a cue that it stands proud: the glass's own light
  // would not show a shadow, but the eye reads the dark edge as the ring's lip)
  return vec4(tone(col) * (m > .5 && m < 1.5 ? vec3(1.) : bandShadow(frame(p.xy), n)), 1.);
}
void main() {
  setup();
  vec2 base = vec2(uOff.x + gl_FragCoord.x - .5, uOff.y + (uTS - gl_FragCoord.y) - .5);
  vec4 acc = vec4(0.);
  float n = 0.;
  for (float j = 0.; j < 8.; j++) { if (j >= uSS) break;
    for (float i = 0.; i < 8.; i++) { if (i >= uSS) break;
      vec4 s = samp(base + (vec2(i, j) + .5) / uSS);
      acc += vec4(s.rgb * s.a, s.a); n++; } }
  float a = acc.a / n;
  vec3 c = acc.a > 1e-5 ? acc.rgb / acc.a : vec3(0.);
  o = vec4(pow(clamp(c, 0., 1.), vec3(1. / 2.2)), a);
}`;

// ---------------------------------------------------------------- PNG (straight alpha, written here: no canvas premultiply round trip)
const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(b) { let c = 0xffffffff; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; }
async function pngDataUrl(w, h, px) {
  const st = w * 4 + 1, raw = new Uint8Array(st * h);
  for (let y = 0; y < h; y++) {
    raw[y * st] = 1;                                   // filter: Sub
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

// ---------------------------------------------------------------- the renderer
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
const rad = d => d * Math.PI / 180;
const lin = hex => [1, 3, 5].map(i => Math.pow(parseInt(hex.slice(i, i + 2), 16) / 255, 2.2));
const mul = (v, k) => v.map(x => x * k);
async function renderRaw(c, S, ss, mode, shift, vh) {
  const { gl, U } = gl0();
  gl.uniform2f(U('uRes'), S, S); gl.uniform1f(U('uTS'), TS); gl.uniform1f(U('uSS'), ss);
  gl.uniform1i(U('uKind'), c.kind === 'C' ? 1 : 0); gl.uniform1i(U('uMode'), mode);
  gl.uniform2f(U('uShift'), shift[0], shift[1]); gl.uniform1f(U('uVH'), vh);
  gl.uniform3f(U('uCam'), Math.tan(rad(c.yaw)), Math.tan(rad(c.pitch)), c.camDist);
  gl.uniform4fv(U('uG'), c.g); gl.uniform4fv(U('uB'), c.band); gl.uniform4fv(U('uE'), c.e);
  gl.uniform3fv(U('uF0B'), c.f0b); gl.uniform3fv(U('uF0S'), c.f0s); gl.uniform3fv(U('uPanel'), c.panel); gl.uniform4fv(U('uLite'), c.lite);
  gl.uniform3fv(U('uEC'), c.ec); gl.uniform3fv(U('uEP'), c.ep); gl.uniform3fv(U('uEA'), c.ea); gl.uniform3fv(U('uED'), c.ed);
  gl.uniform4fv(U('uGlow'), c.glow); gl.uniform3fv(U('uHC'), c.hc); gl.uniform3fv(U('uOwn'), c.own); gl.uniform3fv(U('uShade'), c.shade); gl.uniform1f(U('uBounce'), c.bounce); gl.uniform1f(U('uBarrel'), c.barrel); gl.uniform1f(U('uBandGain'), c.bandGain); gl.uniform1f(U('uBandFill'), c.bandFill);
  const out = new Uint8Array(S * S * 4), tile = new Uint8Array(TS * TS * 4);
  for (let ty = 0; ty < S; ty += TS) for (let tx = 0; tx < S; tx += TS) {
    gl.uniform2f(U('uOff'), tx, ty);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.readPixels(0, 0, TS, TS, gl.RGBA, gl.UNSIGNED_BYTE, tile);
    for (let r = 0; r < TS; r++) {
      const y = ty + TS - 1 - r;
      if (y >= S) continue;
      const w = Math.min(TS, S - tx);
      out.set(tile.subarray(r * TS * 4, r * TS * 4 + w * 4), (y * S + tx) * 4);
    }
    await new Promise(r => setTimeout(r, 0));
  }
  return out;
}
// the letter's box from coverage (sub-pixel: a partly covered edge row counts by its fullest pixel)
function box(px, S, thr) {
  const rowMax = new Float32Array(S), colMax = new Float32Array(S);
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    let a = px[(y * S + x) * 4 + 3] / 255;
    if (thr != null) a = a >= thr ? 1 : 0;
    if (a > rowMax[y]) rowMax[y] = a;
    if (a > colMax[x]) colMax[x] = a;
  }
  const edge = (m, fwd) => {
    const idx = fwd ? [...Array(S).keys()] : [...Array(S).keys()].reverse();
    for (const i of idx) if (m[i] > .02) return fwd ? i + 1 - m[i] : i + m[i];
    return NaN;
  };
  return { x0: edge(colMax, true), x1: edge(colMax, false), y0: edge(rowMax, true), y1: edge(rowMax, false) };
}
// separable Gaussian of one channel, zero outside
function blur(src, S, sigma) {
  const r = Math.max(1, Math.ceil(sigma * 3.5)), w = [];
  let s = 0;
  for (let i = -r; i <= r; i++) { const v = Math.exp(-i * i / (2 * sigma * sigma)); w.push(v); s += v; }
  for (let i = 0; i < w.length; i++) w[i] /= s;
  const tmp = new Float32Array(S * S), out = new Float32Array(S * S);
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    let a = 0;
    for (let k = -r; k <= r; k++) { const xx = x + k; if (xx >= 0 && xx < S) a += src[y * S + xx] * w[k + r]; }
    tmp[y * S + x] = a;
  }
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    let a = 0;
    for (let k = -r; k <= r; k++) { const yy = y + k; if (yy >= 0 && yy < S) a += tmp[yy * S + x] * w[k + r]; }
    out[y * S + x] = a;
  }
  return out;
}
const smooth = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
// the halo under the letter: the glass's light (and a little of the whole letter) blurred by two Gaussians, as a light layer in the
// letter's own colour, windowed to zero alpha near the picture's edge; straight alpha out
function addHalo(px, glow, S, h) {
  const src = new Float32Array(S * S);
  for (let i = 0; i < S * S; i++) src[i] = (1 - h.cover) * glow[i * 4 + 3] / 255 + h.cover * px[i * 4 + 3] / 255;
  const b1 = blur(src, S, h.s1), b2 = blur(src, S, h.s2), out = new Uint8Array(px);
  const hc = h.rgb;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const i = y * S + x, e = Math.min(x, y, S - 1 - x, S - 1 - y);
    const v = h.gain * ((1 - h.w2) * b1[i] + h.w2 * b2[i]);
    const ha = h.peak * (1 - Math.exp(-v)) * smooth(h.e0, h.e1, e);
    const a = px[i * 4 + 3] / 255, A = a + (1 - a) * ha;
    if (A <= 0) { out.set([0, 0, 0, 0], i * 4); continue; }
    for (let k = 0; k < 3; k++) out[i * 4 + k] = Math.round((px[i * 4 + k] * a + hc[k] * ha * (1 - a)) / A);
    out[i * 4 + 3] = Math.round(A * 255);
    if (out[i * 4 + 3] === 0) out.set([0, 0, 0, 0], i * 4);
  }
  return out;
}
// measurements: letter box (alpha >= .5), padding, halo reach, the outer 1-4 px against the panel plate, arm tops, solid pixels
function measure(px, S, kind) {
  const b = box(px, S, .5);
  let ax0 = S, ay0 = S, ax1 = -1, ay1 = -1, border = 0, solid = 0, solid75 = 0;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const a = px[(y * S + x) * 4 + 3];
    if (a > 0) { ax0 = Math.min(ax0, x); ax1 = Math.max(ax1, x); ay0 = Math.min(ay0, y); ay1 = Math.max(ay1, y); }
    if (x === 0 || y === 0 || x === S - 1 || y === S - 1) border = Math.max(border, a);
    if (a >= 128) solid++;
    if (a >= 191) solid75++;
  }
  // distance (in px, 8-neighbour steps) from the outside (alpha < .5) for the solid pixels
  const dist = new Int32Array(S * S).fill(1e9), q = [];
  for (let i = 0; i < S * S; i++) if (px[i * 4 + 3] < 128) { dist[i] = 0; q.push(i); }
  for (let qi = 0; qi < q.length; qi++) {
    const i = q[qi], x = i % S, y = (i - x) / S;
    for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
      const xx = x + dx, yy = y + dy;
      if (xx < 0 || yy < 0 || xx >= S || yy >= S) continue;
      const j = yy * S + xx;
      if (dist[j] > dist[i] + 1) { dist[j] = dist[i] + 1; q.push(j); }
    }
  }
  const L = v => { v /= 255; return v <= .04045 ? v / 12.92 : Math.pow((v + .055) / 1.055, 2.4); };
  const bg = [15, 28, 43], lbg = .2126 * L(bg[0]) + .7152 * L(bg[1]) + .0722 * L(bg[2]);
  let rim = 0, low = 0;
  for (let i = 0; i < S * S; i++) {
    const d = dist[i];
    if (d < 1 || d > 4) continue;
    const a = px[i * 4 + 3] / 255, c = [0, 1, 2].map(k => px[i * 4 + k] * a + bg[k] * (1 - a));
    const l = .2126 * L(c[0]) + .7152 * L(c[1]) + .0722 * L(c[2]);
    rim++;
    if ((Math.max(l, lbg) + .05) / (Math.min(l, lbg) + .05) < 1.5) low++;
  }
  const dout = new Int32Array(S * S).fill(1e9), q2 = [];
  for (let i = 0; i < S * S; i++) if (px[i * 4 + 3] >= 128) { dout[i] = 0; q2.push(i); }
  for (let qi = 0; qi < q2.length; qi++) {
    const i = q2[qi], x = i % S, y = (i - x) / S;
    for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
      const xx = x + dx, yy = y + dy;
      if (xx < 0 || yy < 0 || xx >= S || yy >= S) continue;
      const j = yy * S + xx;
      if (dout[j] > dout[i] + 1) { dout[j] = dout[i] + 1; q2.push(j); }
    }
  }
  let haloPeak = 0;
  for (let i = 0; i < S * S; i++) if (dout[i] >= 2 && dout[i] <= 4) haloPeak = Math.max(haloPeak, px[i * 4 + 3] / 255);
  const info = { S, haloPeak: +haloPeak.toFixed(3), letter: { x0: +b.x0.toFixed(2), x1: +b.x1.toFixed(2), y0: +b.y0.toFixed(2), y1: +b.y1.toFixed(2),
    h: +((b.y1 - b.y0) / S).toFixed(4), w: +((b.x1 - b.x0) / S).toFixed(4) },
    pad: { l: +b.x0.toFixed(1), r: +(S - b.x1).toFixed(1), t: +b.y0.toFixed(1), b: +(S - b.y1).toFixed(1) },
    alphaBox: [ax0, ay0, ax1, ay1], haloGap: Math.min(ax0, ay0, S - 1 - ax1, S - 1 - ay1), borderAlpha: border,
    solid, solid75, rimLow: +(low / Math.max(rim, 1)).toFixed(4) };
  const A = (x, y) => px[(y * S + x) * 4 + 3] >= 128;
  const runs = (y) => { const r = []; let st = -1; for (let x = 0; x <= S; x++) { const on = x < S && A(x, y); if (on && st < 0) st = x; if (!on && st >= 0) { r.push([st, x - st]); st = -1; } } return r; };
  const cy = Math.round((b.y0 + b.y1) / 2);
  if (kind === 'U') {           // the first solid row of each arm (left / right half); arms and counter on a row 40 % down
    const top = (from, to) => { for (let y = 0; y < S; y++) for (let x = from; x < to; x++) if (A(x, y)) return y; return -1; };
    const mid = Math.round((b.x0 + b.x1) / 2);
    info.armTops = [top(0, mid), top(mid, S)];
    const r = runs(Math.round(b.y0 + .40 * (b.y1 - b.y0)));
    if (r.length === 2) info.arms = { left: r[0][1], right: r[1][1], counter: r[1][0] - r[0][0] - r[0][1] };
  } else {                      // the bowl's stroke on the middle row; the opening between the arms just inside the end cuts
    const r = runs(cy);
    if (r.length) info.bowl = r[0][1];
    let open = 1e9;
    for (let x = Math.floor(b.x1) - 12; x < Math.floor(b.x1) - 2; x++) {
      let y0 = -1, y1 = -1;
      for (let y = cy; y >= 0; y--) if (A(x, y)) { y0 = y; break; }
      for (let y = cy; y < S; y++) if (A(x, y)) { y1 = y; break; }
      if (y0 >= 0 && y1 >= 0) open = Math.min(open, y1 - y0 - 1);
    }
    info.open = open;
  }
  return info;
}
// ---------------------------------------------------------------- the looks
const CFG = {
  U: { kind: 'U', yaw: 7, pitch: 9, camDist: 30,
    g: [.29, .205, .835, 0],                    // H, W, outer half width
    band: [.30, .052, .014, .010], barrel: 3.4, bandGain: 1, bandFill: .06, // centre y, half length, stands proud, edge round; the ring's profile
    e: [.08, 1, .028, -1],                      // end corner round, seams, glass edge roll, contact shadow (below)
    shade: [.42, .52, .70],
    f0b: [.20, .50, .95], f0s: [.13, .27, .55], panel: [.6, .1, 1], lite: [.55, .30, 1.0, .9], own: [.06, .30, 1.],
    ec: mul([.80, .97, 1.], 1.5), ep: mul(lin('#18E6FF'), 2.2), ea: mul(lin('#1E90FF'), 1.9), ed: [0., .05, .42],
    glow: [.12, .62, .97, .35], hc: [.18, .62, 1.], bounce: 1.2,
    halo: { rgb: [40, 150, 255], cover: .6, s1: 1.8, s2: 4.6, w2: .5, gain: 10, peak: .36, e0: 10, e1: 17 } },
  C: { kind: 'C', yaw: 7, pitch: 9, camDist: 30,
    g: [.29, .205, rad(3), .44],                // H, W, lean of the arms, x of the vertical end cuts
    band: [.05, .052, .014, .010], barrel: 3.4, bandGain: 1.5, bandFill: .30,
    e: [.08, 1, .028, 1],
    shade: [.72, .50, .24],
    f0b: [.90, .60, .14], f0s: [1., .68, .17], panel: [.6, .12, 0], lite: [.50, .30, 1.0, .9], own: [1., .52, .06],
    ec: mul([1., .95, .78], 1.4), ep: mul(lin('#FFD447'), 2.0), ea: mul(lin('#E0A000'), 1.8), ed: [.40, .14, 0.],
    glow: [.12, .62, .97, .45], hc: [1., .66, .18], bounce: 1.2,
    halo: { rgb: [255, 190, 60], cover: .6, s1: 1.8, s2: 4.6, w2: .5, gain: 10, peak: .34, e0: 10, e1: 17 } },
};
window.__iconCfg = CFG;
const merge = (a, b) => { const o = Object.assign({}, a); for (const k in b || {}) o[k] = (b[k] && typeof b[k] === 'object' && !Array.isArray(b[k])) ? merge(a[k] || {}, b[k]) : b[k]; return o; };
// a small master: geometry and placement on whole pixels. The front face is square to the picture (shift-lens view), so its outline maps
// exactly: the letter's height, stroke, rims, channel, band and (U) outer width / (C) end cuts are rounded to whole pixels, the top edge
// and the left edge put on pixel lines, and the whole letter (with its sides) centred to the nearest pixel.
function snapFit(c, S, fill) {
  const g = c.g.slice(), band = c.band.slice();
  const N = Math.max(8, Math.round(fill * S)), upp = 2 / N;          // the front face's height in px; letter units per px
  const st = Math.max(3, Math.round(2 * g[0] / upp)); g[0] = st * upp / 2;
  const rim = Math.max(1, Math.round((c.g[0] - c.g[1]) / upp)); g[1] = g[0] - rim * upp;
  const bh = Math.max(1, Math.round(2 * band[1] / upp)); band[1] = bh * upp / 2;
  let wpx, x0;
  if (c.kind === 'U') {
    wpx = Math.round(2 * g[2] / upp); g[2] = wpx * upp / 2; x0 = -g[2];
    const bt = Math.round((1 - c.band[0] - c.band[1]) / upp);      // the band's top edge, px below the letter's top
    band[0] = 1 - (bt + bh / 2) * upp;
  } else {
    wpx = Math.round((1 + g[3]) / upp); g[3] = wpx * upp - 1; x0 = -1;
    const bl = Math.round((c.band[0] - c.band[1] + 1) / upp);      // the band's left edge, px right of the letter's left
    band[0] = -1 + (bl + bh / 2) * upp;
  }
  const sideX = .40 * Math.tan(rad(c.yaw)) / upp, sideY = .40 * Math.tan(rad(c.pitch)) / upp;
  const left = Math.round((S - (wpx + sideX)) / 2), top = Math.round((S - (N + sideY)) / 2);
  const vh = S / 2 * upp;
  const shift = [x0 - (left - S / 2) * upp, 1 - (S / 2 - top) * upp];
  return { c: Object.assign({}, c, { g, band }), shift, vh, N, upp, st, rim, bh, wpx, left, top };
}
// the small masters' own settings (S = their size in px): no seams (sub-pixel), the contact shadow only from 48 px, less glass edge
// roll (no 1 px streaks), a slightly wider core, a smaller and fainter halo that still fits the few pixels of padding
function smallOver(kind, S) {
  const c = CFG[kind], k = S / 256;
  return { e: [c.e[0], 0, .012, S >= 48 ? c.e[3] * .8 : 0], glow: [.15, c.glow[1], c.glow[2], c.glow[3]],
    halo: Object.assign({}, c.halo, { s1: Math.max(.55, c.halo.s1 * k), s2: Math.max(1.2, c.halo.s2 * k), peak: .14, e0: 0, e1: Math.max(1.5, 3 * k * 4) }) };
}
window.__smallOver = smallOver;
window.__measure = measure;
window.__icon = async (kind, size, ss, opt) => {
  opt = opt || {};
  const S = size || 256;
  let c = merge(CFG[kind], opt.over);
  let shift, vh, snap = null;
  if (opt.snap) {
    snap = snapFit(c, S, opt.fill || .80);
    c = snap.c; shift = snap.shift; vh = snap.vh;
  } else {
    const target = opt.fill || .82;
    shift = [kind === 'C' ? -.2 : 0, 0]; vh = 1.22;
    for (let it = 0; it < 3; it++) {           // fit: the letter's height = target of the picture, centred
      const b = box(await renderRaw(c, S, 2, 1, shift, vh), S);
      const upp = 2 * vh / S;
      shift = [shift[0] + ((b.x0 + b.x1) / 2 - S / 2) * upp, shift[1] - ((b.y0 + b.y1) / 2 - S / 2) * upp];
      vh = vh * (b.y1 - b.y0) / (S * target);
    }
  }
  let px = await renderRaw(c, S, ss || 6, 0, shift, vh);
  if (c.halo && c.halo.peak > 0) {
    const glow = await renderRaw(c, S, Math.min(ss || 6, 4), 2, shift, vh);
    px = addHalo(px, glow, S, c.halo);
  }
  window.__iconInfo = Object.assign({ kind, shift, vh, snap: snap && { N: snap.N, st: snap.st, rim: snap.rim, bh: snap.bh, wpx: snap.wpx, left: snap.left, top: snap.top } }, measure(px, S, kind));
  return pngDataUrl(S, S, px);
};
})();
