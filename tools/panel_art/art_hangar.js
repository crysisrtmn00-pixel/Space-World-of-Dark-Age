// Space World of Dark Age: the hangar bay behind the player's ship. An original ray-marched render (no borrowed pictures): a long hall
// with structural ribs, ceiling beams and light panels, a catwalk, teal and blue light strips, a glossy deck with seams and a landing
// circle, and a huge window at the far end onto space and a planet. window.__hangarRender(W, H, ss) -> data URL (WebP);
// window.__hangarPad = where the landing circle's centre and size fall on the picture (for placing the ship).
(function () {
const VS = `#version 300 es
in vec2 a; void main() { gl_Position = vec4(a, 0., 1.); }`;
const FS = `#version 300 es
precision highp float;
uniform vec2 uRes; uniform vec2 uOff; uniform float uTS; uniform float uSS;
uniform vec3 uRo; uniform vec3 uTa; uniform float uFov; float uSeed = 0.;
out vec4 o;
const float PI = 3.14159265;
float hash12(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float hash13(vec3 p3) { p3 = fract(p3 * .1031); p3 += dot(p3, p3.zyx + 31.32); return fract((p3.x + p3.y) * p3.z); }
float vnoise(vec3 x) {
  vec3 i = floor(x), f = fract(x), u = f * f * (3. - 2. * f);
  float a = hash13(i), b = hash13(i + vec3(1, 0, 0)), c = hash13(i + vec3(0, 1, 0)), d = hash13(i + vec3(1, 1, 0));
  float e = hash13(i + vec3(0, 0, 1)), f1 = hash13(i + vec3(1, 0, 1)), g = hash13(i + vec3(0, 1, 1)), h = hash13(i + vec3(1, 1, 1));
  return mix(mix(mix(a, b, u.x), mix(c, d, u.x), u.y), mix(mix(e, f1, u.x), mix(g, h, u.x), u.y), u.z);
}
float fbm(vec3 p) { float s = 0., a = .5; for (int i = 0; i < 5; i++) { s += a * vnoise(p); p = p * 2.03 + vec3(1.7, 9.2, 3.1); a *= .5; } return s; }
float sdBox(vec3 p, vec3 b) { vec3 q = abs(p) - b; return length(max(q, 0.)) + min(max(q.x, max(q.y, q.z)), 0.); }
// ------------------------------------------------------------------ the hall (metres): floor y = 0, ceiling y = 18, walls x = +-20,
// far wall z = -78 with the window x +-16, y 2.5..16.5; the landing circle at (0, 0, -6), radius 6
const float HW = 20., HH = 18., FZ = -78.;
vec2 map(vec3 p) {
  float d = p.y, m = 1.;                                                   // deck
  float c = HH - p.y; if (c < d) { d = c; m = 2.; }                        // ceiling
  float w = HW - abs(p.x); if (w < d) { d = w; m = 3.; }                   // side walls
  float fw = max(p.z - FZ, -(FZ - 4. - p.z));                              // the far wall slab (4 m thick)
  fw = max(-(p.z - FZ), p.z - FZ - .0) ;
  fw = abs(p.z - (FZ - 2.)) - 2.;
  float win = sdBox(p - vec3(0., 9.5, FZ - 2.), vec3(16., 7., 3.));
  fw = max(fw, -win);
  if (fw < d) { d = fw; m = 4.; }
  // window mullions: two vertical, one horizontal
  vec3 wp = p - vec3(0., 9.5, FZ - .4);
  float mul = min(sdBox(vec3(abs(wp.x) - 5.4, wp.y, wp.z), vec3(.22, 7., .3)), sdBox(vec3(wp.x, wp.y - 2.2, wp.z), vec3(16., .18, .3)));
  if (mul < d) { d = mul; m = 4.; }
  // wall ribs every 7 m, a little deeper near the floor
  vec3 q = p; q.z = mod(q.z + 3.5, 7.) - 3.5;
  float rib = sdBox(vec3(abs(q.x) - (HW - .8), q.y - 9., q.z), vec3(.8, 9., .42));
  rib = min(rib, sdBox(vec3(abs(q.x) - (HW - 1.5), q.y - .9, q.z), vec3(1.5, .9, .6)));
  if (p.z > FZ && rib < d) { d = rib; m = 5.; }
  // ceiling beams every 7 m and one long spine
  vec3 r = p; r.z = mod(r.z + 3.5, 7.) - 3.5;
  float beam = min(sdBox(vec3(r.x, r.y - (HH - .7), r.z), vec3(HW, .7, .38)), sdBox(vec3(p.x, p.y - (HH - .4), p.z + 30.), vec3(.6, .4, 60.)));
  if (beam < d) { d = beam; m = 6.; }
  // a catwalk along the left wall at 7 m, with a rail
  float slab = sdBox(p - vec3(-(HW - 1.7), 7., -30.), vec3(1.7, .18, 52.));
  float rail = min(sdBox(p - vec3(-(HW - 3.35), 8.1, -30.), vec3(.04, .04, 52.)), sdBox(p - vec3(-(HW - 3.35), 7.6, -30.), vec3(.03, .03, 52.)));
  vec3 pp = p; pp.z = mod(pp.z + 1.25, 2.5) - 1.25;
  rail = min(rail, sdBox(pp - vec3(-(HW - 3.35), 7.6, 0.), vec3(.035, .5, .035)));
  if (slab < d) { d = slab; m = 7.; }
  if (rail < d) { d = rail; m = 8.; }
  // cargo crates by the right wall
  vec3 cp = p - vec3(15.6, 1.1, -34.);
  float crate = min(sdBox(cp, vec3(1.1, 1.1, 1.4)), min(sdBox(cp - vec3(0., 0., 3.2), vec3(1.1, 1.1, 1.4)), sdBox(cp - vec3(0., 2.2, 1.6), vec3(1., 1.05, 1.3))));
  if (crate < d) { d = crate; m = 9.; }
  return vec2(d, m);
}
vec3 normal(vec3 p) {
  vec2 e = vec2(.002, 0.);
  return normalize(vec3(map(p + e.xyy).x - map(p - e.xyy).x, map(p + e.yxy).x - map(p - e.yxy).x, map(p + e.yyx).x - map(p - e.yyx).x));
}
vec2 march(vec3 ro, vec3 rd, float tmax) {
  float t = .02;
  for (int i = 0; i < 180; i++) {
    vec2 h = map(ro + rd * t);
    if (h.x < .0015 * t) return vec2(t, h.y);
    t += h.x;
    if (t > tmax) break;
  }
  return vec2(-1.);
}
float shadow(vec3 ro, vec3 rd, float tmax) {
  float res = 1., t = .05;
  for (int i = 0; i < 40; i++) {
    float h = map(ro + rd * t).x;
    res = min(res, 10. * h / t);
    t += clamp(h, .05, 1.5);
    if (res < .01 || t > tmax) break;
  }
  return clamp(res, 0., 1.);
}
float ao(vec3 p, vec3 n) {
  float occ = 0., s = 1.;
  for (int i = 1; i <= 5; i++) { float h = .12 * float(i); occ += (h - map(p + n * h).x) * s; s *= .65; }
  return clamp(1. - 1.6 * occ, 0., 1.);
}
// ------------------------------------------------------------------ the view through the window
vec3 space(vec3 rd) {
  vec3 c = vec3(.004, .008, .014);
  vec3 p = rd * 3.;
  float neb = smoothstep(.5, .8, fbm(p + vec3(2., 7., 1.)));
  c += mix(vec3(.02, .07, .06), vec3(.03, .06, .14), smoothstep(.4, .7, fbm(p * 2. + 5.))) * neb;
  vec2 g = rd.xy / max(.2, -rd.z) * 420.; vec2 id = floor(g), f = fract(g) - .5;
  float h = hash12(id); if (h < .07) { float r = length(f - (vec2(hash12(id + 2.), hash12(id + 5.)) - .5) * .6); c += vec3(.8, .9, 1.) * exp(-r * r * 40.) * (.3 + 2. * pow(hash12(id + 9.), 6.)); }
  // a planet low in the window, its lit limb on the right
  vec3 P = normalize(vec3(.07, -.16, -1.)), S = normalize(vec3(.75, .5, -.35));
  float cosr = cos(.17);
  float dd = dot(rd, P);
  if (dd > cosr) {
    vec3 n = normalize(rd - P * (dd - sqrt(max(0., dd * dd - (dd * dd - cosr * cosr)))) );
    vec3 sp = normalize(rd * 2.5 - P * 2.5 * 1.);
    float u = acos(clamp(dd, -1., 1.)) / .17;                              // 0 centre .. 1 limb
    vec3 nn = normalize(mix(-P, normalize(rd - P * dd), u));
    float lit = smoothstep(-.1, .5, dot(nn, S));
    float land = smoothstep(.5, .54, fbm(nn * 4. + 3.));
    vec3 alb = mix(vec3(.01, .04, .07), vec3(.05, .07, .05), land);
    float cloud = smoothstep(.55, .8, fbm(nn * 7. + 11.));
    vec3 pc = alb * (lit * 1.6 + .02);
    pc = mix(pc, vec3(.8, .9, 1.) * (lit * 1.3 + .01), cloud * .8);
    pc += vec3(1., .8, .5) * pow(vnoise(nn * 200.), 10.) * land * (1. - lit) * .8;
    pc += vec3(.35, .7, 1.) * pow(u, 6.) * (.3 + 1.5 * lit);
    c = pc;
  } else {
    float ang = acos(clamp(dd, -1., 1.)) - .17;
    c += vec3(.3, .65, 1.) * exp(-ang / .012) * 1.1 * smoothstep(-.2, .6, dot(normalize(rd - P * dd), S));
  }
  return c;
}
// ------------------------------------------------------------------ shading
const vec3 TEAL = vec3(.25, .95, .85), BLUE = vec3(.35, .65, 1.);
vec3 emissive(vec3 p, float m, vec3 n) {
  vec3 e = vec3(0);
  if (m == 2.) {                    // ceiling panels between the beams
    vec2 c = vec2(mod(p.x + 2.5, 5.) - 2.5, mod(p.z + 3.5, 7.) - 3.5);
    float panel = step(abs(c.x), 1.6) * step(abs(c.y), 2.2) * step(abs(p.x), 15.);
    e += vec3(.75, .9, 1.) * panel * 1.1;
  }
  if (m == 3. || m == 5.) {         // light strips along the walls (low teal, high blue) and on the ribs' faces
    float s1 = 1. - smoothstep(.06, .1, abs(p.y - 2.6)), s2 = 1. - smoothstep(.05, .08, abs(p.y - 12.4));
    e += TEAL * s1 * 2.4 + BLUE * s2 * 1.6;
    if (m == 5.) { vec3 q = p; q.z = mod(q.z + 3.5, 7.) - 3.5; e += BLUE * (1. - smoothstep(.05, .09, abs(q.z))) * step(4.5, p.y) * step(p.y, 15.) * .9 * step(.5, abs(n.x)); }
  }
  if (m == 1.) {                    // deck: guide lights along the lanes, the landing circle's lights
    vec2 g = vec2(abs(p.x) - 9., mod(p.z + 2., 4.) - 2.);
    e += TEAL * exp(-dot(g, g) * 60.) * 3.;
    float r = length(p.xz - vec2(0., -6.)), a = atan(p.z + 6., p.x);
    float ringL = exp(-pow((r - 6.35) / .06, 2.)) * step(.5, fract(a / (2. * PI) * 24.) );
    e += BLUE * ringL * 2.2;
  }
  if (m == 4.) {                    // window frame edge light
    vec3 wp = p - vec3(0., 9.5, FZ);
    float edge = step(abs(wp.x), 16.15) * step(abs(wp.y), 7.15) * (1. - step(abs(wp.x), 15.85) * step(abs(wp.y), 6.85));
    e += BLUE * edge * 1.3;
  }
  return e;
}
vec3 albedo(vec3 p, float m, vec3 n) {
  if (m == 1.) {                    // deck plates (4 m) with seams, worn paint, the landing circle and lane lines
    vec2 t = p.xz / 4.; vec2 f = fract(t), id = floor(t);
    float seam = min(min(f.x, 1. - f.x), min(f.y, 1. - f.y));
    float h = hash12(id);
    vec3 c = vec3(.038, .05, .05) * (.85 + .3 * h) * (.85 + .3 * fbm(vec3(p.xz * .6, 1.)));
    c *= mix(.45, 1., smoothstep(.0, .012, seam));
    float r = length(p.xz - vec2(0., -6.));
    float paint = (1. - smoothstep(.12, .16, abs(r - 6.))) + (1. - smoothstep(.06, .09, abs(r - 4.6))) * .6;
    paint += (1. - smoothstep(.07, .1, abs(abs(p.x) - 9.4))) * step(p.z, -2.) * .8;          // lane lines
    float hz = step(abs(abs(p.x) - 9.95), .3) * step(.5, fract((p.z + p.x) * .8));            // green-black hazard bands
    c = mix(c, vec3(.55, .62, .68), clamp(paint, 0., 1.) * .7);
    c = mix(c, vec3(.06, .22, .14), hz * .8);
    return c;
  }
  if (m == 2.) return vec3(.03, .035, .04);
  if (m == 3.) {                    // wall panels
    vec2 t = vec2(p.z / 3.5, p.y / 2.25); vec2 f = fract(t), id = floor(t);
    float seam = min(min(f.x, 1. - f.x), min(f.y, 1. - f.y));
    return vec3(.09, .1, .11) * (.75 + .4 * hash12(id + floor(p.x))) * mix(.5, 1., smoothstep(0., .03, seam));
  }
  if (m == 4.) return vec3(.06, .07, .08);
  if (m == 5.) return vec3(.13, .145, .16);
  if (m == 6.) return vec3(.05, .055, .06);
  if (m == 7.) { vec2 g = fract(p.xz * 6.); return vec3(.1, .11, .12) * mix(.4, 1., step(.3, min(g.x, g.y))); }
  if (m == 8.) return vec3(.3, .32, .34);
  if (m == 9.) { vec3 q = abs(fract(p * .9) - .5); return mix(vec3(.05, .16, .11), vec3(.1, .12, .13), step(.4, max(q.x, q.y))); }
  return vec3(.1);
}
// point lights under the ceiling (the panels' light), the window's cool light, the teal strips' spill
vec3 lighting(vec3 p, vec3 n, vec3 rd, float m) {
  vec3 col = vec3(0);
  for (int i = 0; i < 4; i++) {
    vec3 lp = vec3(0., HH - 1.6, 6. - float(i) * 17.);
    vec3 l = lp - p; float dl = length(l); l /= dl;
    float diff = max(dot(n, l), 0.);
    if (diff > 0.) {
      float sh = shadow(p + n * .02, l, dl);
      vec3 h = normalize(l - rd); float spec = pow(max(dot(n, h), 0.), m == 1. ? 60. : 24.);
      col += vec3(.75, .88, 1.) * (diff + spec * .6) * sh * 200. / (dl * dl + 40.);
    }
  }
  // the window: a big cool area light far ahead
  vec3 wl = normalize(vec3(0., 9.5, FZ) - p); float wd = max(dot(n, wl), 0.);
  col += vec3(.25, .45, .8) * wd * .45 * smoothstep(FZ, FZ + 60., p.z) * 0. + vec3(.2, .4, .75) * wd * .22;
  // the strips' spill onto the deck near the walls and the ribs
  float nearW = exp(-(HW - abs(p.x)) * .55);
  col += TEAL * nearW * .35 * max(n.y, 0.) + BLUE * nearW * .15;
  col += vec3(.04, .07, .1) * .5;                                   // ambient
  return col;
}
vec3 shade(vec3 ro, vec3 rd, out float tHit, bool allowRefl) {
  vec2 h = march(ro, rd, 140.);
  if (h.x < 0.) { tHit = 1e4; return space(rd); }
  tHit = h.x;
  vec3 p = ro + rd * h.x, n = normal(p);
  // the window: rays that pass the far wall's opening see space
  if (p.z < FZ - 3.9) { return space(rd); }
  float m = h.y;
  vec3 alb = albedo(p, m, n), col = alb * lighting(p, n, rd, m) * ao(p, n) + emissive(p, m, n);
  if (m == 1. && allowRefl) {       // the glossy deck: one reflection, slightly rough
    vec3 bn = normalize(n + (vec3(hash13(p * 91.7 + uSeed), 0., hash13(p * 57.3 + uSeed + 3.1)) - .5) * .008);
    vec3 rr = reflect(rd, bn);
    vec2 h2 = march(p + n * .03, rr, 120.);
    vec3 rc;
    if (h2.x < 0.) rc = space(rr);
    else {
      vec3 p2 = p + n * .03 + rr * h2.x, n2 = normal(p2);
      if (p2.z < FZ - 3.9) rc = space(rr);
      else rc = albedo(p2, h2.y, n2) * lighting(p2, n2, rr, h2.y) * .8 + emissive(p2, h2.y, n2);
    }
    float fr = .05 + .5 * pow(1. - max(dot(-rd, n), 0.), 4.);
    col = mix(col, rc, fr);
  }
  return col;
}
vec3 render(vec2 px) {
  vec3 ro = uRo, ww = normalize(uTa - ro), uu = normalize(cross(ww, vec3(0, 1, 0))), vv = cross(uu, ww);
  float f = uRes.x * .5 / tan(radians(uFov * .5));
  vec3 rd = normalize(uu * (px.x - uRes.x * .5) + vv * (uRes.y * .5 - px.y) + ww * f);
  float t;
  vec3 col = shade(ro, rd, t, true);
  // the hall's haze: cool, a little brighter toward the window and under the ceiling lights
  float fogA = 1. - exp(-min(t, 160.) * .0048);
  float toward = pow(max(dot(rd, normalize(vec3(0., 9.5, FZ) - ro)), 0.), 14.);
  vec3 fogC = vec3(.02, .045, .065) + vec3(.1, .22, .38) * toward + vec3(.03, .06, .07) * smoothstep(.0, .5, rd.y);
  col = mix(col, fogC, fogA * .85);
  return col;
}
void main() {
  vec2 base = vec2(uOff.x + gl_FragCoord.x - .5, uOff.y + (uTS - gl_FragCoord.y) - .5);
  vec3 c = vec3(0); float n = 0.;
  for (float j = 0.; j < 4.; j++) { if (j >= uSS) break; for (float i = 0.; i < 4.; i++) { if (i >= uSS) break;
    uSeed = i * 7.31 + j * 3.17; c += render(base + (vec2(i, j) + .5) / uSS); n++; } }
  c /= n;
  c = 1. - exp(-c * 1.25);
  c = pow(c, vec3(1. / 2.2));
  vec2 uv = (base + .5) / uRes; c *= 1. - .45 * pow(length((uv - .5) * vec2(1., .9)), 2.4);
  c += (hash12(base * 1.37) - .5) / 255.;
  o = vec4(c, 1.);
}`;
const CAM = { ro: [0, 12.5, 15], ta: [0, 1.5, -14], fov: 62 };
function project(W, H, p) {
  const sub = (a, b) => a.map((v, i) => v - b[i]), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const norm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
  const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
  const ww = norm(sub(CAM.ta, CAM.ro)), uu = norm(cross(ww, [0, 1, 0])), vv = cross(uu, ww), f = W * .5 / Math.tan(CAM.fov * .5 * Math.PI / 180);
  const d = sub(p, CAM.ro), z = dot(d, ww);
  return [W * .5 + dot(d, uu) / z * f, H * .5 - dot(d, vv) / z * f];
}
window.__hangarRender = async (W, H, ss, TS) => {
  TS = TS || 128;
  const gc = document.createElement('canvas'); gc.width = TS; gc.height = TS;
  const gl = gc.getContext('webgl2', { preserveDrawingBuffer: true, antialias: false });
  const sh = (t, s) => { const x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); return x; };
  const pr = gl.createProgram(); gl.attachShader(pr, sh(gl.VERTEX_SHADER, VS)); gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, FS)); gl.linkProgram(pr);
  if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(pr));
  gl.useProgram(pr);
  const buf = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  const loc = gl.getAttribLocation(pr, 'a'); gl.enableVertexAttribArray(loc); gl.vertexAttribPointer(loc, 2, gl.FLOAT, false, 0, 0);
  const U = n => gl.getUniformLocation(pr, n);
  gl.uniform2f(U('uRes'), W, H); gl.uniform1f(U('uTS'), TS); gl.uniform1f(U('uSS'), ss || 1);
  gl.uniform3f(U('uRo'), ...CAM.ro); gl.uniform3f(U('uTa'), ...CAM.ta); gl.uniform1f(U('uFov'), CAM.fov);
  const out = document.createElement('canvas'); out.width = W; out.height = H; const g2 = out.getContext('2d');
  const t0 = performance.now();
  for (let ty = 0; ty < H; ty += TS) for (let tx = 0; tx < W; tx += TS) {
    gl.uniform2f(U('uOff'), tx, ty); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.finish();
    g2.drawImage(gc, tx, ty);
    await new Promise(r => setTimeout(r, 0));
  }
  window.__artMs = performance.now() - t0;
  const c = project(W, H, [0, 0, -6]), e = project(W, H, [6, 0, -6]), fz = project(W, H, [0, 0, -12]), nz = project(W, H, [0, 0, 0]);
  window.__hangarPad = { W, H, cx: c[0] / W, cy: c[1] / H, rx: (e[0] - c[0]) / W, ry: (nz[1] - fz[1]) / 2 / H };
  return out.toDataURL('image/webp', .92);
};
})();
