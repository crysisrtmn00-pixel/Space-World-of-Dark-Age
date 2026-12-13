// Space World of Dark Age panel backdrop: an original procedural render (no borrowed pictures).
// The night side of a planet with city lights, clouds and a thin lit atmosphere; an artificial moon: half natural cratered rock, half
// built over with a plated city and its lights, a ragged construction edge between; a dark green / blue nebula and stars.
// Rendered tile by tile with WebGL2 into one canvas. window.__artRender(W, H, ss) -> data URL (WebP)
(function () {
const VS = `#version 300 es
in vec2 a; void main() { gl_Position = vec4(a, 0., 1.); }`;
const FS = `#version 300 es
precision highp float;
uniform vec2 uRes; uniform vec2 uOff; uniform float uTS; uniform float uSS;
out vec4 o;
const float PI = 3.14159265;
float hash12(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float hash13(vec3 p3) { p3 = fract(p3 * .1031); p3 += dot(p3, p3.zyx + 31.32); return fract((p3.x + p3.y) * p3.z); }
vec3 hash33(vec3 p) { p = fract(p * vec3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return fract((p.xxy + p.yxx) * p.zyx); }
float vnoise(vec3 x) {
  vec3 i = floor(x), f = fract(x), u = f * f * f * (f * (f * 6. - 15.) + 10.);
  float a = hash13(i), b = hash13(i + vec3(1, 0, 0)), c = hash13(i + vec3(0, 1, 0)), d = hash13(i + vec3(1, 1, 0));
  float e = hash13(i + vec3(0, 0, 1)), f1 = hash13(i + vec3(1, 0, 1)), g = hash13(i + vec3(0, 1, 1)), h = hash13(i + vec3(1, 1, 1));
  return mix(mix(mix(a, b, u.x), mix(c, d, u.x), u.y), mix(mix(e, f1, u.x), mix(g, h, u.x), u.y), u.z);
}
float fbm(vec3 p) { float s = 0., a = .5; for (int i = 0; i < 6; i++) { s += a * vnoise(p); p = p * 2.03 + vec3(1.7, 9.2, 3.1); a *= .5; } return s; }
float fbm4(vec3 p) { float s = 0., a = .5; for (int i = 0; i < 4; i++) { s += a * vnoise(p); p = p * 2.07 + vec3(4.1, 1.3, 7.7); a *= .5; } return s; }
vec2 sph(vec3 c, float r, vec3 ro, vec3 rd) {      // ray-sphere: (t near, t far) or (-1)
  vec3 oc = ro - c; float b = dot(oc, rd), q = dot(oc, oc) - r * r, h = b * b - q;
  if (h < 0.) return vec2(-1.); h = sqrt(h); return vec2(-b - h, -b + h);
}
mat3 rotY(float a) { float c = cos(a), s = sin(a); return mat3(c, 0, -s, 0, 1, 0, s, 0, c); }
mat3 rotX(float a) { float c = cos(a), s = sin(a); return mat3(1, 0, 0, 0, c, s, 0, -s, c); }
// ------------------------------------------------------------------ scene
const vec3 SUN = normalize(vec3(.78, .30, -.72));
const vec3 PC = vec3(10.5, -15.2, -30.);  const float PR = 15.6;     // the planet
uniform vec3 MC; uniform float MR;                                   // the artificial moon (placed from the screen by the script)

vec3 stars(vec2 px) {
  vec3 col = vec3(0);
  for (int L = 0; L < 3; L++) {
    float cell = L == 0 ? 6. : L == 1 ? 17. : 53.;
    float dens = L == 0 ? .16 : L == 1 ? .2 : .14;
    vec2 g = px / cell, id = floor(g);
    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
      vec2 cid = id + vec2(dx, dy); float h = hash12(cid + float(L) * 17.1);
      if (h > dens) continue;
      vec2 sp = (cid + .5 + (vec2(hash12(cid + 3.1), hash12(cid + 7.7)) - .5) * .8) * cell;
      vec2 d = px - sp; float r2 = dot(d, d);
      float m = pow(hash12(cid + 1.3 + float(L)), L == 0 ? 6. : L == 1 ? 3.5 : 2.);
      float br = (L == 0 ? .22 : L == 1 ? .55 : 1.25) * (.12 + m);
      float rad = L == 2 ? .75 + m * .9 : .5 + m * .45;
      float core = exp(-r2 / (rad * rad));
      float t = hash12(cid + 9.4);
      vec3 tint = t < .25 ? vec3(.72, .86, 1.) : t < .35 ? vec3(.8, 1., .92) : t < .42 ? vec3(1., .9, .78) : vec3(.93, .96, 1.);
      col += tint * core * br;
      if (L == 2 && m > .82) {     // the very brightest: faint, short diffraction spikes
        float sx = exp(-abs(d.y) * 2.2) * exp(-abs(d.x) / (4. + 10. * m)), sy = exp(-abs(d.x) * 2.2) * exp(-abs(d.y) / (4. + 10. * m));
        col += tint * (sx + sy) * .22 * (m - .8) * 5.;
      }
    }
  }
  return col;
}
vec3 nebula(vec3 rd) {
  vec3 p = rd * 2.3 + vec3(3.7, 1.9, .4);
  float n = fbm(p + .6 * vec3(fbm4(p * 1.7), fbm4(p * 1.7 + 4.2), 0.));
  float n2 = fbm(p * 2.1 + vec3(9.1, 2.2, 5.5));
  float band = exp(-pow((rd.y * .9 - rd.x * .42 + .02) / .26, 2.));    // a soft diagonal band (our galaxy's plane)
  float w = smoothstep(.42, .78, n) * (.35 + .65 * band);
  vec3 green = vec3(.020, .085, .066), teal = vec3(.026, .11, .13), blue = vec3(.03, .06, .16);
  vec3 c = mix(green, teal, smoothstep(.35, .7, n2)) * w + blue * smoothstep(.5, .85, n2) * band * .6;
  c += vec3(.05, .09, .12) * pow(max(0., n - .55), 2.) * 2.2 * band;     // a few brighter filaments
  return c;
}
// the planet's surface colour (night side with cities, a thin day crescent, clouds)
vec3 planetSurface(vec3 n, vec3 rd) {
  vec3 q = rotX(.35) * rotY(-.6) * n;
  float ls = fbm(q * 2.4 + vec3(1.3, 4.7, 2.2));
  float land = smoothstep(.50, .53, ls);
  float hills = fbm(q * 9. + 3.3);
  float day = dot(n, SUN), lit = smoothstep(-.06, .35, day);
  vec3 ocean = vec3(.006, .025, .05), ground = mix(vec3(.02, .045, .035), vec3(.06, .07, .05), hills);
  vec3 alb = mix(ocean, ground, land);
  float cl = fbm(q * 7. + 11.1), coast = 1. - smoothstep(0., .03, abs(ls - .515));
  float dots = pow(vnoise(q * 190.), 9.) * 1.6 + pow(vnoise(q * 520. + 7.), 14.) * 2.2;
  float city = land * (smoothstep(.56, .72, cl) * dots + coast * smoothstep(.48, .64, cl) * dots * .9);
  city *= 1. - lit;
  vec3 cq = q * 5. + vec3(fbm4(q * 3.), fbm4(q * 3. + 5.), 0.) * 1.4;
  float cloud = smoothstep(.5, .78, fbm(cq));
  vec3 c = alb * (lit * 1.6 + .015);
  vec3 h = normalize(SUN - rd); float spec = pow(max(dot(n, h), 0.), 90.) * (1. - land) * lit;
  c += vec3(.7, .85, 1.) * spec * 1.2;
  c += vec3(1., .76, .45) * city * .38 + vec3(.5, .9, 1.) * city * .1;
  c = mix(c, vec3(.75, .86, .95) * (lit * 1.25 + .006), cloud * .85);
  c *= 1. - cloud * (1. - lit) * .6;
  return c;
}
// craters on the natural half: dark floors, bright rims (seen from far, like a moon's albedo)
vec2 craters(vec3 p) {
  vec3 i = floor(p), f = fract(p);
  float sh = 0., rim = 0.;
  for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
    vec3 g = vec3(x, y, z), oo = hash33(i + g);
    if (oo.y > .62) continue;
    float r = .16 + .32 * oo.x * oo.x, d = length(g + oo - f);
    sh -= (1. - smoothstep(r * .7, r, d)) * .28 * (1. - .6 * d / r);
    rim += exp(-pow((d - r) / (r * .15), 2.)) * .35;
  }
  return vec2(sh, rim);
}
vec3 moonSurface(vec3 n, vec3 rd) {
  vec3 q = rotX(-.22) * rotY(.5) * n;
  float diff = max(dot(n, SUN), 0.), term = smoothstep(-.04, .3, dot(n, SUN));
  float fill = max(dot(n, normalize(PC - MC)), 0.);          // light thrown back by the planet (a cool fill on the night side)
  // where the city ends: a ragged edge down the middle of the disc (natural moon on the left, the city on the right)
  float bnd = n.x * 1.05 - n.y * .12 + .04 + .26 * (fbm4(q * 3.5) - .5) + .06 * (vnoise(q * 18.) - .5);
  float built = smoothstep(-.012, .012, bnd), edgeBand = 1. - smoothstep(.0, .045, abs(bnd));
  // natural rock
  vec2 c1 = craters(q * 4.2), c2 = craters(q * 11. + 5.);
  float reg = fbm(q * 6. + 2.);
  vec3 rock = vec3(.19, .2, .21) * (.72 + .45 * reg + c1.x + c2.x * .6) + vec3(.2) * (c1.y + c2.y * .5);
  // the built half: plating in panels with seams, frames, lights
  float lat = asin(clamp(q.y, -1., 1.)), lon = atan(q.z, q.x);
  vec2 uv = vec2(lon / PI * 64., lat / PI * 40.);
  vec2 id = floor(uv), f = fract(uv);
  float k = hash12(id) > .7 ? 3. : 2.;
  vec2 sub = floor(f * k), f2 = fract(f * k);
  float h3 = hash12(id * 7. + sub), h2 = hash12(id + 5.5);
  float seam = min(min(f.x, 1. - f.x), min(f.y, 1. - f.y)), seam2 = min(min(f2.x, 1. - f2.x), min(f2.y, 1. - f2.y));
  float frame = smoothstep(.46, .5, max(abs(fract(lat / PI * 40. / 8.) - .5), abs(fract(lon / PI * 64. / 12.) - .5)));
  vec3 plate = vec3(.15, .17, .19) * (.68 + .22 * h3 + .1 * h2) * mix(.35, 1., smoothstep(0., .04, seam)) * mix(.74, 1., smoothstep(0., .05, seam2)) * (1. + frame * .4);
  // city lights on the built half: dense warm specks along the frames and in clusters, cool beacons; only on the dark side
  float cluster = smoothstep(.42, .74, fbm4(q * 5. + 9.));
  float specks = pow(vnoise(q * 300.), 10.) * 3. + pow(vnoise(q * 760. + 3.), 14.) * 4.;
  float lights = (specks * cluster * 1.25 + frame * pow(hash12(floor(uv * 4.)), 12.) * 1.4 * (.35 + cluster)) * (1. - term);
  float win = step(.975, hash12(id * 3.7 + sub * 1.3)) * step(.3, seam2) * (1. - term) * (.3 + cluster);
  vec3 alb = mix(rock, plate, built);
  vec3 c = alb * (diff * 2.1 + .007) + alb * vec3(.1, .22, .25) * fill * .5 * (1. - built * .6);
  c += built * ((vec3(1., .8, .52) * lights * .45) + vec3(.7, .9, 1.) * win * .25);
  // the construction edge: an exposed lattice with welding lights
  vec2 lat2 = fract(uv * 2.);
  float lattice = max(step(.86, lat2.x), step(.86, lat2.y));
  vec3 edgeC = vec3(.05, .06, .07) * (diff * 2. + .02) + vec3(.4, .5, .55) * lattice * (diff * 1.2 + .03);
  edgeC += vec3(.55, .95, 1.) * pow(vnoise(q * 420.), 12.) * 3. * (1. - term * .5);
  c = mix(c, edgeC, edgeBand * .85);
  float fres = pow(1. - max(dot(n, -rd), 0.), 4.);
  c += vec3(.35, .62, .85) * fres * term * .3;
  c = mix(c, vec3(.02, .045, .07), .1);                        // a little distance haze
  return c;
}
vec3 render(vec2 px) {
  float f = uRes.x * .5 / tan(radians(31.));
  vec3 rd = normalize(vec3((px.x - uRes.x * .5) / f, (uRes.y * .5 - px.y) / f, -1.)), ro = vec3(0);
  vec3 col = nebula(rd);
  vec2 tp = sph(PC, PR, ro, rd);
  float b = dot(PC - ro, rd); vec3 cp = ro + rd * b; float hd = length(cp - PC);
  vec3 cn = normalize(cp - PC); float sunSide = dot(cn, SUN);
  float ah = .075 * PR;
  float outer = exp(-max(hd - PR, 0.) / ah) * step(PR, hd);
  float twil = smoothstep(-.35, .55, sunSide);
  vec3 atmoC = mix(vec3(.02, .09, .08), vec3(.35, .74, 1.), twil) + vec3(.2, .7, .55) * smoothstep(.1, -.3, sunSide) * .25;
  vec2 tm = sph(MC, MR, ro, rd);
  bool hitM = tm.x > 0., hitP = tp.x > 0.;
  if (!hitP && !hitM) col += stars(px) * (1. - min(outer * 2.5, 1.)) * (1. - smoothstep(.0, .8, length(col) * 3.));
  if (hitM && (!hitP || tm.x < tp.x)) {
    vec3 pw = ro + rd * tm.x, n = normalize(pw - MC);
    col = moonSurface(n, rd);
  } else if (hitP) {
    vec3 pw = ro + rd * tp.x, n = normalize(pw - PC);
    col = planetSurface(n, rd);
    float mu = max(dot(n, -rd), 0.), rim = pow(1. - mu, 5.);
    float lit = smoothstep(-.2, .5, dot(n, SUN));
    col += mix(vec3(.01, .05, .045), vec3(.30, .66, 1.), lit) * rim * (.25 + 1.6 * lit);
    col += vec3(.15, .55, .45) * pow(1. - mu, 9.) * (1. - lit) * .25;
  }
  if (!hitP) col += atmoC * outer * (.25 + 1.9 * twil) * .85;
  return col;
}
void main() {
  vec2 base = vec2(uOff.x + gl_FragCoord.x - .5, uOff.y + (uTS - gl_FragCoord.y) - .5);
  vec3 c = vec3(0); float n = 0.;
  for (float j = 0.; j < 4.; j++) { if (j >= uSS) break; for (float i = 0.; i < 4.; i++) { if (i >= uSS) break;
    c += render(base + (vec2(i, j) + .5) / uSS); n++; } }
  c /= n;
  c = c * vec3(.94, 1., 1.04);
  c = 1. - exp(-c * 1.35);
  c = pow(c, vec3(1. / 2.2));
  vec2 uv = (base + .5) / uRes; float vig = 1. - .35 * pow(length((uv - vec2(.55, .45)) * vec2(1., .8)), 2.2);
  c *= vig;
  c += (hash12(base * 1.37) - .5) / 255.;
  o = vec4(c, 1.);
}`;
window.__artRender = async (W, H, ss, TS, moon) => {
  moon = moon || window.__artMoon || { x: .70, y: .085, r: .15, z: 42 };    // screen centre (share of W / H), screen radius (share of W), depth
  TS = TS || 256;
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
  const fpx = W * .5 / Math.tan(31 * Math.PI / 180), mz = moon.z;
  gl.uniform3f(U('MC'), (moon.x * W - W / 2) / fpx * mz, (H / 2 - moon.y * H) / fpx * mz, -mz);
  gl.uniform1f(U('MR'), moon.r * W / fpx * mz);
  const out = document.createElement('canvas'); out.width = W; out.height = H; const g2 = out.getContext('2d');
  const t0 = performance.now();
  for (let ty = 0; ty < H; ty += TS) for (let tx = 0; tx < W; tx += TS) {
    gl.uniform2f(U('uOff'), tx, ty); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.finish();
    g2.drawImage(gc, tx, ty);
    await new Promise(r => setTimeout(r, 0));
  }
  window.__artMs = performance.now() - t0;
  window.__artCanvas = out;
  return out.toDataURL('image/webp', .92);
};
})();
