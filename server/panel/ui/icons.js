'use strict';
// Space World of Dark Age: the panel's pictures drawn as vectors (user 2026-12-09: a look of its own, blue with dark green, sharp,
// "не нейро слоп"; then "футуристический дизайн ... значки тоже деталезировано": detailed icons). The painted .webp pictures of the
// old design (mascot drones, glossy coins and crests, section tiles) are replaced here; panel.js art() asks artIcon(name, cls) first
// and falls back to images/<name>.webp only for names drawn nowhere here.
//  - glyphs: detailed two-tone drawings on a 24 grid, parts coloured by class (b body = lit plate + outline, m mid tone, d dark well,
//    l line, w wide line, f fine line, s solid, k dark seam, h highlight, hs highlight dot, g green light, gl green line, c blue glass,
//    cl blue line, r red light); the sidebar's page icons (navIcon) are inline SVG coloured by theme_icons.css (idle / hover / active),
//    their bodies top-lit by the gradients of one shared hidden <defs> (#sw-icon-defs, added once); the section icons and map
//    markers are standalone pictures with their palette and lit bodies written in
//  - pictures: resources and company crests (40 grid), plates for empty states, the setup wizard and the bot modes (an armoured
//    hexagon bezel with a recessed well, 120 grid): self-contained SVG with their own gradients
//  - the panel's icons (2026-12-10): detailIcon(name) draws every name of panel.js ICONS (and the names bots.js, pilot.js, saves.js
//    and world_editor.js add) for icon(): two-tone in the context's colour with small fixed lights, svg.sw-d (theme_icons.css)
// art() gets an <img> of a data: URL (each picture is its own document, so gradient ids never collide; the browser draws it as a
// vector at the device's pixel size, so it stays sharp at 125 %); artHref(name, px) gives that URL (World Editor map markers, the
// pilot map canvas, the stat tiles through artCssVars). The credits C and the uridium U (user 2026-12-12) are rendered pictures
// instead (kind file, images/res; tools/panel_art/currency): small masters for whole device pixels, one picked per box and screen
// scale. No timers; one observer gives each rendered picture its box once, one listener follows the screen's scale (artFileImg).
const ART_SVGNS = 'http://www.w3.org/2000/svg';
const artR = n => Math.round(n * 100) / 100;
// star / burst polygon points (seal edge, medal)
function artStar(cx, cy, R, r, n, start) {
  const pts = [];
  for (let k = 0; k < n * 2; k++) {
    const a = (start + k * 180 / n) * Math.PI / 180, rad = k % 2 ? r : R;
    pts.push(artR(cx + Math.cos(a) * rad) + ',' + artR(cy + Math.sin(a) * rad));
  }
  return pts.join(' ');
}
// a cog with flat teeth: outer radius ro, root radius ri, n teeth
function artGear(cx, cy, ro, ri, n) {
  const P = (r, a) => artR(cx + Math.cos(a) * r) + ' ' + artR(cy + Math.sin(a) * r), st = 2 * Math.PI / n;
  let d = '';
  for (let i = 0; i < n; i++) {
    const a = i * st - Math.PI / 2;
    d += (i ? 'L' : 'M') + P(ri, a - st * .27) + 'L' + P(ro, a - st * .17) + 'L' + P(ro, a + st * .17) + 'L' + P(ri, a + st * .27);
  }
  return d + 'z';
}

// ================================================================== glyphs (24 grid, two-tone, parts coloured by class)
const SW_GLYPHS = {
  // ---- the sidebar's pages
  play: '<path class="b" d="M8.3 2.6h7.4l5.7 5.7v7.4l-5.7 5.7H8.3l-5.7-5.7V8.3z"/><circle class="d" cx="12" cy="12" r="6.6"/>'
    + '<circle class="f" cx="12" cy="12" r="6.6" stroke-dasharray="2.1 1.35"/><path class="g" d="M9.9 8.2 16.4 12l-6.5 3.8z"/>'
    + '<path class="h" d="M10.5 9.4v5.2"/><path class="f" d="M12 .5v1.4M12 22.1v1.4M.5 12h1.4M22.1 12h1.4"/>',
  // two pilots (concept C): the one in front with a lit visor, the wingman behind
  friend: '<path class="m" d="M11.5 19.7c.5-3.3 2.4-5.3 4.9-5.3s4.4 2 4.9 5.3z"/><path class="l" d="M11.5 19.7c.5-3.3 2.4-5.3 4.9-5.3s4.4 2 4.9 5.3"/>'
    + '<circle class="m" cx="16.4" cy="8.1" r="3.3"/><circle class="l" cx="16.4" cy="8.1" r="3.3"/><path class="c" d="M13.6 7.6h5.6l-.5 1.8h-4.6z"/>'
    + '<path class="d" d="M2.3 21.7c.6-4.3 3.2-6.7 6.8-6.7s6.2 2.4 6.8 6.7z"/><path class="b" d="M2.3 21.7c.6-4.3 3.2-6.7 6.8-6.7s6.2 2.4 6.8 6.7z"/>'
    + '<circle class="d" cx="9.1" cy="9.5" r="4.4"/><circle class="b" cx="9.1" cy="9.5" r="4.4"/>'
    + '<path class="c" d="M5.3 9.1h7.6a.5.5 0 0 1 .5.6 4.3 4.3 0 0 1-8.6 0 .5.5 0 0 1 .5-.6z"/><path class="h" d="M6.4 10.1h2.5"/>'
    + '<path class="gl" d="M9.1 15.2v6.3"/><circle class="g" cx="12.6" cy="18.4" r=".75"/>',
  saves: '<path class="m" d="M4 5.6v12.8c0 1.6 3.6 2.9 8 2.9s8-1.3 8-2.9V5.6z"/><path class="l" d="M4 5.6v12.8c0 1.6 3.6 2.9 8 2.9s8-1.3 8-2.9V5.6"/>'
    + '<path class="l" d="M4 9.9c0 1.6 3.6 2.9 8 2.9s8-1.3 8-2.9M4 14.2c0 1.6 3.6 2.9 8 2.9s8-1.3 8-2.9"/>'
    + '<ellipse class="d" cx="12" cy="5.6" rx="8" ry="2.9"/><ellipse class="b" cx="12" cy="5.6" rx="8" ry="2.9"/><ellipse class="f" cx="12" cy="5.6" rx="4.2" ry="1.3"/>'
    + '<path class="g" d="M15.2 9.7h2.6v1.3h-2.6zM15.2 14h2.6v1.3h-2.6z"/><path class="c" d="M15.2 18.3h2.6v1.3h-2.6z"/>'
    + '<path class="f" d="M6 10.5v1.4M8 11v1.4M6 14.8v1.4M8 15.3v1.4M6 19.1v1.4M8 19.6v1.4"/>',
  settings: '<path class="b" d="M3 4.5h15.3L21 7.2v12.3H5.7L3 16.8z"/><path class="f" d="M7.2 7.4v10.2M12 7.4v10.2M16.8 7.4v10.2"/>'
    + '<path class="gl" d="M7.2 14.7v2.9M12 10.9v6.7M16.8 16.7v.9"/>'
    + '<rect class="s" x="5.2" y="12.1" width="4" height="2.6" rx=".5"/><rect class="s" x="10" y="8.3" width="4" height="2.6" rx=".5"/>'
    + '<rect class="s" x="14.8" y="14.1" width="4" height="2.6" rx=".5"/><path class="k" d="M6 13.4h2.4M10.8 9.6h2.4M15.6 15.4h2.4"/>'
    + '<circle class="g" cx="5.7" cy="6.9" r=".95"/>',
  world: '<path class="l" d="M1.6 13.6a10.4 3.1 -18 0 1 19.8-6.4"/><circle class="d" cx="11.5" cy="12.5" r="6.9"/><circle class="b" cx="11.5" cy="12.5" r="6.9"/>'
    + '<path class="m" d="M11.5 5.6a6.9 6.9 0 0 1 0 13.8 3.6 6.9 0 0 0 0-13.8z"/>'
    + '<path class="f" d="M5.2 10.1c3.7 1.2 8.9 1.2 12.6 0M4.8 14.4c3.9 1.3 9.5 1.3 13.4 0M9.5 6c-1.6 3.9-1.6 9.1 0 13"/>'
    + '<path class="h" d="M7.1 8.9a5.4 5.4 0 0 1 2.7-2.3"/><path class="l" d="M2.6 16.8c1.3 1.7 6.2 1.2 11.6-1.1s9-5.4 8.5-7.6"/>'
    + '<circle class="g" cx="20.2" cy="4.4" r="1.6"/><circle class="hs" cx="4.3" cy="5" r=".7"/>',
  bots: '<path class="l" d="M12 7.4V4.9"/><circle class="g" cx="12" cy="3.8" r="1.2"/><path class="b" d="M3.2 11.1h1.9v4.6H3.2zM18.9 11.1h1.9v4.6h-1.9z"/>'
    + '<path class="b" d="M5.1 9.4a2 2 0 0 1 2-2h9.8a2 2 0 0 1 2 2v7.5l-2.4 2.5H7.5l-2.4-2.5z"/><rect class="d" x="7" y="10.4" width="10" height="4.4" rx="1.3"/>'
    + '<circle class="g" cx="9.8" cy="12.6" r="1.15"/><circle class="g" cx="14.2" cy="12.6" r="1.15"/><path class="f" d="M9.4 17.2h5.2"/><path class="h" d="M7.3 8.7h9.4"/>',
  events: '<path class="b" d="M3.5 6h17v13.6L19 21.1H3.5z"/><path class="m" d="M3.5 6h17v3.7h-17z"/><path class="l" d="M8 3.3v4.6M16 3.3v4.6"/>'
    + '<path class="s" d="m12 11 1.25 2.5 2.75.4-2 1.95.47 2.75L12 17.3l-2.47 1.3.47-2.75-2-1.95 2.75-.4z"/><circle class="g" cx="17.6" cy="12.4" r=".9"/>'
    + '<circle class="c" cx="6.4" cy="18" r=".7"/>',
  calendar: '<path class="b" d="M3.5 6h17v15h-17z"/><path class="m" d="M3.5 6h17v3.7h-17z"/><path class="l" d="M8 3.3v4.6M16 3.3v4.6"/>'
    + '<path class="f" d="M3.5 13.5h17M3.5 17.3h17M7.8 9.7V21M12 9.7V21M16.2 9.7V21"/><rect class="g" x="12.6" y="14.1" width="3" height="2.6"/>'
    + '<rect class="c" x="4.3" y="10.4" width="2.9" height="2.5"/>',
  client: '<path class="b" d="M2.5 4.4h19v12.2h-19z"/><path class="d" d="M4.2 6.1h15.6v8.8H4.2z"/><path class="c" d="m12 7.4 2.2 5.2L12 11.5l-2.2 1.1z"/>'
    + '<path class="f" d="M5.4 7.4h1.7M5.4 7.4v1.3M18.6 13.6h-1.7M18.6 13.6v-1.3"/><path class="l" d="M8.6 21.1h6.8M12 16.6v4.5"/><circle class="g" cx="19.8" cy="15.6" r=".55"/>',
  server: '<path class="b" d="M3 3.4h18v7.2H3zM3 13.4h18v7.2H3z"/><circle class="g" cx="6.2" cy="7" r="1.1"/><circle class="c" cx="9.2" cy="7" r=".85"/>'
    + '<circle class="g" cx="6.2" cy="17" r="1.1"/><circle class="s" cx="9.2" cy="17" r=".85" opacity=".55"/>'
    + '<path class="f" d="M12.6 5.4v3.2M14.6 5.4v3.2M16.6 5.4v3.2M18.6 5.4v3.2M12.6 15.4v3.2M14.6 15.4v3.2M16.6 15.4v3.2M18.6 15.4v3.2"/>'
    + '<path class="l" d="M6.5 10.6v2.8M17.5 10.6v2.8"/>',
  panel: '<path class="b" d="M12 2.3 20.4 7.15v9.7L12 21.7l-8.4-4.85v-9.7z"/><path class="d" d="M12 5.2 17.9 8.6v6.8L12 18.8l-5.9-3.4V8.6z"/>'
    + '<path class="s" d="M10.9 10.7h2.2v5.4h-2.2z"/><circle class="c" cx="12" cy="8.4" r="1.3"/>'
    + '<path class="f" d="M12 .4v1M21.9 6.2l-.9.5M21.9 17.8l-.9-.5M12 23.6v-1M2.1 17.8l.9-.5M2.1 6.2l.9.5"/><circle class="g" cx="12" cy="17.5" r=".6"/>',
  // a cart: a solid basket with slats, the frame, two wheels; a green "+" (goes to the game at once)
  shop: '<path class="l" d="M1.9 4.3h2.7l2 3.4M8.4 15.2l-.9 2.3h12.1"/><path class="b" d="M6.3 7.7h15.1l-2.2 7.5H8.4z"/>'
    + '<path class="m" d="M7.34 11.4h12.97l-1.11 3.8H8.4z"/><path class="f" d="M10.6 7.7l.5 7.5M14.8 7.7v7.5M19 7.7l-.5 7.5"/><path class="l" d="M6.3 7.7h15.1l-2.2 7.5H8.4z"/><path class="h" d="M7.6 8.7h12.6"/>'
    + '<circle class="d" cx="9.5" cy="20" r="1.9"/><circle class="l" cx="9.5" cy="20" r="1.9"/><circle class="d" cx="17.5" cy="20" r="1.9"/>'
    + '<circle class="l" cx="17.5" cy="20" r="1.9"/><circle class="s" cx="9.5" cy="20" r=".55"/><circle class="s" cx="17.5" cy="20" r=".55"/>'
    + '<path class="gl" d="M15.2 2v3.6M13.4 3.8H17"/>',
  hangar: '<path class="b" d="M2.5 21V9.4L12 3.4l9.5 6V21z"/><path class="d" d="M5.8 21v-8.6h12.4V21z"/><path class="l" d="M5.8 21v-8.6h12.4V21"/>'
    + '<path class="gl" d="M6.9 13.5h10.2"/><path class="c" d="m12 14.3 2.2 5.6-2.2-1-2.2 1z"/><path class="f" d="M4.6 9.9h14.8M3.5 21h17"/>'
    + '<circle class="g" cx="12" cy="7.3" r=".95"/>',
  skylab: '<path class="b" d="M10 3v6.3L4.6 18.5A1.7 1.7 0 0 0 6.1 21h11.8a1.7 1.7 0 0 0 1.5-2.5L14 9.3V3z"/><path class="l" d="M8.6 3h6.8"/>'
    + '<path class="g" d="M7 15.2h10l1.9 3.4a.75.75 0 0 1-.66 1.1H5.76a.75.75 0 0 1-.66-1.1z"/><circle class="hs" cx="10.4" cy="17.4" r=".7"/>'
    + '<circle class="hs" cx="13.4" cy="18.3" r=".5"/><circle class="c" cx="12.6" cy="12" r=".7"/><path class="f" d="M10 5.8h2M10 7.6h1.4"/>',
  // a gavel over its block: a banded head, a solid handle, motion ticks
  auction: '<path class="m" d="m14.4 9.1-9.6 9.6a1.6 1.6 0 0 0 2.3 2.3l9.6-9.6z"/><path class="l" d="m14.4 9.1-9.6 9.6a1.6 1.6 0 0 0 2.3 2.3l9.6-9.6"/>'
    + '<path class="b" d="M13.6 2.4 21.2 10l-3 3-7.6-7.6z"/><path class="k" d="m15.7 4.5-3 3M19.1 7.9l-3 3"/><path class="h" d="m14 3.6 5.9 5.9"/>'
    + '<path class="b" d="M12.4 19h8.8v2.6h-8.8z"/><path class="h" d="M13.2 19.8h7.2"/><circle class="g" cx="19.6" cy="20.5" r=".65"/>'
    + '<path class="f" d="M2.8 8.6h2.6M4.1 4.3 5.9 6.1M8.4 2.5l.4 2.5"/>',
  gates: '<circle class="b" cx="12" cy="12" r="9.2"/><circle class="d" cx="12" cy="12" r="5.7"/><circle class="l" cx="12" cy="12" r="5.7"/>'
    + '<path class="s" d="M11.1 1.9h1.8v2.6h-1.8zM11.1 19.5h1.8v2.6h-1.8zM1.9 11.1h2.6v1.8H1.9zM19.5 11.1h2.6v1.8h-2.6z"/>'
    + '<path class="f" d="M5.5 5.5 7 7M18.5 5.5 17 7M5.5 18.5 7 17M18.5 18.5 17 17"/><path class="cl" d="M12 8.6a3.4 3.4 0 1 1-3.3 4.2"/>'
    + '<circle class="g" cx="12" cy="12" r="1.3"/>',
  ddevents: '<path class="b" d="M4 10h16v10.6H4z"/><path class="b" d="M3 7h18v3H3z"/><path class="g" d="M11 7h2v13.6h-2z"/>'
    + '<path class="l" d="M12 7c-1.3-3-4.7-3.5-5.2-1.5S9.8 7 12 7s4.8-.5 4.2-1.5S13.3 4 12 7z"/><circle class="c" cx="16.8" cy="14.8" r=".85"/>'
    + '<path class="f" d="M5.6 13h3.4"/>',
  // autopilot: the ship inside a solid ring turning clockwise, the ring's segment seams, an arrowhead
  pilot: '<path class="b" d="M21.4 12A9.4 9.4 0 1 1 19.2 5.96L17.67 7.24A7.4 7.4 0 1 0 19.4 12z"/><path class="s" d="m20.4 4.9-3.9 3.3 3.8 2.1z"/>'
    + '<path class="k" d="M2.6 12h2M12 19.4v2M12 2.6v2M5.35 5.35l1.4 1.4M5.35 18.65l1.4-1.4M18.65 18.65l-1.4-1.4"/>'
    + '<path class="b" d="m12 6.9 3.6 9.2-3.6-1.8-3.6 1.8z"/><path class="m" d="m12 6.9 3.6 9.2-3.6-1.8z"/><path class="l" d="m12 6.9 3.6 9.2-3.6-1.8-3.6 1.8z"/><circle class="g" cx="12" cy="11.9" r=".95"/>',

  // ---- character editor tabs (Saves)
  ke_pilot: '<path class="b" d="M3.6 21.5c.7-4.3 3.9-6.8 8.4-6.8s7.7 2.5 8.4 6.8z"/><circle class="d" cx="12" cy="9.3" r="5"/><circle class="b" cx="12" cy="9.3" r="5"/>'
    + '<path class="c" d="M7.9 8.7h8.2a.6.6 0 0 1 .6.7 4.7 4.7 0 0 1-9.4 0 .6.6 0 0 1 .6-.7z"/><path class="h" d="M9 9.9h2.6"/>'
    + '<path class="gl" d="M12 14.7v6.7"/><rect class="s" x="5.5" y="17.7" width="2.5" height="1.6" rx=".3"/><path class="f" d="M12 4.3v1.4"/>',
  ke_hangar: '<circle class="f" cx="12" cy="12.6" r="10" stroke-dasharray="1.7 1.5"/>'
    + '<path class="b" d="M12 2.4 17.8 15.4 15.6 18.4H8.4l-2.2-3z"/><path class="m" d="M12 2.4 14.2 7.4 12 16.6 9.8 7.4z"/>'
    + '<path class="c" d="M12 5.2 13.3 9h-2.6z"/><path class="f" d="m6.2 15.4 3.4-1.6M17.8 15.4l-3.4-1.6M12 11.6v4.6"/>'
    + '<path class="b" d="M8.6 18.4h2.4v2.1H8.6zM13 18.4h2.4v2.1H13z"/><path class="g" d="M8.9 20.5h1.8l-.9 1.5zM13.3 20.5h1.8l-.9 1.5z"/>'
    + '<circle class="g" cx="6.9" cy="14.7" r=".6"/><circle class="g" cx="17.1" cy="14.7" r=".6"/>',
  ke_drones: '<path class="f" d="M12 1.8v3.4M12 18.8v3.4"/><path class="b" d="M6.4 9.6 2.6 8.2v7.6l3.8-1.4zM17.6 9.6l3.8-1.4v7.6l-3.8-1.4z"/>'
    + '<path class="g" d="M3.5 11.2h1.4v1.6H3.5zM19.1 11.2h1.4v1.6h-1.4z"/><path class="b" d="M12 5.2 17.6 8.4v7.2L12 18.8l-5.6-3.2V8.4z"/>'
    + '<circle class="d" cx="12" cy="12" r="3.5"/><circle class="c" cx="12" cy="12" r="2.1"/><circle class="hs" cx="11.3" cy="11.3" r=".65"/>',
  ke_pet: '<path class="l" d="M12 6.5V4.4"/><circle class="c" cx="12" cy="3.6" r="1.1"/><path class="b" d="M3.2 10.4h3.3v4.2H3.2zM17.5 10.4h3.3v4.2h-3.3z"/>'
    + '<path class="b" d="M6.5 9.5a3 3 0 0 1 3-3h5a3 3 0 0 1 3 3v6a3 3 0 0 1-3 3h-5a3 3 0 0 1-3-3z"/><rect class="d" x="8.3" y="9.5" width="7.4" height="4" rx="1.7"/>'
    + '<circle class="g" cx="10.4" cy="11.5" r="1"/><circle class="g" cx="13.6" cy="11.5" r="1"/><path class="f" d="M9.6 15.9h4.8"/><path class="h" d="M8.6 7.7h6.8"/>'
    + '<path class="gl" d="M4 16.4h1.7M18.3 16.4H20"/>',
  ke_inventory: '<rect class="b" x="3" y="3" width="8.2" height="8.2" rx="1"/><rect class="b" x="12.8" y="3" width="8.2" height="8.2" rx="1"/>'
    + '<rect class="b" x="3" y="12.8" width="8.2" height="8.2" rx="1"/><rect class="m" x="12.8" y="12.8" width="8.2" height="8.2" rx="1"/>'
    + '<rect class="l" x="12.8" y="12.8" width="8.2" height="8.2" rx="1"/><path class="c" d="m4.6 8.8 4.5-4.5 1 1-4.5 4.5z"/>'
    + '<path class="s" d="m14.6 6 2.3-1.2L19.2 6v2.6l-2.3 1.2-2.3-1.2z"/><path class="k" d="m14.6 6 2.3 1.2L19.2 6M16.9 7.2v2.6"/>'
    + '<circle class="s" cx="5.6" cy="16.9" r="1.1"/><circle class="s" cx="8.6" cy="16.9" r="1.1"/><rect class="g" x="15.3" y="15.3" width="3.2" height="3.2" rx=".4"/>',
  ke_ammunition: '<path class="b" d="M5.4 20.5V9.8L8 4.6l2.6 5.2v10.7z"/><path class="s" d="M5.4 9.8 8 4.6l2.6 5.2z"/><path class="gl" d="M5.4 14.4h5.2"/>'
    + '<path class="l" d="M5.4 17.4 3.6 19.4v1.1h1.8M10.6 17.4l1.8 2v1.1h-1.8"/><rect class="b" x="13.6" y="6.6" width="6.8" height="14" rx="1"/>'
    + '<rect class="s" x="15.4" y="4.5" width="3.2" height="2.1" rx=".4"/><path class="g" d="M15.1 16.9h3.8v2.3h-3.8zM15.1 13.7h3.8V16h-3.8z"/>'
    + '<path class="m" d="M15.1 10.5h3.8v2.3h-3.8z"/>',
  ke_sources: '<path class="m" d="M2.8 19.8 5 13.1l4.3-2.4 4.6 1.4 3.4-1 3.5 3.6 1 5.1z"/><path class="l" d="M2.8 19.8 5 13.1l4.3-2.4 4.6 1.4 3.4-1 3.5 3.6 1 5.1z"/>'
    + '<path class="c" d="M8.4 15.6 10.6 5.8l2.5 9.8z"/><path class="g" d="m13.4 16 2.3-7.9 2.1 7.7z"/><path class="s" d="m5.4 17.4 1.3-4.1 1.5 4.1z"/>'
    + '<path class="h" d="m10.5 6.8-1 6.4"/><path class="f" d="M2.4 21.4h19.2"/>',
  ke_boosters: '<path class="b" d="M12 2.4 20.2 7.2v9.6L12 21.6l-8.2-4.8V7.2z"/><path class="d" d="M12 5.2 17.8 8.6v6.8L12 18.8l-5.8-3.4V8.6z"/>'
    + '<path class="g" d="M13.2 6.1 8.4 13h3.3l-.9 5.2 4.9-7.1h-3.3z"/><path class="f" d="M12 .4v1M12 22.6v1"/>',
  ke_maintenance: '<path class="m" d="' + artGear(16.4, 16.4, 5.4, 4.1, 8) + '"/><path class="l" d="' + artGear(16.4, 16.4, 5.4, 4.1, 8) + '"/>'
    + '<circle class="d" cx="16.4" cy="16.4" r="1.7"/>'
    + '<path class="b" d="M14.5 3a4.5 4.5 0 0 0-4.3 5.8L2.8 16.2a1.9 1.9 0 0 0 2.7 2.7l7.4-7.4a4.5 4.5 0 0 0 5.8-4.3l-2.6 2.6-2.4-.6-.6-2.4z"/>'
    + '<path class="f" d="m6.2 13.2 1.2 1.2M7.8 11.6 9 12.8"/><circle class="g" cx="4.15" cy="17.55" r=".7"/>',

  // ---- World Editor sections
  ed_general: '<rect class="b" x="2.8" y="4" width="18.4" height="16" rx="1.6"/><path class="m" d="M2.8 5.6A1.6 1.6 0 0 1 4.4 4h15.2a1.6 1.6 0 0 1 1.6 1.6V8H2.8z"/>'
    + '<circle class="d" cx="8.6" cy="14" r="3.7"/><circle class="l" cx="8.6" cy="14" r="3.7"/><path class="cl" d="M3.7 15.5c2 1.4 7.3.6 9.7-2.4"/>'
    + '<path class="f" d="M14.4 11.4h4.8M14.4 14h4.8M14.4 16.6h3.2"/><circle class="g" cx="18.9" cy="6" r=".85"/>',
  ed_maps: '<path class="b" d="M3 6.4 8.7 4l6.6 2.4L21 4v13.6l-5.7 2.4-6.6-2.4L3 20z"/><path class="m" d="M8.7 4v13.6l6.6 2.4V6.4z"/>'
    + '<path class="gl" d="M5.4 15.4c2.2-1 3.4-4 6.4-4.2s3.6 2.8 6.6-.8" stroke-dasharray="1.6 1.2"/><circle class="c" cx="5.4" cy="15.4" r="1.2"/>'
    + '<path class="s" d="m18.4 9.4 1.3 1.3-1.3 1.3-1.3-1.3z"/>',
  ed_alien_spawns: '<path class="l" d="M7 8.6 3.2 6.2 2.6 10M17 8.6l3.8-2.4.6 3.8M7.4 14.4l-3.6 2.8.4 3M16.6 14.4l3.6 2.8-.4 3"/>'
    + '<path class="d" d="M12 4.2c3.6 0 6 2.8 6 6.6 0 4.2-2.6 7.6-6 9-3.4-1.4-6-4.8-6-9 0-3.8 2.4-6.6 6-6.6z"/>'
    + '<path class="b" d="M12 4.2c3.6 0 6 2.8 6 6.6 0 4.2-2.6 7.6-6 9-3.4-1.4-6-4.8-6-9 0-3.8 2.4-6.6 6-6.6z"/>'
    + '<path class="d" d="M8.8 9.7c2-1.2 4.4-1.2 6.4 0l-.9 2.7H9.7z"/><path class="r" d="M10.4 10.3h3.2l-.45 1.5h-2.3z"/>'
    + '<path class="f" d="M12 13.8v4.4M9.8 14.9l2.2 1.2 2.2-1.2"/><path class="h" d="M8.4 7.4a4.6 4.6 0 0 1 2.6-1.8"/>',
  ed_quests: '<circle class="b" cx="11" cy="13" r="8.3"/><circle class="d" cx="11" cy="13" r="5.1"/><circle class="l" cx="11" cy="13" r="5.1"/>'
    + '<circle class="g" cx="11" cy="13" r="1.8"/><path class="f" d="M11 3.2v2.2M11 20.6v2.2M1.2 13h2.2M18.6 13h2.2"/>'
    + '<path class="w" d="M11.9 12.1 19.8 4.2"/><path class="l" d="M19.8 4.2h2.6M19.8 4.2V1.6M18.4 5.6h2.6M18.4 5.6V3"/>',
  ed_boxes: '<path class="m" d="M12 2.8 20.6 7.4 12 12 3.4 7.4z"/><path class="b" d="M3.4 7.4 12 12v9.4L3.4 16.8z"/>'
    + '<path class="d" d="M20.6 7.4 12 12v9.4l8.6-4.6z"/><path class="l" d="M20.6 7.4 12 12v9.4l8.6-4.6zM12 2.8l8.6 4.6L12 12 3.4 7.4z"/>'
    + '<path class="gl" d="m7.7 5.1 8.6 4.6M7.7 9.7v9.4M16.3 9.7v9.4"/><path class="cl" d="M16.3 5.1 12 7.4"/>',
  ed_economy: '<path class="l" d="M3 21h18"/><path class="b" d="M4.6 21v-5h3v5zM9.6 21v-8h3v8zM14.6 21V10.6h3V21z"/>'
    + '<path class="gl" d="M4 12.2 9 7.8l3.6 2.4 6.2-5.6"/><path class="g" d="m20.6 3.2-.4 3.9-3.4-3.4z"/><circle class="c" cx="19.4" cy="17.6" r="1.1"/>',
  // the sections that showed a game sprite or a PNG before 2026-12-10 (world_editor.js weIcon asks artIcon('ed_' + id) first)
  // weapons: a rocket climbing to the upper right between two laser bolts
  ed_weapons: '<path class="cl" d="M2.6 10.2 8.4 4.4M13.6 21.4l5.8-5.8" style="stroke-width:1.6px"/><path class="h" d="M3.4 9.4l2-2M14.4 20.6l2-2"/>'
    + '<g transform="rotate(45 12 12)"><path class="b" d="M10.2 13.4 7.4 17v2.4l2.8-1.8zM13.8 13.4l2.8 3.6v2.4l-2.8-1.8z"/>'
    + '<path class="b" d="M10.2 6.4c0-2.5.8-4.2 1.8-4.8 1 .6 1.8 2.3 1.8 4.8v11.2h-3.6z"/><path class="m" d="M10.2 6.4c0-2.5.8-4.2 1.8-4.8 1 .6 1.8 2.3 1.8 4.8z"/>'
    + '<path class="k" d="M10.2 6.4h3.6M10.2 15.2h3.6"/><path class="gl" d="M10.8 10.4h2.4"/><path class="h" d="M11 7.4v6.6"/><path class="g" d="M10.6 17.8h2.8L12 21.2z"/></g>',
  // ships and slots: a ship from above (port and starboard lights, the cockpit, engines) over a row of three slots
  ed_ships: '<path class="b" d="M12 2.2 14 6.4l6.8 4.8v2l-6.6-.6-1 2.8h-2.4l-1-2.8-6.6.6v-2L10 6.4z"/><path class="m" d="M12 2.2 14 6.4l-.8 9h-2.4l-.8-9z"/>'
    + '<path class="c" d="M12 4.4l1 2.8h-2z"/><path class="h" d="M11.6 8.4v5"/><circle class="r" cx="4.4" cy="11.9" r=".75"/><circle class="g" cx="19.6" cy="11.9" r=".75"/>'
    + '<path class="cl" d="M11.4 15.8v1.1M12.6 15.8v1.1"/>'
    + '<rect class="d" x="4.6" y="18.3" width="4.2" height="3.2" rx=".4"/><rect class="d" x="9.9" y="18.3" width="4.2" height="3.2" rx=".4"/>'
    + '<rect class="d" x="15.2" y="18.3" width="4.2" height="3.2" rx=".4"/>'
    + '<path class="f" d="M4.6 18.3h4.2v3.2H4.6zM9.9 18.3h4.2v3.2H9.9zM15.2 18.3h4.2v3.2h-4.2z" style="opacity:1"/><rect class="g" x="5.7" y="19.3" width="2" height="1.2" rx=".2"/>'
    + '<rect class="c" x="11" y="19.3" width="2" height="1.2" rx=".2"/>',
  // cooldowns: a stopwatch whose dial is a cooldown sweep: the passed part lit green, the rest dark
  ed_cooldowns: '<path class="b" d="M10.5 1.8h3v2.3h-3z"/><path class="b" d="m17.6 4.9 1.5-1.5 1.8 1.8-1.5 1.5z"/><circle class="b" cx="12" cy="13.3" r="8.4"/>'
    + '<path class="d" d="M12 13.3 17.72 16.6A6.6 6.6 0 1 1 12 6.7z"/><path class="g" d="M12 13.3V6.7a6.6 6.6 0 0 1 5.72 9.9z"/>'
    + '<path class="f" d="M12 6.7v1.3M18.6 13.3h-1.3M12 19.9v-1.3M5.4 13.3h1.3" style="opacity:1"/><path class="h" d="M12 13.3 17.72 16.6"/>'
    + '<circle class="s" cx="12" cy="13.3" r="1.2"/><path class="h" d="M5.8 10a7 7 0 0 1 3-3.4"/>',
  // assembly: the window's recipe: four materials, an arrow, the result in its cell, the build time bar
  ed_assembly: '<rect class="b" x="2.6" y="4.6" width="4" height="4" rx=".5"/><rect class="b" x="7.6" y="4.6" width="4" height="4" rx=".5"/>'
    + '<rect class="b" x="2.6" y="9.6" width="4" height="4" rx=".5"/><rect class="b" x="7.6" y="9.6" width="4" height="4" rx=".5"/>'
    + '<circle class="s" cx="4.6" cy="6.6" r=".9"/><path class="c" d="m9.6 5.6 1 1-1 1-1-1z"/><path class="s" d="M3.7 12.4 4.6 10.7l.9 1.7z"/><circle class="g" cx="9.6" cy="11.6" r=".9"/>'
    + '<path class="gl" d="M12.6 9.1h2.6"/><path class="g" d="m17 9.1-2.2-1.7v3.4z"/>'
    + '<rect class="d" x="16.6" y="5.2" width="5" height="7.8" rx=".6"/><rect class="l" x="16.6" y="5.2" width="5" height="7.8" rx=".6"/>'
    + '<path class="m" d="M19.1 6.6 20.8 8.6 19.1 11.6 17.4 8.6z"/><path class="l" d="M19.1 6.6 20.8 8.6 19.1 11.6 17.4 8.6zM17.4 8.6h3.4" style="stroke-width:.8px"/>'
    + '<rect class="d" x="2.6" y="16.4" width="18.8" height="3.6" rx=".6"/><rect class="g" x="3.6" y="17.4" width="10.6" height="1.6" rx=".3"/>'
    + '<rect class="l" x="2.6" y="16.4" width="18.8" height="3.6" rx=".6" style="stroke-width:.9px"/>',
  // designs: a ship in its new paint (a green stripe along the spine) and the brush that lays it on
  ed_designs: '<path class="b" d="M9.6 2.2 11.4 6.2l6 4.4v2l-5.8-.7-.9 2.7H8.9L8 11.9l-5.8.7v-2l6-4.4z"/><path class="m" d="M9.6 2.2 11.4 6.2 10.7 14.6H8.5L7.8 6.2z"/>'
    + '<path class="g" d="M9.1 7.4h1v6.6h-1z"/><path class="gl" d="M12.2 8.4l4.2 2.9M7 8.4l-4.2 2.9" style="stroke-width:1.1px"/><path class="c" d="M9.6 4.2l.7 2h-1.4z"/>'
    + '<path class="h" d="M3.2 10.8 7.6 7.4"/>'
    + '<g transform="translate(15.8 15.8) rotate(135)"><path class="m" d="M-.95-8.8h1.9v5.6h-1.9z"/><path class="l" d="M-.95-8.8h1.9v5.6h-1.9z" style="stroke-width:.9px"/>'
    + '<path class="b" d="M-1.7-3.3h3.4V0h-3.4z"/><path class="k" d="M-1.7-1.65h3.4"/>'
    + '<path class="g" d="M-1.6 0h3.2c0 2.4-.6 4.3-1.6 5.4-1-1.1-1.6-3-1.6-5.4z"/><path class="k" d="M-1.6 0h3.2c0 2.4-.6 4.3-1.6 5.4-1-1.1-1.6-3-1.6-5.4z"/></g>',
  // upgrades: a green arrow rising from an item's plate, the plate's level pips (two reached, one to go)
  ed_upgrades: '<path class="b" d="M2.8 15h18.4l-1.7 6.2H4.5z"/><path class="h" d="M3.9 15.8h16.2"/>'
    + '<rect class="g" x="5.6" y="17.4" width="3.6" height="2" rx=".3"/><rect class="g" x="10.2" y="17.4" width="3.6" height="2" rx=".3"/>'
    + '<rect class="d" x="14.8" y="17.4" width="3.6" height="2" rx=".3"/><path class="f" d="M14.8 17.4h3.6v2h-3.6z" style="opacity:1"/>'
    + '<path class="k" d="M12 2.2l6.2 6.6h-3.5v4.6H9.3V8.8H5.8z" style="stroke-width:1.5px"/><path class="g" d="M12 2.2l6.2 6.6h-3.5v4.6H9.3V8.8H5.8z"/>'
    + '<path class="hs" d="M12 3.9 8.4 7.8h1.7z" style="opacity:.7"/><path class="f" d="M3.6 6.4l1.6-1M20.4 6.4l-1.6-1M3.6 10l1.8-.4M20.4 10l-1.8-.4" style="opacity:1"/>',
  // reactors: a reactor vessel with a lit core behind its window, coolant rings, side pipes, the base
  ed_reactors: '<path class="l" d="M6.6 9.4H4.8v7.6h1.8M17.4 9.4h1.8v7.6h-1.8"/><path class="b" d="M6.6 7.6c0-2.3 2.4-4.2 5.4-4.2s5.4 1.9 5.4 4.2v11.4H6.6z"/>'
    + '<path class="b" d="M3.8 19h16.4v2.4H3.8z"/><rect class="d" x="9.6" y="8.2" width="4.8" height="9" rx="1.2"/><rect class="g" x="10.6" y="9.2" width="2.8" height="7" rx=".8"/>'
    + '<path class="hs" d="M11.1 10.2h.8v3.2h-.8z"/><path class="k" d="M6.6 11.4h3M14.4 11.4h3M6.6 14.6h3M14.4 14.6h3"/>'
    + '<path class="f" d="M6.6 11.9h3M14.4 11.9h3M6.6 15.1h3M14.4 15.1h3" style="opacity:.9"/>'
    + '<path class="h" d="M8.2 6.2a5 3.2 0 0 1 3-1.8"/><circle class="c" cx="12" cy="5.6" r=".8"/><circle class="g" cx="5.7" cy="20.2" r=".55"/>',

  // ---- bot detail tabs
  bt_personality: '<path class="m" d="M10.4 3.4h10v6.2c0 3.8-2.3 6.6-5 7.6-2.7-1-5-3.8-5-7.6z"/><path class="f" d="M15.2 7.8h2.6M15.4 12.4c.8-.6 1.9-.6 2.7 0"/>'
    + '<path class="d" d="M3.6 6.6h10v6.2c0 3.8-2.3 6.6-5 7.6-2.7-1-5-3.8-5-7.6z"/><path class="b" d="M3.6 6.6h10v6.2c0 3.8-2.3 6.6-5 7.6-2.7-1-5-3.8-5-7.6z"/>'
    + '<path class="g" d="M5.5 10.1h2.5v1.3H5.5zM9.2 10.1h2.5v1.3H9.2z"/><path class="l" d="M6.3 14.9c1.4 1.1 3.2 1.1 4.6 0"/><path class="h" d="M4.8 7.8h7.6"/>',
  bt_memory: '<path class="l" d="M9 3v3M12 3v3M15 3v3M9 18v3M12 18v3M15 18v3M3 9h3M3 12h3M3 15h3M18 9h3M18 12h3M18 15h3"/>'
    + '<rect class="b" x="6" y="6" width="12" height="12" rx="1.4"/><rect class="d" x="8.8" y="8.8" width="6.4" height="6.4" rx=".6"/>'
    + '<rect class="c" x="10.2" y="10.2" width="3.6" height="3.6" rx=".3"/><circle class="g" cx="7.9" cy="7.9" r=".75"/><path class="h" d="M7 6.9h10"/>',
  bt_thought: '<path class="b" d="M7.5 14.5a3 3 0 0 1-1.3-5.6 3.8 3.8 0 0 1 6.2-3.9 3.4 3.4 0 0 1 5.8 1.6 4 4 0 0 1-.4 7.9z"/>'
    + '<circle class="s" cx="9.6" cy="10.9" r="1"/><circle class="g" cx="12.5" cy="10.9" r="1"/><circle class="s" cx="15.4" cy="10.9" r="1"/>'
    + '<circle class="b" cx="6.4" cy="17.7" r="1.5"/><circle class="b" cx="3.8" cy="20.6" r=".95"/><path class="h" d="M8.2 7.6a2.6 2.6 0 0 1 2.4-1.4"/>',
  bt_stats: '<path class="l" d="M3 3v18h18"/><path class="m" d="M6 21v-6h3v6zM10.5 21V11h3v10zM15 21V7.6h3V21z"/><path class="l" d="M6 21v-6h3v6M10.5 21V11h3v10M15 21V7.6h3V21"/>'
    + '<path class="gl" d="m5.8 12.4 4.4-4.2 3.6 1.8 4.8-5.2"/><circle class="g" cx="18.9" cy="4.6" r="1.1"/>',

  // ---- map markers (top-down)
  map_portal: '<circle class="b" cx="12" cy="12" r="9.4"/><circle class="d" cx="12" cy="12" r="6"/><circle class="l" cx="12" cy="12" r="6"/>'
    + '<path class="s" d="M11 1.5h2v3.2h-2zM11 19.3h2v3.2h-2zM1.5 11h3.2v2H1.5zM19.3 11h3.2v2h-3.2z"/>'
    + '<path class="cl" d="M12 8.3a3.7 3.7 0 1 1-3.6 4.5"/><path class="cl" d="M12 15.7a3.7 3.7 0 0 1-3.7-3.7" opacity=".55"/><circle class="hs" cx="12" cy="12" r="1.3"/>',
  map_safe: '<path class="b" d="M12 2.4 19.7 5.5v6.1c0 4.7-3.3 8.3-7.7 10.1-4.4-1.8-7.7-5.4-7.7-10.1V5.5z"/>'
    + '<path class="d" d="M12 5.3 17 7.3v4.3c0 3.3-2.1 5.9-5 7.2-2.9-1.3-5-3.9-5-7.2V7.3z"/><path class="w" d="m9 11.9 2.1 2.1 4-4.1"/><path class="h" d="M5.4 6.3 12 3.6"/>',
  map_in: '<path class="b" d="M12 2.6 21.7 19.9H2.3z"/><path class="d" d="M12 7.2 17.9 17.6H6.1z"/><path class="s" d="M10.95 9.7h2.1l-.35 4.7h-1.4z"/>'
    + '<circle class="s" cx="12" cy="16" r="1.1"/>',
  map_station: '<path class="b" d="M12 2.3 20.4 7.15v9.7L12 21.7l-8.4-4.85v-9.7z"/><path class="l" d="M12 2.3v5.1M12 16.6v5.1M3.6 7.15l4.4 2.5M20.4 7.15 16 9.65M3.6 16.85 8 14.35M20.4 16.85 16 14.35"/>'
    + '<circle class="d" cx="12" cy="12" r="4.6"/><circle class="l" cx="12" cy="12" r="4.6"/><circle class="g" cx="12" cy="12" r="1.7"/>',
  map_quest_giver: '<path class="b" d="M12 2.1 21.9 12 12 21.9 2.1 12z"/><path class="d" d="M12 5.6 18.4 12 12 18.4 5.6 12z"/>'
    + '<path class="s" d="M10.95 7.9h2.1l-.35 5.1h-1.4z"/><circle class="s" cx="12" cy="15.4" r="1.1"/>',
};
// the sidebar's pages (panel.js PAGES): the drawing of each
const SW_NAV_PAGES = ['play', 'friend', 'saves', 'settings', 'world', 'bots', 'events', 'calendar', 'client', 'server', 'panel', 'shop', 'hangar',
  'skylab', 'auction', 'gates', 'ddevents', 'pilot'];
// structure of the glyph parts; the colours come from --g-* (theme_icons.css for inline drawings, SW_PAL for standalone pictures)
const SW_GLYPH_CSS = '*{stroke-linecap:round;stroke-linejoin:round}'
  + '.b{fill:var(--g-tone);fill-opacity:var(--g-ba,.24);stroke:var(--g-line);stroke-width:1.2px}.m{fill:var(--g-tone);fill-opacity:var(--g-ma,.46)}.d{fill:var(--g-dark)}'
  + '.l{fill:none;stroke:var(--g-line);stroke-width:1.2px}.w{fill:none;stroke:var(--g-line);stroke-width:1.8px}'
  + '.f{fill:none;stroke:var(--g-line);stroke-width:.75px;opacity:.78}.s{fill:var(--g-line)}.k{fill:none;stroke:var(--g-dark);stroke-width:.8px}'
  + '.h{fill:none;stroke:var(--g-hl);stroke-width:.75px;opacity:.9}.hs{fill:var(--g-hl)}.g{fill:var(--g-led)}'
  + '.gl{fill:none;stroke:var(--g-led);stroke-width:1.1px}.c{fill:var(--g-glass)}.cl{fill:none;stroke:var(--g-glass);stroke-width:1.1px}.r{fill:var(--g-red)}';
// lit bodies of the inline glyphs (sidebar, page badge): one shared hidden <defs> in the document (#sw-icon-defs, added once) with a
// top-lit gradient per part and state; theme_icons.css picks the set (i idle green steel, h hover, a active / blue)
// [body top, body bottom, mid top, mid bottom]
const SW_LIT = {
  i: ['#4b8a72', '#153728', '#70b096', '#285643'],
  h: ['#5a9f85', '#1b4332', '#86c7ab', '#336b55'],
  a: ['#4682cc', '#153156', '#7ab2f2', '#2a5891'],
};
function swIconDefs() {
  if (!document.body || document.getElementById('sw-icon-defs')) return;
  const g = (id, a, b) => '<linearGradient id="' + id + '" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + a + '"/><stop offset="1" stop-color="'
    + b + '"/></linearGradient>';
  let defs = '';
  for (const [k, [b1, b2, m1, m2]] of Object.entries(SW_LIT)) defs += g('swi-b-' + k, b1, b2) + g('swi-m-' + k, m1, m2);
  // the top light of detailIcon()'s bodies: white fading out over the upper half, laid over a tone of any colour (.sw-d .lt)
  defs += '<linearGradient id="swd-lit" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".34"/>'
    + '<stop offset=".55" stop-color="#fff" stop-opacity="0"/></linearGradient>';
  const s = document.createElementNS(ART_SVGNS, 'svg');
  s.id = 'sw-icon-defs';
  s.setAttribute('aria-hidden', 'true');
  s.setAttribute('focusable', 'false');
  s.setAttribute('width', '0');
  s.setAttribute('height', '0');
  s.style.cssText = 'position:absolute;left:0;top:0;width:0;height:0;overflow:hidden;pointer-events:none';
  s.innerHTML = '<defs>' + defs + '</defs>';
  document.body.append(s);
}
// palettes of the standalone glyph pictures (inline: theme_icons.css has the same "ui" colours on svg.sw-g)
// (body = the top and bottom of the bodies' gradient, mid = the same for mid-tone parts: the pictures get solid, lit bodies)
const SW_PAL = {
  ui: { line: '#aecff2', glass: '#63b1ff', led: '#45d39a', hl: '#f2f8ff', dark: '#071220', red: '#ef6a62', body: ['#3b6da6', '#16304f'], mid: ['#6797cf', '#2b5282'] },
  nav: { line: '#c4e1ff', glass: '#a9d6ff', led: '#8ff0c6', hl: '#ffffff', dark: '#050e1c', red: '#ef6a62', body: ['#3c72b4', '#173357'], mid: ['#6ea2e0', '#2c5a92'] },
  portal: { line: '#9dccff', glass: '#c4e4ff', led: '#6ef0c0', hl: '#ffffff', dark: '#081631', red: '#ef6a62', body: ['#3a7fd0', '#143a6c'], mid: ['#5d9be6', '#245290'] },
  safe: { line: '#9aecc6', glass: '#c8ffe6', led: '#8ff0c6', hl: '#ffffff', dark: '#041b12', red: '#ef6a62', body: ['#2f9a6c', '#0e4630'], mid: ['#45b886', '#1a6a48'] },
  lair: { line: '#ffaaa2', glass: '#ffd2ce', led: '#ffb0a8', hl: '#ffffff', dark: '#260909', red: '#ff6b63', body: ['#b9433e', '#561313'], mid: ['#d45a54', '#7a2020'] },
  station: { line: '#d3deea', glass: '#8fc8ff', led: '#4dd39a', hl: '#ffffff', dark: '#0a131e', red: '#ef6a62', body: ['#6c8099', '#27364a'], mid: ['#8fa3ba', '#44566d'] },
  quest: { line: '#f4d886', glass: '#fff1c2', led: '#fff1c2', hl: '#ffffff', dark: '#211705', red: '#ef6a62', body: ['#a9852f', '#4c370c'], mid: ['#c9a24a', '#6e5219'] },
};

// ================================================================== pictures: materials (gradients written into each picture)
// l = top-to-bottom, h = left-to-right, r cx cy r = radial
const ART_MATS = {
  bz: 'l|0 #2d4d72|.55 #14283d|1 #0b1724',     // bezel steel
  wl: 'r .5 .3 .78|0 #16314d|1 #070f19',         // recessed well
  st: 'l|0 #d6e7f8|.45 #80a2c7|1 #2f4e70',       // light steel
  sd: 'l|0 #5d81a7|1 #1b3049',                   // dark steel
  sx: 'h|0 #2f4e70|.32 #d6e7f8|.62 #6d90b5|1 #1b3049',   // round bar (shackle)
  gl: 'l|0 #e4f3ff|.42 #62acf6|1 #1d4d91',       // blue glass
  gn: 'l|0 #b4f8d9|.5 #34bb83|1 #0e5c40',        // green light
  gk: 'l|0 #6fe2b0|.5 #23a06c|1 #0d553a',        // green badge
  pl: 'r .36 .3 .8|0 #a6f3d6|.32 #2fa98f|.7 #17507f|1 #0a1f3a',   // planet
  gb: 'r .4 .34 .78|0 #3c88d8|1 #0b2647',        // dark blue sphere / screen
};
function artDefs(keys) {
  let s = '<defs>';
  for (const k of keys) {
    const [head, ...stops] = ART_MATS[k].split('|');
    const st = stops.map(x => { const [o, c] = x.split(' '); return '<stop offset="' + o + '" stop-color="' + c + '"/>'; }).join('');
    const a = head.split(' ');
    if (a[0] === 'r') s += '<radialGradient id="' + k + '" cx="' + a[1] + '" cy="' + a[2] + '" r="' + a[3] + '">' + st + '</radialGradient>';
    else s += '<linearGradient id="' + k + '" x1="0" y1="0" x2="' + (a[0] === 'h' ? 1 : 0) + '" y2="' + (a[0] === 'h' ? 0 : 1) + '">' + st + '</linearGradient>';
  }
  return s + '</defs>';
}
const OL = '#06101b';                      // outline of drawn objects

// ================================================================== pictures: resources (concept A's, 40 grid; the credits and the
// uridium are rendered pictures since 2026-12-12, images/res)
function artHonor() {
  return '<defs><linearGradient id="hd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffd8a3"/><stop offset=".5" stop-color="#e3914a"/>'
    + '<stop offset="1" stop-color="#9f501d"/></linearGradient><linearGradient id="hb" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f3b874"/>'
    + '<stop offset="1" stop-color="#b0612a"/></linearGradient></defs>'
    + '<ellipse cx="20" cy="37.6" rx="10.5" ry="1.8" fill="#000" fill-opacity=".38"/>'
    + '<path d="M10.4 1.8h6.3l4.6 13.5-4.5 2.2z" fill="#1c4788" stroke="#0d244c" stroke-width=".7"/><path d="M12.6 1.8h2l5 14.3-1.5.8z" fill="#2fae79"/>'
    + '<path d="M29.6 1.8h-6.3l-4.6 13.5 4.5 2.2z" fill="#2356a3" stroke="#0d244c" stroke-width=".7"/><path d="M27.4 1.8h-2l-5 14.3 1.5.8z" fill="#3bc58e"/>'
    + '<circle cx="20" cy="15.6" r="1.9" fill="none" stroke="#c77a37" stroke-width="1.1"/>'
    + '<polygon points="' + artStar(20, 26.6, 11.7, 9.5, 12, -90) + '" fill="url(#hb)" stroke="#6b3412" stroke-width=".7" stroke-linejoin="round"/>'
    + '<circle cx="20" cy="26.6" r="8.1" fill="url(#hd)" stroke="#7a3d16" stroke-width=".8"/>'
    + '<circle cx="20" cy="26.6" r="6.3" fill="none" stroke="#9a5222" stroke-width=".7" stroke-dasharray="1 .9"/>'
    + '<path d="M14.5 23.7a6.3 6.3 0 0 1 4.3-3.2" fill="none" stroke="#fff0d6" stroke-width=".85" stroke-linecap="round"/>'
    + '<polygon points="' + artStar(20, 27, 4.4, 1.85, 5, -90) + '" fill="#fff3de" stroke="#a5581f" stroke-width=".55" stroke-linejoin="round"/>';
}
function artExperience() {
  const chev = (y, grad, op) => '<path d="M6 ' + (y + 8) + 'L20 ' + y + 'l14 8v4.6l-14-8-14 8z" fill="url(#' + grad + ')" stroke="#0b4a31" stroke-width=".8" stroke-linejoin="round"/>'
    + '<path d="M7.2 ' + artR(y + 8.1) + 'L20 ' + artR(y + .95) + 'l12.8 7.15" fill="none" stroke="#e8fff6" stroke-width=".7" stroke-opacity="' + op + '" stroke-linecap="round"/>';
  return '<defs><linearGradient id="x1" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#b2f7da"/><stop offset="1" stop-color="#22a06c"/></linearGradient>'
    + '<linearGradient id="x2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#78dfb1"/><stop offset="1" stop-color="#18784f"/></linearGradient>'
    + '<linearGradient id="x3" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4fbd8c"/><stop offset="1" stop-color="#0f5a3b"/></linearGradient></defs>'
    + chev(25, 'x3', .35) + chev(18, 'x2', .55) + chev(11, 'x1', .85)
    + '<path d="M20 1.3l1.05 3.25L24.3 5.6l-3.25 1.05L20 9.9l-1.05-3.25L15.7 5.6l3.25-1.05z" fill="#effff8" stroke="#2c9c6e" stroke-width=".5"/>'
    + '<circle cx="13.6" cy="5.8" r=".8" fill="#8ff0c6"/><circle cx="26.4" cy="5.8" r=".8" fill="#8ff0c6"/>';
}
function artLevel() {
  return '<defs><linearGradient id="lv" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2d5f9e"/><stop offset="1" stop-color="#132c4c"/></linearGradient></defs>'
    + '<path d="M20 2.5 34 8v11.5c0 8.4-5.9 14.6-14 18-8.1-3.4-14-9.6-14-18V8z" fill="url(#lv)" stroke="#6cb4ff" stroke-width=".9" stroke-linejoin="round"/>'
    + '<path d="M20 5.6 31.2 10v9.4c0 6.7-4.6 11.8-11.2 14.7-6.6-2.9-11.2-8-11.2-14.7V10z" fill="none" stroke="#3a6ea8" stroke-width=".7"/>'
    + '<path d="M12.5 21.5 20 17l7.5 4.5v3.4L20 20.4l-7.5 4.5zM12.5 27.2 20 22.7l7.5 4.5v3.4L20 26.1l-7.5 4.5z" fill="#cfe6ff" stroke="#1d3f69" stroke-width=".5"/>'
    + '<polygon points="' + artStar(20, 12.2, 3.6, 1.5, 5, -90) + '" fill="#ffffff"/>';
}
// company crests (concept A): EIC star, MMO cross, VRU diamond on a shield in the company's colour
function artCrest(f) {
  const [c1, c2, hi, dk] = { eic: ['#4a92e6', '#163d70', '#a9d4ff', '#0b2446'], mmo: ['#d8564f', '#5c1718', '#ffb8b2', '#3a0c0d'], vru: ['#3fb470', '#12472a', '#aaf1c8', '#08291a'] }[f];
  let mark = '';
  if (f === 'eic') mark = '<polygon points="' + artStar(20, 19.6, 7.2, 2.95, 5, -90) + '" fill="#f4f9ff" stroke="' + dk + '" stroke-width=".6" stroke-linejoin="round"/>'
    + '<path d="M20 12.4v7.2l6.85-2.22" fill="none" stroke="#a9d4ff" stroke-width=".5" stroke-opacity=".9"/>';
  if (f === 'mmo') mark = '<path d="M13.4 12.6 16 10l4 4 4-4 2.6 2.6-4 4 4 4-2.6 2.6-4-4-4 4-2.6-2.6 4-4z" fill="#fff1ef" stroke="' + dk + '" stroke-width=".6" stroke-linejoin="round"/>'
    + '<path d="M16 10.9 20 14.9l4-4" fill="none" stroke="#fff" stroke-width=".5"/>';
  if (f === 'vru') mark = '<path d="M20 10.6 27.4 18 20 25.4 12.6 18z" fill="#effff6" stroke="' + dk + '" stroke-width=".6" stroke-linejoin="round"/>'
    + '<path d="M20 13.8 24.2 18 20 22.2 15.8 18z" fill="' + c1 + '"/><path d="M20 10.6 27.4 18" fill="none" stroke="#fff" stroke-width=".6"/>';
  return '<defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + c1 + '"/><stop offset="1" stop-color="' + c2 + '"/></linearGradient>'
    + '<linearGradient id="r" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="' + hi + '"/><stop offset=".5" stop-color="' + c1 + '"/><stop offset="1" stop-color="' + c2 + '"/></linearGradient></defs>'
    + '<path d="M20 2.4 34.6 8v11.3c0 8.6-6.1 14.9-14.6 18.3C11.5 34.2 5.4 27.9 5.4 19.3V8z" fill="url(#g)" stroke="url(#r)" stroke-width="1.3" stroke-linejoin="round"/>'
    + '<path d="M20 6 31.2 10.3v9.1c0 6.6-4.6 11.6-11.2 14.6-6.6-3-11.2-8-11.2-14.6v-9.1z" fill="' + dk + '" fill-opacity=".35" stroke="' + hi + '" stroke-opacity=".45" stroke-width=".7"/>'
    + '<path d="M8.8 27.6h22.4" stroke="' + hi + '" stroke-opacity=".35" stroke-width=".7"/><path d="M11.4 30.4h17.2" stroke="' + hi + '" stroke-opacity=".22" stroke-width=".7"/>'
    + '<path d="M6.6 8.7 20 3.6l13.4 5.1" fill="none" stroke="#fff" stroke-opacity=".55" stroke-width=".8" stroke-linecap="round"/>'
    + '<circle cx="9.2" cy="11" r=".9" fill="' + hi + '"/><circle cx="30.8" cy="11" r=".9" fill="' + hi + '"/>' + mark;
}
// the support card's mug (sidebar, 30 px)
function artCoffee() {
  return artDefs(['st', 'sd'])
    + '<ellipse cx="19.5" cy="34.6" rx="13.5" ry="2.4" fill="url(#sd)" stroke="' + OL + '" stroke-width=".9"/>'
    + '<path d="M29.6 18.6h2.3a4.6 4.6 0 0 1 0 9.2h-2.3" fill="none" stroke="' + OL + '" stroke-width="3.8"/>'
    + '<path d="M29.6 18.6h2.3a4.6 4.6 0 0 1 0 9.2h-2.3" fill="none" stroke="url(#st)" stroke-width="2"/>'
    + '<path d="M8.5 15.5h22v12.5a6.5 6.5 0 0 1-6.5 6.5H15a6.5 6.5 0 0 1-6.5-6.5z" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<path d="M8.9 23h21.2" stroke="#2c6fc0" stroke-width="2.8"/><circle cx="19.5" cy="23" r="1.1" fill="#4dd39a"/>'
    + '<path d="M10.6 18.4v3M10.6 25.4v2" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".65"/>'
    + '<ellipse cx="19.5" cy="15.5" rx="11" ry="2.6" fill="#3b2415" stroke="' + OL + '" stroke-width=".9"/>'
    + '<ellipse cx="18" cy="15.3" rx="5.5" ry="1.1" fill="#7a4d2b" opacity=".75"/>'
    + '<path d="M15.5 11.4c-1.6-1.6-.2-3.2 0-4.8M21.5 11.4c-1.6-1.6-.2-3.2 0-4.8" fill="none" stroke="#d6e8fa" stroke-width="1.3" stroke-linecap="round" opacity=".85"/>';
}

// ================================================================== pictures: plates (120 grid)
// the armoured hexagon bezel with a lit top-left edge, screws, a strip of status lights and a recessed well with range rings;
// lite: for plates shown small (bot cards, bars): without the fine rings and ticks, which would only blur there
function artFrame(lite) {
  let ticks = '';
  for (let a = 0; a < 360; a += 15) {
    const t = a * Math.PI / 180, r1 = a % 90 ? 41.8 : 40.2, r2 = 43.6;
    ticks += 'M' + artR(60 + Math.sin(t) * r1) + ' ' + artR(60 - Math.cos(t) * r1) + 'L' + artR(60 + Math.sin(t) * r2) + ' ' + artR(60 - Math.cos(t) * r2);
  }
  const screw = (x, y) => '<circle cx="' + x + '" cy="' + y + '" r="2.6" fill="#13253a" stroke="#03080e" stroke-width=".9"/>'
    + '<path d="M' + artR(x - 1.35) + ' ' + artR(y + 1.35) + 'l2.7-2.7" stroke="#6a8fb6" stroke-width=".8"/>';
  // a hexagon, pointed at the sides like the panel's buttons (2026-12-12, user: "в гексагонах")
  return '<path d="M28 4h64l26 56-26 56H28L2 60z" fill="url(#bz)" stroke="#03080e" stroke-width="1.5"/>'
    + '<path d="M2.9 59.6L28.6 4.9h62.8" fill="none" stroke="#8cc0f2" stroke-opacity=".55" stroke-width="1"/>'
    + '<path d="M117.1 60.4L91.4 115.1H28.6" fill="none" stroke="#000" stroke-opacity=".35" stroke-width="1"/>'
    + '<path d="M31.4 10h57.2l23.2 50-23.2 50H31.4L8.2 60z" fill="none" stroke="#050c14" stroke-width="1.1"/>'
    + '<circle cx="60" cy="60" r="46.2" fill="#03080e"/><circle cx="60" cy="60" r="45" fill="url(#wl)"/>'
    + '<path d="M28.2 91.8A45 45 0 0 0 91.8 91.8" fill="none" stroke="#3b6c9e" stroke-opacity=".55" stroke-width="1"/>'
    + (lite ? '' : '<g fill="none"><circle cx="60" cy="60" r="35.5" stroke="#173350" stroke-width=".8"/>'
      + '<circle cx="60" cy="60" r="27" stroke="#1f5e48" stroke-width=".8" stroke-dasharray="2 3"/><path d="' + ticks + '" stroke="#2c4f74" stroke-width=".9"/></g>')
    + '<path d="M98.1 42.3A42 42 0 0 0 77.7 21.9" fill="none" stroke="#5a9bef" stroke-width="' + (lite ? 2.4 : 1.6) + '"/>'
    + screw(24.6, 24.6) + screw(95.4, 24.6) + screw(24.6, 95.4) + screw(95.4, 95.4)
    + '<rect x="50" y="4.4" width="20" height="3.6" rx=".9" fill="#050b12" stroke="#1d3956" stroke-width=".6"/>'
    + '<circle cx="54.6" cy="6.2" r="1.05" fill="#4dd39a"/><circle cx="60" cy="6.2" r="1.05" fill="#4dd39a"/><circle cx="65.4" cy="6.2" r="1.05" fill="#2a4a6a"/>';
}
// a point on the holo-map of the editor plate (bilinear on its four corners)
function artQuad(P, u, v) {
  const [a, b, c, d] = P;
  return [artR(a[0] + (b[0] - a[0]) * u + (d[0] - a[0]) * v + (a[0] - b[0] + c[0] - d[0]) * u * v),
    artR(a[1] + (b[1] - a[1]) * u + (d[1] - a[1]) * v + (a[1] - b[1] + c[1] - d[1]) * u * v)];
}
// robot heads of the bot modes: simple (one visor), normal (ear modules, grille, chest), advanced (a neural halo, a forehead chip)
function artRobot(mode) {
  let s = '';
  if (mode === 'advanced') {                // neural halo behind the head
    const N = [[33, 40], [42, 26], [60, 20], [78, 26], [87, 40], [50, 33], [70, 33]];
    const E = [[0, 1], [1, 2], [2, 3], [3, 4], [1, 5], [5, 2], [2, 6], [6, 3], [5, 6], [0, 5], [6, 4]];
    s += '<path d="' + E.map(([a, b]) => 'M' + N[a][0] + ' ' + N[a][1] + 'L' + N[b][0] + ' ' + N[b][1]).join('') + '" stroke="#5aa2f2" stroke-width="1.1" opacity=".85"/>';
    s += N.map(([x, y], i) => '<circle cx="' + x + '" cy="' + y + '" r="' + (i === 2 ? 3 : 2.2) + '" fill="' + (i % 2 ? '#4dd39a' : '#9fd0ff') + '" stroke="' + OL + '" stroke-width=".8"/>').join('');
  } else {                                  // antenna
    s += '<path d="M60 38v-8" stroke="' + OL + '" stroke-width="3.6"/><path d="M60 38v-8" stroke="url(#st)" stroke-width="1.8"/>'
      + '<circle cx="60" cy="28" r="3.1" fill="url(#gn)" stroke="' + OL + '" stroke-width="1"/>';
  }
  s += '<path d="M34 98c2-9 11-14 26-14s24 5 26 14z" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M50 76h20l2.5 9h-25z" fill="#132539" stroke="' + OL + '" stroke-width="1.1"/>';
  if (mode !== 'simple')                    // chest panel with lights
    s += '<rect x="51" y="88" width="18" height="7" rx="1.2" fill="#0b1826" stroke="' + OL + '" stroke-width=".8"/>'
      + '<circle cx="55" cy="91.5" r="1.4" fill="#4dd39a"/><circle cx="60" cy="91.5" r="1.4" fill="#4dd39a"/><circle cx="65" cy="91.5" r="1.4" fill="#5aa2f2"/>';
  if (mode === 'normal')                    // ear modules
    s += '<rect x="31" y="50" width="8" height="18" rx="2.5" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.2"/>'
      + '<rect x="81" y="50" width="8" height="18" rx="2.5" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.2"/>'
      + '<path d="M35 46v-6M85 46v-6" stroke="' + OL + '" stroke-width="3"/><path d="M35 46v-6M85 46v-6" stroke="url(#st)" stroke-width="1.4"/>'
      + '<circle cx="35" cy="39" r="1.8" fill="#5aa2f2"/><circle cx="85" cy="39" r="1.8" fill="#5aa2f2"/>';
  s += '<rect x="38" y="38" width="44" height="39" rx="' + (mode === 'simple' ? 11 : 8) + '" fill="url(#st)" stroke="' + OL + '" stroke-width="1.4"/>'
    + '<path d="M44 41h32" stroke="#fff" stroke-width="1.1" stroke-linecap="round" opacity=".8"/>';
  if (mode === 'advanced')                  // forehead chip
    s += '<rect x="53" y="42.5" width="14" height="6" rx="1" fill="url(#gb)" stroke="' + OL + '" stroke-width=".9"/>'
      + '<path d="M56 45.5h8" stroke="#9fd0ff" stroke-width=".9"/>';
  s += '<rect x="43" y="' + (mode === 'advanced' ? 51 : 48) + '" width="34" height="16" rx="6" fill="#071321" stroke="' + OL + '" stroke-width="1.1"/>';
  const ey = mode === 'advanced' ? 59 : 56;
  if (mode === 'advanced')                  // a scanning visor bar
    s += '<rect x="47" y="' + (ey - 2.2) + '" width="26" height="4.4" rx="2.2" fill="url(#gl)"/><path d="M49 ' + (ey - 1) + 'h10" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".85"/>';
  else
    s += '<circle cx="52" cy="' + ey + '" r="3.8" fill="url(#gn)"/><circle cx="68" cy="' + ey + '" r="3.8" fill="url(#gn)"/>'
      + '<circle cx="50.8" cy="' + (ey - 1.3) + '" r="1.1" fill="#fff" opacity=".9"/><circle cx="66.8" cy="' + (ey - 1.3) + '" r="1.1" fill="#fff" opacity=".9"/>';
  if (mode === 'simple') s += '<path d="M53 71h14" stroke="#2b4866" stroke-width="1.8" stroke-linecap="round"/>';
  else s += '<path d="M52 70.5v3M55.2 70.5v3M58.4 70.5v3M61.6 70.5v3M64.8 70.5v3M68 70.5v3" stroke="#2b4866" stroke-width="1.4" stroke-linecap="round"/>';
  return s;
}
const ART_PLATES = {
  // the panel's mark: a ringed planet with a green moon
  welcome: [['pl', 'gn'], '<g transform="rotate(-20 60 60)" fill="none"><ellipse cx="60" cy="60" rx="34" ry="10.5" stroke="' + OL + '" stroke-width="5"/>'
    + '<ellipse cx="60" cy="60" rx="34" ry="10.5" stroke="#3f7fcf" stroke-width="3"/></g>'
    + '<circle cx="60" cy="60" r="19.5" fill="url(#pl)" stroke="' + OL + '" stroke-width="1.4"/>'
    + '<path d="M60 40.5a19.5 19.5 0 0 1 0 39 13 19.5 0 0 0 0-39z" fill="#03101e" opacity=".42" transform="rotate(-35 60 60)"/>'
    + '<path d="M43 63.5c6 2.6 17.8 3 30 .4M45.5 54.6c5 1.8 14.6 2 25 .2" fill="none" stroke="#c9fbea" stroke-width=".8" opacity=".3"/>'
    + '<path d="M45.2 54a15.5 15.5 0 0 1 8.6-9.6" fill="none" stroke="#effff8" stroke-width="1.4" stroke-linecap="round" opacity=".85"/>'
    + '<g transform="rotate(-20 60 60)" fill="none"><path d="M26 60a34 10.5 0 0 0 68 0" stroke="' + OL + '" stroke-width="5"/>'
    + '<path d="M26 60a34 10.5 0 0 0 68 0" stroke="#5aa2f2" stroke-width="3"/><path d="M27.6 61.7a32.4 9.2 0 0 0 64.8 0" stroke="#e3f1ff" stroke-width=".8" opacity=".75"/></g>'
    + '<circle cx="89" cy="35" r="5" fill="url(#gn)" stroke="' + OL + '" stroke-width="1.1"/><path d="M86.4 33.6a3 3 0 0 1 2.2-1.8" stroke="#fff" stroke-width=".9" fill="none" opacity=".8"/>'
    + '<g fill="#d6eaff"><circle cx="36" cy="40" r=".9"/><circle cx="84" cy="80" r=".8"/><circle cx="42" cy="84" r=".7"/><circle cx="72" cy="27" r=".6"/></g>'],
  // language: a globe and a speech bubble
  lang: [['gb', 'st'], '<circle cx="50" cy="67" r="20" fill="url(#gb)" stroke="' + OL + '" stroke-width="1.4"/>'
    + '<g fill="none" stroke="#8fc8ff" stroke-width=".9" opacity=".7"><ellipse cx="50" cy="67" rx="8.2" ry="20"/><path d="M30 67h40M32.4 57h35.2M32.4 77h35.2M50 47v40"/></g>'
    + '<path d="M38.5 60c2.4-3 7-3.6 9.6-1.4 2 1.7.6 4.6-2.2 5.2-1.8.4-2.4 2.4-4.4 2.4-2.6 0-4.6-3.6-3-6.2zM53.6 71.6c2-1.6 5.6-1.4 6.8.6 1.2 2-.6 4.8-3.2 5.6-2.2.6-4.4-.4-4.6-2.4-.2-1.4 0-2.8 1-3.8z" fill="#36c48c" opacity=".9"/>'
    + '<path d="M35.6 58.6a16.4 16.4 0 0 1 8.4-8.2" fill="none" stroke="#eaf5ff" stroke-width="1.4" stroke-linecap="round" opacity=".85"/>'
    + '<path d="M68 30h18a4 4 0 0 1 4 4v12a4 4 0 0 1-4 4H77l-6.5 5.5V50H68a4 4 0 0 1-4-4V34a4 4 0 0 1 4-4z" fill="url(#st)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M66.6 32h20.8" stroke="#fff" stroke-width=".9" opacity=".8"/><path d="M69 37h16M69 43h10" stroke="#1b3654" stroke-width="2.4" stroke-linecap="round"/>'
    + '<circle cx="84.5" cy="43" r="1.8" fill="#2fb57e"/>'],
  // the game folder: a folder with the game's files
  folder: [['st', 'sd'], '<path d="M30 41a3 3 0 0 1 3-3h16.5l5 5.4H87a3 3 0 0 1 3 3V80H30z" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M31.8 40.4a1.4 1.4 0 0 1 1.4-1h15.6" fill="none" stroke="#9cc3ea" stroke-width=".8" opacity=".6"/>'
    + '<path d="M38 46h40v18H38z" fill="#bfcfe0" stroke="' + OL + '" stroke-width="1"/><path d="M35 49h44v18H35z" fill="#eef4fa" stroke="' + OL + '" stroke-width="1"/>'
    + '<path d="M39 53.5h20M39 57.5h24M39 61.5h16" stroke="#8aa3bd" stroke-width="1.3" stroke-linecap="round"/><rect x="67" y="51.8" width="9" height="9" rx="1" fill="#2c6fc0"/>'
    + '<path d="m69 59 2.4-3 2.6 3z" fill="#9fd0ff"/>'
    + '<path d="M26.5 56.5h67l-4.6 27.4a3 3 0 0 1-3 2.6H34.1a3 3 0 0 1-3-2.6z" fill="url(#st)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M28.6 58.2h62.8" stroke="#fff" stroke-width="1" opacity=".75"/>'
    + '<rect x="50" y="67" width="20" height="7.5" rx="1.5" fill="#0d2238" stroke="#0a1624" stroke-width=".8"/>'
    + '<circle cx="54.2" cy="70.75" r="1.5" fill="#4dd39a"/><path d="M58 70.75h8.5" stroke="#5aa2f2" stroke-width="1.5" stroke-linecap="round"/>'],
  // the pilot: a helmet with a lit visor
  pilot: [['st', 'sd', 'gl'], '<path d="M30 106c1.6-15 12.6-23 30-23s28.4 8 30 23z" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3" clip-path="url(#wc)"/>'
    + '<path d="M41 93.5h12" stroke="#5aa2f2" stroke-width="2.2" stroke-linecap="round"/><circle cx="76" cy="93.5" r="1.7" fill="#4dd39a"/>'
    + '<path d="M48.5 79h23l-2.4 6.5H50.9z" fill="#132539" stroke="' + OL + '" stroke-width="1.1"/>'
    + '<rect x="34.6" y="55" width="5.6" height="13" rx="1.6" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.1"/>'
    + '<rect x="79.8" y="55" width="5.6" height="13" rx="1.6" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.1"/>'
    + '<path d="M39 58c0-15 9.4-25 21-25s21 10 21 25v9c0 7-4.6 12.6-11.4 13H50.4C43.6 79.6 39 74 39 67z" fill="url(#st)" stroke="' + OL + '" stroke-width="1.4"/>'
    + '<path d="M42.8 50.4c1.4-6 4.6-10.6 9-13" fill="none" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".6"/>'
    + '<path d="M60 33.6v10" stroke="#f2f8ff" stroke-width="1.1" opacity=".5"/>'
    + '<path d="M44 56.5c0-5.4 7.2-8.4 16-8.4s16 3 16 8.4v5.2c0 4.4-3.2 7.4-7.4 7.4H51.4c-4.2 0-7.4-3-7.4-7.4z" fill="url(#gl)" stroke="' + OL + '" stroke-width="1.2"/>'
    + '<path d="M47.6 54.6c3.2-2.4 7.4-3.2 11.6-3.2" fill="none" stroke="#fff" stroke-width="1.6" stroke-linecap="round" opacity=".9"/>'
    + '<path d="M65 64.6h6" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".45"/>'
    + '<circle cx="37.4" cy="59" r="1.25" fill="#4dd39a"/><circle cx="82.6" cy="59" r="1.25" fill="#5aa2f2"/>'
    + '<path d="M53 74.8h14" stroke="#21405f" stroke-width="1.5" stroke-linecap="round"/>'],
  // settings: a console with three sliders and lit levels
  settings: [['st', 'sd'], '<path d="M27 37h60l6 6v38l-5 5H27z" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M28.6 38.5h57.8" stroke="#a9cdf2" stroke-width=".9" opacity=".6"/>'
    + '<rect x="31.5" y="42" width="47" height="40" rx="2" fill="#091521" stroke="#040a11" stroke-width="1"/>'
    + '<rect x="39.8" y="46" width="2.4" height="32" rx="1.2" fill="#02060b"/><rect x="53.8" y="46" width="2.4" height="32" rx="1.2" fill="#02060b"/>'
    + '<rect x="67.8" y="46" width="2.4" height="32" rx="1.2" fill="#02060b"/>'
    + '<rect x="40.2" y="64" width="1.6" height="13.6" rx=".8" fill="#3fcf95"/><rect x="54.2" y="55" width="1.6" height="22.6" rx=".8" fill="#5aa2f2"/>'
    + '<rect x="68.2" y="72" width="1.6" height="5.6" rx=".8" fill="#3fcf95"/>'
    + '<path d="M45 48h2M45 54h2M45 60h2M45 66h2M45 72h2" stroke="#2b4866" stroke-width=".8"/>'
    + '<rect x="35.6" y="58" width="10.8" height="6" rx="1.4" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<rect x="49.6" y="49" width="10.8" height="6" rx="1.4" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<rect x="63.6" y="66" width="10.8" height="6" rx="1.4" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<path d="M37.8 61h6.4M51.8 52h6.4M65.8 69h6.4" stroke="#2b4866" stroke-width="1"/>'
    + '<rect x="81.5" y="44" width="6" height="34" rx="1" fill="#091521" stroke="#040a11" stroke-width=".8"/>'
    + '<circle cx="84.5" cy="49" r="1.5" fill="#4dd39a"/><circle cx="84.5" cy="55" r="1.5" fill="#4dd39a"/><circle cx="84.5" cy="61" r="1.5" fill="#5aa2f2"/>'
    + '<circle cx="84.5" cy="67" r="1.5" fill="#1d3550"/><circle cx="84.5" cy="73" r="1.5" fill="#1d3550"/>'],
  // done: a green seal with a check
  finished: [['gk'], '<polygon points="' + artStar(60, 60, 27.5, 25.2, 30, -90) + '" fill="#15684a" stroke="#06231a" stroke-width="1"/>'
    + '<circle cx="60" cy="60" r="22.5" fill="url(#gk)" stroke="#06231a" stroke-width="1.2"/>'
    + '<circle cx="60" cy="60" r="18.6" fill="none" stroke="#dcfff0" stroke-opacity=".45" stroke-width="1"/>'
    + '<path d="m49.5 60.5 7 7 14.5-15" fill="none" stroke="#06402b" stroke-width="7.6" stroke-linecap="round" stroke-linejoin="round"/>'
    + '<path d="m49.5 60.5 7 7 14.5-15" fill="none" stroke="#fff" stroke-width="4.6" stroke-linecap="round" stroke-linejoin="round"/>'
    + '<path d="M43 51.5a19 19 0 0 1 9.5-9" fill="none" stroke="#fff" stroke-width="1.4" stroke-linecap="round" opacity=".7"/>'],
  // read-only: a padlock with a lit keyhole
  lock: [['st', 'sx'], '<path d="M47 57V46a13 13 0 0 1 26 0v11" fill="none" stroke="' + OL + '" stroke-width="8.8"/>'
    + '<path d="M47 57V46a13 13 0 0 1 26 0v11" fill="none" stroke="url(#sx)" stroke-width="6"/>'
    + '<path d="M45.6 55V46.4a14.4 14.4 0 0 1 6.4-12" fill="none" stroke="#fff" stroke-width=".9" opacity=".55"/>'
    + '<rect x="37" y="55" width="46" height="35" rx="4.5" fill="url(#st)" stroke="' + OL + '" stroke-width="1.4"/>'
    + '<rect x="40.5" y="58.5" width="39" height="28" rx="2.5" fill="none" stroke="#2f4e70" stroke-opacity=".6" stroke-width="1"/>'
    + '<path d="M41 56.8h38" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".8"/>'
    + '<circle cx="60" cy="71" r="7.2" fill="#0b1826" stroke="' + OL + '" stroke-width="1"/>'
    + '<circle cx="60" cy="69.4" r="2.6" fill="#5fb0ff"/><path d="M58.6 70.6h2.8l.9 6.2h-4.6z" fill="#5fb0ff"/>'
    + '<g fill="#2f4e70"><circle cx="43.5" cy="62" r="1.2"/><circle cx="76.5" cy="62" r="1.2"/><circle cx="43.5" cy="83" r="1.2"/><circle cx="76.5" cy="83" r="1.2"/></g>'],
  // a record: a data cartridge with a disc behind its window
  record: [['sd', 'gl'], '<path d="M35 33h42l8 8v46a2 2 0 0 1-2 2H37a2 2 0 0 1-2-2z" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M36.6 35h39.6l7 7" fill="none" stroke="#a9cdf2" stroke-width=".9" opacity=".55"/>'
    + '<rect x="40" y="39" width="30" height="15" rx="1.4" fill="#e9f1f9" stroke="#0a1624" stroke-width=".8"/>'
    + '<path d="M43 43.5h18M43 47.5h24M43 51h12" stroke="#8aa3bd" stroke-width="1.1" stroke-linecap="round"/>'
    + '<circle cx="60" cy="70" r="11.5" fill="' + OL + '"/><circle cx="60" cy="70" r="9.6" fill="url(#gl)"/>'
    + '<circle cx="60" cy="70" r="6.8" fill="none" stroke="#0e3a6e" stroke-opacity=".5"/><circle cx="60" cy="70" r="4.6" fill="none" stroke="#0e3a6e" stroke-opacity=".5"/>'
    + '<circle cx="60" cy="70" r="2.8" fill="' + OL + '"/><circle cx="60" cy="70" r="1" fill="#9fd0ff"/>'
    + '<path d="M53 65a8 8 0 0 1 5-3.6" stroke="#fff" stroke-width="1.2" stroke-linecap="round" opacity=".85" fill="none"/>'
    + '<path d="M41 85.5h3M46 85.5h3M51 85.5h3M56 85.5h3M61 85.5h3M66 85.5h3M71 85.5h3M76 85.5h3" stroke="#9cb8d6" stroke-width="2.4"/>'
    + '<circle cx="77.5" cy="47" r="2.4" fill="' + OL + '"/><circle cx="77.5" cy="47" r="1.6" fill="#4dd39a"/>'],
  // no saves yet: the hologram of a save (the data cylinder of the sidebar) over an empty dock, in targeting brackets
  save: [['st', 'sd', 'gn'], '<path d="M31 37v-8h8M89 37v-8h-8M31 85v8h8M89 85v8h-8" fill="none" stroke="#5aa2f2" stroke-width="1.8"/>'
    + '<path d="M44 82.5 41.5 41h37L76 82.5z" fill="#5aa2f2" opacity=".07"/>'
    + '<path d="M41.5 41v28c0 3.3 8.2 6 18.5 6s18.5-2.7 18.5-6V41" fill="#0c2a4a" fill-opacity=".72"/>'
    + '<g fill="none" stroke="#7cbcff" stroke-width="1.3" stroke-dasharray="3 2.2"><path d="M41.5 41v28c0 3.3 8.2 6 18.5 6s18.5-2.7 18.5-6V41"/>'
    + '<path d="M41.5 50.5c0 3.3 8.2 6 18.5 6s18.5-2.7 18.5-6M41.5 60c0 3.3 8.2 6 18.5 6s18.5-2.7 18.5-6" opacity=".6"/></g>'
    + '<ellipse cx="60" cy="41" rx="18.5" ry="6" fill="#123b66" fill-opacity=".8" stroke="#9fd0ff" stroke-width="1.3"/>'
    + '<ellipse cx="60" cy="41" rx="9.5" ry="2.8" fill="none" stroke="#5aa2f2" stroke-width="1"/>'
    + '<path d="M70.5 53.6h4M70.5 63.1h4" stroke="#4dd39a" stroke-width="1.6" stroke-linecap="round" opacity=".75"/>'
    + '<ellipse cx="60" cy="86" rx="22" ry="6.4" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.2"/>'
    + '<ellipse cx="60" cy="83.6" rx="19.5" ry="4.8" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<ellipse cx="60" cy="83.6" rx="12" ry="2.6" fill="#0b1826" stroke="#5aa2f2" stroke-width="1.2"/>'
    + '<circle cx="78.5" cy="86.4" r="1.4" fill="#4dd39a"/>'
    + '<path d="m84 41.5 1.6 4.9 4.9 1.6-4.9 1.6-1.6 4.9-1.6-4.9-4.9-1.6 4.9-1.6z" fill="url(#gn)" stroke="' + OL + '" stroke-width=".8"/>'],
  // no world of your own yet: a holo planet in targeting brackets, a green spark
  world: [['gn'], '<path d="M31 41v-8h8M89 41v-8h-8M31 79v8h8M89 79v8h-8" fill="none" stroke="#5aa2f2" stroke-width="1.8"/>'
    + '<ellipse cx="60" cy="61" rx="33" ry="10" transform="rotate(-14 60 61)" fill="none" stroke="#2f6fbf" stroke-width="1.2" stroke-dasharray="3 3"/>'
    + '<circle cx="60" cy="60" r="18" fill="#0c2a4a" fill-opacity=".85" stroke="#7cbcff" stroke-width="1.4"/>'
    + '<g fill="none" stroke="#7cbcff" stroke-width=".8" opacity=".55"><ellipse cx="60" cy="60" rx="7.5" ry="18"/><path d="M42 60h36M44.4 51h31.2M44.4 69h31.2"/></g>'
    + '<path d="M47 51.5a14 14 0 0 1 7.5-6.6" fill="none" stroke="#eaf5ff" stroke-width="1.3" stroke-linecap="round" opacity=".85"/>'
    + '<path d="m84 31.5 1.6 4.9 4.9 1.6-4.9 1.6-1.6 4.9-1.6-4.9-4.9-1.6 4.9-1.6z" fill="url(#gn)" stroke="' + OL + '" stroke-width=".8"/>'],
  // no events: an empty calendar
  event: [['st', 'sd', 'gl'], '<rect x="31" y="38" width="58" height="49" rx="3" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M34 38h52a3 3 0 0 1 3 3v8.5H31V41a3 3 0 0 1 3-3z" fill="url(#gl)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M33.5 40.2h53" stroke="#fff" stroke-width=".9" opacity=".6"/>'
    + '<rect x="42" y="32" width="4.4" height="11" rx="2.2" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + '<rect x="73.6" y="32" width="4.4" height="11" rx="2.2" fill="url(#st)" stroke="' + OL + '" stroke-width="1"/>'
    + [0, 1, 2].map(j => [0, 1, 2, 3].map(i => (i === 2 && j === 1) ? '' : '<rect x="' + (35.5 + i * 12.5) + '" y="' + (53.5 + j * 10.6) + '" width="10" height="8" rx="1" fill="#0a1624"/>').join('')).join('')
    + '<rect x="60.5" y="64.1" width="10" height="8" rx="1" fill="none" stroke="#3fcf95" stroke-width="1.1" stroke-dasharray="1.8 1.4"/>'],
  // no connection: a plug pulled from its socket
  unplug: [['st', 'sd'], '<g transform="rotate(-35 60 60)"><g clip-path="url(#wc)"><path d="M10 60h22M86 60h26" stroke="' + OL + '" stroke-width="7.4"/>'
    + '<path d="M10 60h22M86 60h26" stroke="url(#sd)" stroke-width="5"/></g>'
    + '<rect x="30" y="51" width="17" height="18" rx="2.4" fill="url(#st)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M34 53.5v13M37.5 53.5v13" stroke="#4a6d92" stroke-width="1"/><path d="M31.6 52.6h13.8" stroke="#fff" stroke-width=".9" opacity=".7"/>'
    + '<rect x="47" y="54.2" width="8" height="3.1" rx=".6" fill="#d9e8f6" stroke="' + OL + '" stroke-width=".8"/>'
    + '<rect x="47" y="62.7" width="8" height="3.1" rx=".6" fill="#d9e8f6" stroke="' + OL + '" stroke-width=".8"/>'
    + '<rect x="66" y="50" width="20" height="20" rx="2.4" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<rect x="66.6" y="54.2" width="5.4" height="3.1" fill="#02060b"/><rect x="66.6" y="62.7" width="5.4" height="3.1" fill="#02060b"/>'
    + '<circle cx="80.5" cy="55" r="1.6" fill="#ef6a62"/><path d="M67.6 51.6h16.8" stroke="#a9cdf2" stroke-width=".8" opacity=".5"/>'
    + '<path d="m58.4 52.6 2.4 3.4-2.2.7 2.8 3.9M61.6 63.2l1.4 2.3-1.6.6 1.8 2.6" fill="none" stroke="#ff8c84" stroke-width="1.15" stroke-linejoin="round" stroke-linecap="round"/></g>'],
  // the World Editor: a stylus drawing on a holo-map
  editor: [['st', 'sd', 'gn'], (() => {
    const P = [[26, 74], [62, 59], [96, 73], [60, 90]];
    let grid = '';
    for (const t of [.25, .5, .75]) {
      const a = artQuad(P, t, 0), b = artQuad(P, t, 1), c = artQuad(P, 0, t), d = artQuad(P, 1, t);
      grid += 'M' + a.join(' ') + 'L' + b.join(' ') + 'M' + c.join(' ') + 'L' + d.join(' ');
    }
    const route = [[.12, .7], [.3, .45], [.5, .55], [.72, .3]].map(([u, v]) => artQuad(P, u, v));
    const T = artQuad(P, .56, .5), pl = artQuad(P, .78, .72);
    return '<path d="M26 74 62 59 96 73 60 90z" fill="#0d2f52" fill-opacity=".92" stroke="#6cb4ff" stroke-width="1.2" stroke-linejoin="round"/>'
      + '<path d="' + grid + '" stroke="#3a7fcc" stroke-width=".7" opacity=".8"/><path d="M60 90 96 73" stroke="#a9d4ff" stroke-width="1.2"/>'
      + '<path d="M' + route.map(p => p.join(' ')).join('L') + '" fill="none" stroke="#4dd39a" stroke-width="1.3" stroke-dasharray="2.4 1.8"/>'
      + '<circle cx="' + route[0][0] + '" cy="' + route[0][1] + '" r="2.1" fill="#4dd39a" stroke="' + OL + '" stroke-width=".7"/>'
      + '<path d="M' + route[3][0] + ' ' + (route[3][1] - 2.6) + 'l2.2 2.6-2.2 2.6-2.2-2.6z" fill="#e8f3ff" stroke="' + OL + '" stroke-width=".7"/>'
      + '<ellipse cx="' + pl[0] + '" cy="' + pl[1] + '" rx="3.6" ry="3.4" fill="#5aa2f2" stroke="' + OL + '" stroke-width=".8"/>'
      + '<ellipse cx="' + T[0] + '" cy="' + T[1] + '" rx="4.6" ry="1.8" fill="none" stroke="#8ff0c6" stroke-width="1"/>'
      + '<g transform="translate(' + T[0] + ' ' + T[1] + ') rotate(32)">'
      + '<path d="M-3.4-7.5 0 0l3.4-7.5z" fill="#0b1826" stroke="' + OL + '" stroke-width=".9" stroke-linejoin="round"/><circle cx="0" cy="-1.2" r="1.15" fill="#8ff0c6"/>'
      + '<rect x="-4.2" y="-42" width="8.4" height="35" rx="2" fill="url(#st)" stroke="' + OL + '" stroke-width="1.2"/>'
      + '<rect x="-4.2" y="-18" width="8.4" height="8.5" fill="url(#sd)" stroke="' + OL + '" stroke-width="1"/>'
      + '<path d="M-4.2-15.2h8.4M-4.2-12.4h8.4" stroke="#0b1826" stroke-width=".8"/>'
      + '<rect x="-4.2" y="-47" width="8.4" height="5.6" rx="1.6" fill="url(#sd)" stroke="' + OL + '" stroke-width="1"/>'
      + '<circle cx="0" cy="-44.2" r="1.2" fill="#4dd39a"/><path d="M-2.2-39.5v18" stroke="#fff" stroke-width=".9" stroke-linecap="round" opacity=".7"/></g>';
  })()],
  // bot modes
  mode_simple: [['st', 'sd', 'gn'], artRobot('simple')],
  mode_normal: [['st', 'sd', 'gn'], artRobot('normal')],
  mode_advanced: [['st', 'sd', 'gl', 'gb'], artRobot('advanced')],
  // the language model: a processor with a neural net on its die
  llm: [['sd', 'gb'], (() => {
    let pins = '';
    for (let i = 0; i < 6; i++) {
      const q = artR(44.5 + i * 6.2);
      pins += 'M' + q + ' 31V38M' + q + ' 82V89M31 ' + q + 'H38M82 ' + q + 'H89';
    }
    const N = [[52.5, 54], [60, 50.5], [67.5, 54.5], [54, 63], [66, 63.5], [60, 69]];
    const E = [[0, 1], [1, 2], [0, 3], [1, 3], [1, 4], [2, 4], [3, 5], [4, 5], [3, 4]];
    return '<path d="' + pins + '" stroke="' + OL + '" stroke-width="3.8"/><path d="' + pins + '" stroke="#9cb8d6" stroke-width="2.2"/>'
      + '<rect x="38" y="38" width="44" height="44" rx="3" fill="url(#sd)" stroke="' + OL + '" stroke-width="1.4"/>'
      + '<path d="M40.5 39.8h39" stroke="#fff" stroke-width=".9" opacity=".55"/>'
      + '<rect x="41.5" y="41.5" width="37" height="37" rx="2" fill="#0e1c2c" stroke="#2f4e70" stroke-width=".8"/>'
      + '<rect x="47" y="45" width="26" height="29" rx="1.5" fill="url(#gb)" stroke="' + OL + '" stroke-width="1"/>'
      + '<path d="' + E.map(([a, b]) => 'M' + N[a][0] + ' ' + N[a][1] + 'L' + N[b][0] + ' ' + N[b][1]).join('') + '" stroke="#9fd0ff" stroke-width=".9" opacity=".8"/>'
      + N.map(([x, y], i) => '<circle cx="' + x + '" cy="' + y + '" r="' + (i === 1 ? 2.2 : 1.7) + '" fill="' + (i % 2 ? '#4dd39a' : '#e4f3ff') + '"/>').join('')
      + '<path d="M43.5 43.5h4.5l-4.5 4.5z" fill="#4dd39a"/>';
  })()],
  // bot login: an ID card and a key
  login: [['st', 'sd'], '<g transform="rotate(-10 56 58)"><rect x="30" y="40" width="52" height="35" rx="3.5" fill="url(#st)" stroke="' + OL + '" stroke-width="1.3"/>'
    + '<path d="M32.4 42.2h47.2" stroke="#fff" stroke-width="1" stroke-linecap="round" opacity=".8"/>'
    + '<rect x="35" y="46" width="14" height="17" rx="1.4" fill="#0b1826"/><circle cx="42" cy="52.4" r="3.4" fill="#5aa2f2"/>'
    + '<path d="M36.6 63c.8-3.6 2.8-5.4 5.4-5.4s4.6 1.8 5.4 5.4z" fill="#5aa2f2"/>'
    + '<path d="M53 49h21M53 54h15M53 59h18" stroke="#2f4e70" stroke-width="1.8" stroke-linecap="round"/>'
    + '<rect x="35" y="66" width="9" height="5.6" rx="1" fill="#3fcf95" stroke="#0b5236" stroke-width=".7"/><path d="M38 66v5.6M41 66v5.6" stroke="#0b5236" stroke-width=".6"/>'
    + '<path d="M49 68.8h28" stroke="#1d3a5a" stroke-width="2.6"/></g>'
    + '<g transform="translate(69 73) rotate(36)"><circle r="8" fill="url(#st)" stroke="' + OL + '" stroke-width="1.3"/><circle r="3" fill="#0b1826"/>'
    + '<path d="M-5.6-2.6a6 6 0 0 1 3.4-3.6" fill="none" stroke="#fff" stroke-width=".9" stroke-linecap="round" opacity=".75"/>'
    + '<rect x="7" y="-2.2" width="19" height="4.4" rx="1" fill="url(#st)" stroke="' + OL + '" stroke-width="1.2"/>'
    + '<path d="M18 2.2v4h3V3.9h2.4v3.4H26V2.2" fill="url(#sd)" stroke="' + OL + '" stroke-width="1"/>'
    + '<circle cx="0" cy="5.6" r="1.1" fill="#4dd39a"/></g>'],
};

// ================================================================== the registry: art() names -> drawings
// kind: glyph (24 grid, palette), pic (40 grid), plate (120 grid, in the bezel), file (a picture rendered for the panel, images/res:
// the credits C and the uridium U, user 2026-12-12; tools/panel_art/currency renders them)
const ART_MAP = {
  source_credits: { kind: 'file', src: 'images/res/credits.png', small: 'images/res/small/credits_' },
  source_uridium: { kind: 'file', src: 'images/res/uridium.png', small: 'images/res/small/uridium_' },
  source_honor: { kind: 'pic', draw: artHonor },
  source_experience: { kind: 'pic', draw: artExperience }, source_level: { kind: 'pic', draw: artLevel },
  // the companies' planets (user 2026-12-13: "поменяй на планеты под стиль марса земли и венеры"): MMO Mars, EIC Earth, VRU Venus,
  // rendered pictures (tools/panel_art/planets); artCrest's shields are no longer shown
  company_mmo: { kind: 'file', src: 'images/res/company_mmo.png', small: 'images/res/small/company_mmo_' },
  company_eic: { kind: 'file', src: 'images/res/company_eic.png', small: 'images/res/small/company_eic_' },
  company_vru: { kind: 'file', src: 'images/res/company_vru.png', small: 'images/res/small/company_vru_' },
  drone_coffee: { kind: 'pic', draw: artCoffee },
  drone_welcome: { kind: 'plate', plate: 'welcome' }, drone_lang: { kind: 'plate', plate: 'lang' }, drone_folder: { kind: 'plate', plate: 'folder' },
  drone_pilot: { kind: 'plate', plate: 'pilot' }, drone_settings: { kind: 'plate', plate: 'settings' }, drone_finished: { kind: 'plate', plate: 'finished' },
  drone_editor: { kind: 'plate', plate: 'editor' }, drone_lock: { kind: 'plate', plate: 'lock' }, drone_record: { kind: 'plate', plate: 'record' },
  empty_save: { kind: 'plate', plate: 'save' }, empty_world: { kind: 'plate', plate: 'world' }, empty_event: { kind: 'plate', plate: 'event' },
  no_connection: { kind: 'plate', plate: 'unplug' },
  bot_mode_simple: { kind: 'plate', plate: 'mode_simple' }, bot_mode_normal: { kind: 'plate', plate: 'mode_normal' },
  bot_mode_advanced: { kind: 'plate', plate: 'mode_advanced' }, bot_llm: { kind: 'plate', plate: 'llm' }, bot_login: { kind: 'plate', plate: 'login' },
  ed_shop: { kind: 'glyph', g: 'shop' }, ed_auction: { kind: 'glyph', g: 'auction' }, ed_gates: { kind: 'glyph', g: 'gates' }, ed_events: { kind: 'glyph', g: 'events' },
  map_portal: { kind: 'glyph', g: 'map_portal', pal: 'portal' }, map_safe: { kind: 'glyph', g: 'map_safe', pal: 'safe' },
  map_in: { kind: 'glyph', g: 'map_in', pal: 'lair' }, map_station: { kind: 'glyph', g: 'map_station', pal: 'station' },
  map_quest_giver: { kind: 'glyph', g: 'map_quest_giver', pal: 'quest' },
};
for (const k of Object.keys(SW_GLYPHS)) if (/^(ke|ed|bt)_/.test(k)) ART_MAP[k] = { kind: 'glyph', g: k };
for (const p of SW_NAV_PAGES) ART_MAP['nav_' + p] = { kind: 'glyph', g: p, pal: 'nav' };     // the page icons as pictures (blue-lit), e.g. for a page badge

// the standalone SVG document of a name (no CSS outside it applies inside a data: image: colours written in)
function artSvg(name, px, lite) {
  const m = ART_MAP[name];
  if (!m || m.kind === 'file') return null;
  const vb = m.kind === 'glyph' ? 24 : m.kind === 'plate' ? 120 : 40, sz = px || vb;
  let body;
  if (m.kind === 'glyph') {             // the glyph's structure, its palette, and lit (gradient) bodies in place of the inline tone
    const p = SW_PAL[m.pal || 'ui'], grad = (id, [a, b]) => '<linearGradient id="' + id + '" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + a
      + '"/><stop offset="1" stop-color="' + b + '"/></linearGradient>';
    body = '<defs>' + grad('gb', p.body) + grad('gm', p.mid) + '</defs><style>svg{--g-line:' + p.line + ';--g-glass:' + p.glass + ';--g-led:' + p.led
      + ';--g-hl:' + p.hl + ';--g-dark:' + p.dark + ';--g-red:' + p.red + '}' + SW_GLYPH_CSS + '.b{fill:url(#gb);fill-opacity:1}.m{fill:url(#gm);fill-opacity:1}</style>'
      + SW_GLYPHS[m.g];
  } else if (m.kind === 'plate') {
    const [mats, obj] = ART_PLATES[m.plate];
    body = artDefs(['bz', 'wl'].concat(mats)).replace('</defs>', '<clipPath id="wc"><circle cx="60" cy="60" r="44.6"/></clipPath></defs>')
      + artFrame(lite) + obj;
  } else body = m.draw();
  return '<svg xmlns="' + ART_SVGNS + '" viewBox="0 0 ' + vb + ' ' + vb + '" width="' + sz + '" height="' + sz + '" fill="none">' + body + '</svg>';
}
const ART_HREF = new Map();
// the drawing as a data: URL (cached: the World Editor's map asks for its markers on every redraw)
function artHref(name, px, lite) {
  if (ART_MAP[name] && ART_MAP[name].kind === 'file') return ART_MAP[name].src;     // a rendered picture: its 256 px file
  const key = name + '|' + (px || '') + (lite ? '|lite' : '');
  let u = ART_HREF.get(key);
  if (u === undefined) {
    const svg = artSvg(name, px, lite);
    u = svg ? 'data:image/svg+xml,' + encodeURIComponent(svg) : null;
    ART_HREF.set(key, u);
  }
  return u;
}
// the rendered pictures (kind file): besides the 256 px picture, small masters rendered for whole device pixels at these sizes (the
// stroke, rims and bands land on pixels, so the 16-40 px icons stay crisp at 100 / 125 / 150 / 200 %)
const ART_RES_PX = [20, 24, 25, 28, 30, 33, 36, 38, 39, 43, 45, 48, 50, 51, 57, 60, 64, 72];
const ART_FILE_BOX = new Map();                  // class list -> the box (CSS px) its last picture got
const ART_FILE_OF = new WeakMap();               // picture -> [its resource, its class list, its box once laid out]
let ART_FILE_RO = null;
// the file for a box of px CSS pixels: the first master at least box x the screen's scale (half a pixel spared), past them the 256 px
// picture; chosen here and not by srcset, whose selection prefers a bigger master the browser already holds (a blur at 16-26 px)
function artFilePick(m, px) {
  const d = px * (window.devicePixelRatio || 1), w = ART_RES_PX.find(n => n >= d - .5);
  return w ? m.small + w + '.png' : m.src;
}
// an <img> of a rendered picture: it starts with the master for the box its class list got last time (40 px the first time) and,
// once laid out, takes the one for its own box (one look per picture, then unobserved), so the panel's re-renders keep their master
function artFileImg(m, cls) {
  const img = document.createElement('img'), key = cls || 'art';
  img.className = 'sw-art sw-file ' + key;
  img.alt = '';
  img.draggable = false;
  img.src = artFilePick(m, ART_FILE_BOX.get(key) || 40);
  ART_FILE_OF.set(img, [m, key, 0]);
  if (typeof ResizeObserver !== 'function') return img;
  if (!ART_FILE_RO) {
    ART_FILE_RO = new ResizeObserver(list => {
      for (const x of list) {
        const t = x.target, f = ART_FILE_OF.get(t), b = x.contentBoxSize && x.contentBoxSize[0];
        const px = Math.round(b ? b.inlineSize : x.contentRect.width);
        if (!px || !f) continue;                     // not laid out yet (a hidden page): its first layout comes back here
        ART_FILE_RO.unobserve(t);
        f[2] = px;
        ART_FILE_BOX.set(f[1], px);
        const u = artFilePick(f[0], px);
        if (t.getAttribute('src') !== u) t.src = u;
      }
    });
    artFileScale();
  }
  ART_FILE_RO.observe(img);
  return img;
}
// the screen's scale changed (another monitor, the panel zoomed): every laid-out picture takes the master for its box again (the stat
// tiles' image-set follows by itself)
function artFileScale() {
  matchMedia('(resolution: ' + (window.devicePixelRatio || 1) + 'dppx)').addEventListener('change', () => {
    for (const t of document.querySelectorAll('img.sw-file')) {
      const f = ART_FILE_OF.get(t), u = f && f[2] && artFilePick(f[0], f[2]);
      if (u && t.getAttribute('src') !== u) t.src = u;
    }
    artFileScale();
  }, { once: true });
}
// the picture for art(): an <img> with the caller's classes (they size it, as they sized the old painted pictures), or null
const ART_SMALL = /(^|\s)(bt-card-art|bt-bar-art|we-draft-art)(\s|$)/;      // plates drawn at 40-60 px
function artIcon(name, cls) {
  const m = ART_MAP[name];
  if (m && m.kind === 'file') return artFileImg(m, cls);
  const u = m && artHref(name, 0, m.kind === 'plate' && ART_SMALL.test(cls || ''));
  if (!u) return null;
  const img = document.createElement('img');
  img.className = 'sw-art sw-' + m.kind + ' ' + (cls || 'art');
  img.src = u;
  img.alt = '';
  img.draggable = false;
  return img;
}
// the sidebar's page icon (panel.js buildNav): an inline drawing in its socket, coloured by theme_icons.css (idle, hover, active); null for
// pages without a drawing (panel.js then uses its line icon)
function navIcon(page) {
  if (!SW_NAV_PAGES.includes(page)) return null;
  swIconDefs();
  const s = document.createElementNS(ART_SVGNS, 'svg');
  s.setAttribute('viewBox', '1 1 22 22');           // the 24 grid without its empty margin: 1 unit = 1 px in the 22 px of the socket
  s.setAttribute('aria-hidden', 'true');
  s.setAttribute('focusable', 'false');
  s.setAttribute('class', 'sw-g sw-ni');
  s.setAttribute('data-page', page);
  s.innerHTML = SW_GLYPHS[page];
  return s;
}

// ================================================================== the panel's icons: detailIcon() for panel.js icon() (2026-12-10)
// icon(name) asks detailIcon(name) first: a detailed two-tone drawing on the 24 grid in its context's colour (the body is
// currentColor: an outline over a tone, top-lit by the shared gradient #swd-lit), with small fixed accents (a lit edge, a green /
// blue / red light in a dark seat) that still read on the blue, green and red keys; simple glyphs (x, check, plus, minus, the
// chevron, the arrows, more) stay single crisp strokes, the arrows with solid heads. Parts by class (theme_icons.css, svg.sw-d):
//   o outline, w wide line, n thin line, t tone (+ lt its top light), u strong tone (a lit facet, a band), s solid, sh shade (the
//   lower facet of a solid), e lit edge, hl lit tip, k dark seam, d dark well, g / bl / rl green / blue / red light (bls, rf: the
//   same as shapes), gl / bv green / blue line, hs white point, fi filled only when the context fills the icon (the favourite
//   stars: .hg-star.on svg { fill: currentColor })
const swdP = (c, d, x) => '<path class="' + c + '" d="' + d + '"' + (x || '') + '/>';
const swdB = d => swdP('t', d) + swdP('lt', d) + swdP('o', d);                    // a body: tone, top light, outline
const swdC = (c, x, y, r) => '<circle class="' + c + '" cx="' + x + '" cy="' + y + '" r="' + r + '"/>';
const swdBC = (x, y, r) => swdC('t', x, y, r) + swdC('lt', x, y, r) + swdC('o', x, y, r);
const swdR = (c, x, y, w, h, rx) => '<rect class="' + c + '" x="' + x + '" y="' + y + '" width="' + w + '" height="' + h + '"' + (rx ? ' rx="' + rx + '"' : '') + '/>';
const swdBR = (x, y, w, h, rx) => swdR('t', x, y, w, h, rx) + swdR('lt', x, y, w, h, rx) + swdR('o', x, y, w, h, rx);
const swdE = (c, x, y, rx, ry) => '<ellipse class="' + c + '" cx="' + x + '" cy="' + y + '" rx="' + rx + '" ry="' + ry + '"/>';
// a four-point spark
const swdSpark = (x, y, s) => { const q = s * .26; return 'M' + artR(x) + ' ' + artR(y - s) + 'L' + artR(x + q) + ' ' + artR(y - q) + 'L' + artR(x + s) + ' ' + artR(y) + 'L' + artR(x + q) + ' '
  + artR(y + q) + 'L' + artR(x) + ' ' + artR(y + s) + 'L' + artR(x - q) + ' ' + artR(y + q) + 'L' + artR(x - s) + ' ' + artR(y) + 'L' + artR(x - q) + ' ' + artR(y - q) + 'z'; };
// an arc of radius r about (cx, cy) from angle a0 to a1 (degrees, clockwise on screen) ending in a solid arrowhead
function swdArcArrow(cx, cy, r, a0, a1, len, half) {
  const rad = a => a * Math.PI / 180, P = a => [cx + Math.cos(rad(a)) * r, cy + Math.sin(rad(a)) * r];
  const p0 = P(a0), back = len / r * 180 / Math.PI * .55, p1 = P(a1 - back), e = P(a1);
  const t = [-Math.sin(rad(a1)), Math.cos(rad(a1))], n = [Math.cos(rad(a1)), Math.sin(rad(a1))];
  const tip = [e[0] + t[0] * len * .45, e[1] + t[1] * len * .45], b = [e[0] - t[0] * len * .55, e[1] - t[1] * len * .55];
  const f = v => artR(v[0]) + ' ' + artR(v[1]);
  return swdP('o', 'M' + f(p0) + 'A' + r + ' ' + r + ' 0 ' + ((a1 - back - a0) > 180 ? 1 : 0) + ' 1 ' + f(p1))
    + swdP('s', 'M' + f(tip) + 'L' + f([b[0] + n[0] * half, b[1] + n[1] * half]) + 'L' + f([b[0] - n[0] * half, b[1] - n[1] * half]) + 'z');
}
const SWD_STAR = 'M' + artStar(12, 12.5, 9.7, 4.25, 5, -90) + 'z';
const SWD_CAL = 'M3.6 7a1.5 1.5 0 0 1 1.5-1.5h13.8A1.5 1.5 0 0 1 20.4 7v12.3a1.5 1.5 0 0 1-1.5 1.5H5.1a1.5 1.5 0 0 1-1.5-1.5z';
const SWD_CAL_HEAD = 'M3.6 7a1.5 1.5 0 0 1 1.5-1.5h13.8A1.5 1.5 0 0 1 20.4 7v2.8H3.6z';
const SWD_TRAY = 'M3.4 14.2h4.5l1.3 2h5.6l1.3-2h4.5v4.7a1.5 1.5 0 0 1-1.5 1.5H4.9a1.5 1.5 0 0 1-1.5-1.5z';
const SWD = {
  // ---- simple glyphs: one crisp stroke; the arrows with solid heads
  x: swdP('w', 'M6.4 6.4 17.6 17.6M17.6 6.4 6.4 17.6'),
  check: swdP('w', 'M4.7 12.7 9.6 17.6 19.4 6.8'),
  plus: swdP('w', 'M12 4.9v14.2M4.9 12h14.2'),
  minus: swdP('w', 'M4.9 12h14.2'),
  chevR: swdP('w', 'M9.3 5.7 15.6 12l-6.3 6.3'),
  arrowR: swdP('w', 'M4.4 12h9.8') + swdP('o', 'M19.4 12 13.6 7v10z') + swdP('s', 'M19.4 12 13.6 7v10z'),
  arrowL: swdP('w', 'M19.6 12H9.8') + swdP('o', 'M4.6 12 10.4 7v10z') + swdP('s', 'M4.6 12 10.4 7v10z'),
  up: swdP('w', 'M12 19.6V9.8') + swdP('o', 'M12 4.6 17 10.4H7z') + swdP('s', 'M12 4.6 17 10.4H7z'),
  down: swdP('w', 'M12 4.4v9.8') + swdP('o', 'M12 19.4 7 13.6h10z') + swdP('s', 'M12 19.4 7 13.6h10z'),
  more: swdC('s', 5.2, 12, 1.85) + swdC('s', 12, 12, 1.85) + swdC('s', 18.8, 12, 1.85),

  // ---- controls and signs
  play: swdP('o', 'M7.7 4.8 19.1 12 7.7 19.2z') + swdP('s', 'M7.7 4.8 19.1 12 7.7 19.2z') + swdP('sh', 'M7.7 12h11.4L7.7 19.2z') + swdP('e', 'M9.5 8.1v3.4'),
  stop: swdR('s', 5.6, 5.6, 12.8, 12.8, 1.8) + swdP('sh', 'M5.6 12h12.8v4.6a1.8 1.8 0 0 1-1.8 1.8H7.4a1.8 1.8 0 0 1-1.8-1.8z') + swdP('e', 'M7.6 7.5h8.8'),
  power: swdC('t', 12, 13, 7.4) + swdC('lt', 12, 13, 7.4) + swdP('w', 'M16.2 6.9A7.4 7.4 0 1 1 7.8 6.9') + swdP('w', 'M12 3v8.2') + swdC('g', 12, 16.6, 1.15),
  refresh: swdArcArrow(12, 12, 7.6, 182, 314, 6, 3.3) + swdArcArrow(12, 12, 7.6, 2, 134, 6, 3.3),
  undo: swdP('o', 'M6.2 9.4h8a5.4 5.4 0 0 1 0 10.8H9.4', ' style="stroke-width:1.9px"') + swdP('s', 'M2.6 9.4 7.6 5.3v8.2z'),
  info: swdBC(12, 12, 9) + swdP('e', 'M5.6 8.6a7.4 7.4 0 0 1 3.1-3.3') + swdC('s', 12, 7.6, 1.4) + swdP('w', 'M12 11.1v5.9'),
  alert: swdB('M10.27 4.1 2.6 17.4a2 2 0 0 0 1.73 3h15.34a2 2 0 0 0 1.73-3L13.73 4.1a2 2 0 0 0-3.46 0z') + swdP('e', 'M10.1 6.9 5.2 15.6')
    + swdP('w', 'M12 9.2v4.7') + swdC('s', 12, 17.1, 1.3),
  clock: swdBC(12, 12, 9) + swdP('e', 'M5.6 8.6a7.4 7.4 0 0 1 3.1-3.3') + swdP('n', 'M12 4.7v1.6M19.3 12h-1.6M12 19.3v-1.6M4.7 12h1.6')
    + swdP('o', 'M12 7.5V12l3.3 2.1') + swdC('bl', 12, 12, 1.2),
  search: swdBC(10.4, 10.4, 6.7) + swdP('e', 'M6.6 9.4a4 4 0 0 1 2.8-2.9') + swdP('w', 'M15.4 15.4 20.4 20.4', ' style="stroke-width:2.8px"'),
  star: swdP('t', SWD_STAR) + swdP('fi', SWD_STAR) + swdP('u', 'M12 2.8 9.5 9.06 2.77 9.5 7.96 13.81 6.3 20.35 12 16.75z') + swdP('lt', SWD_STAR) + swdP('o', SWD_STAR),
  heart: swdB('M19 14c1.5-1.5 3-3.2 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.8 0-3 .5-4.5 2-1.5-1.5-2.7-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4 3 5.5l7 7z')
    + swdP('e', 'M4.4 8a3.2 3.2 0 0 1 2.6-2.6'),
  zap: swdB('M13.6 2.4 4.6 13.4h6.6l-1 8.2 9.2-11.2h-6.6z') + swdP('e', 'M12.3 5.4 7 11.9'),
  shield: swdB('M12 2.6 19.6 5.5v6.1c0 4.7-3.2 8.3-7.6 10.1-4.4-1.8-7.6-5.4-7.6-10.1V5.5z') + swdP('u', 'M12 2.6 4.4 5.5v6.1c0 4.7 3.2 8.3 7.6 10.1z')
    + swdP('n', 'M12 5.6v13.2') + swdP('e', 'M5.6 6.4 11.4 4.2'),
  lock: swdP('w', 'M8 10.6V7.7a4 4 0 0 1 8 0v2.9') + swdBR(4.6, 10.6, 14.8, 10.4, 1.6) + swdP('e', 'M6.1 12h11.8')
    + swdP('s', 'M10.6 15.2a1.4 1.4 0 1 1 2.15 1.18l.35 2.22h-2.2l.35-2.22a1.4 1.4 0 0 1-.65-1.18z'),
  ban: swdBC(12, 12, 8.6) + swdP('e', 'M5.4 8.9a7 7 0 0 1 3.1-3.3') + swdP('w', 'M6 6 18 18'),

  // ---- files, data, lists
  save: swdB('M4.6 5.8v12.4c0 1.6 3.3 2.9 7.4 2.9s7.4-1.3 7.4-2.9V5.8') + swdP('n', 'M4.6 10c0 1.6 3.3 2.9 7.4 2.9s7.4-1.3 7.4-2.9M4.6 14.1c0 1.6 3.3 2.9 7.4 2.9s7.4-1.3 7.4-2.9')
    + swdE('u', 12, 5.8, 7.4, 2.9) + swdE('o', 12, 5.8, 7.4, 2.9) + swdP('e', 'M7 4.1c1.4-.4 3.1-.6 5-.6') + swdC('g', 16.2, 18.4, 1.05),
  folder: swdB('M2.6 6.4A1.4 1.4 0 0 1 4 5h4.8l2 2.2h9.2a1.4 1.4 0 0 1 1.4 1.4v10.2a1.4 1.4 0 0 1-1.4 1.4H4a1.4 1.4 0 0 1-1.4-1.4z')
    + swdP('u', 'M2.6 10.4h18.8v8.4a1.4 1.4 0 0 1-1.4 1.4H4a1.4 1.4 0 0 1-1.4-1.4z') + swdP('n', 'M2.6 10.4h18.8') + swdP('e', 'M4.2 11.6h15.6') + swdC('g', 18.2, 17.4, .95),
  note: swdB('M14.2 2.6H6.4a1.6 1.6 0 0 0-1.6 1.6v15.6a1.6 1.6 0 0 0 1.6 1.6h11.2a1.6 1.6 0 0 0 1.6-1.6V7.6z') + swdP('u', 'M14.2 2.6v5h5z') + swdP('o', 'M14.2 2.6v5h5')
    + swdP('n', 'M8.2 11.6h7.6M8.2 14.6h7.6M8.2 17.6h4.6'),
  copy: swdP('t', 'M15.4 8.6V5a1.6 1.6 0 0 0-1.6-1.6H5A1.6 1.6 0 0 0 3.4 5v8.8A1.6 1.6 0 0 0 5 15.4h3.6V8.6z')
    + swdP('o', 'M15.4 8.6V5a1.6 1.6 0 0 0-1.6-1.6H5A1.6 1.6 0 0 0 3.4 5v8.8A1.6 1.6 0 0 0 5 15.4h3.6') + swdBR(8.6, 8.6, 12, 12, 1.6)
    + swdP('e', 'M10.3 10.2h8.6') + swdP('n', 'M11.4 13.2h6.4M11.4 15.9h6.4M11.4 18.6h3.8'),
  upload: swdB(SWD_TRAY) + swdP('w', 'M12 15.4V7.2') + swdP('o', 'M12 2.9 16.2 7.6H7.8z') + swdP('s', 'M12 2.9 16.2 7.6H7.8z') + swdC('bl', 17.7, 18.2, .95),
  download: swdB(SWD_TRAY) + swdP('w', 'M12 3.2v8.4') + swdP('o', 'M12 15.8 7.8 11.1h8.4z') + swdP('s', 'M12 15.8 7.8 11.1h8.4z') + swdC('g', 17.7, 18.2, .95),
  trash: swdBR(3.4, 5, 17.2, 2.7, .6) + swdP('o', 'M9.3 5V3.8a.9.9 0 0 1 .9-.9h3.6a.9.9 0 0 1 .9.9V5')
    + swdB('M5.4 7.7l1.1 12a1.5 1.5 0 0 0 1.5 1.4h8a1.5 1.5 0 0 0 1.5-1.4l1.1-12') + swdP('n', 'M10 10.6v7.4M14 10.6v7.4') + swdP('e', 'M4.7 6.1h14.6'),
  edit: '<g transform="rotate(45 12 12)">' + swdB('M9.8 2.6h4.4v13.8L12 21l-2.2-4.6z') + swdP('u', 'M9.8 2.6h4.4v3H9.8z') + swdP('n', 'M9.8 5.6h4.4M9.8 16.4h4.4')
    + swdP('s', 'M11.1 19.1 12 21l.9-1.9z') + swdP('e', 'M11 7v8.2') + '</g>' + swdP('o', 'M12.8 20.6h7.6'),
  // two interlocked links: each a ring (its hole stays open)
  link: '<g transform="rotate(-45 12 12)">' + [0, 7].map(dx => {
    const o = 'M' + (6 + dx) + ' 8.4h5a3.6 3.6 0 0 1 0 7.2H' + (6 + dx) + 'a3.6 3.6 0 0 1 0-7.2z', i = 'M' + artR(6.8 + dx) + ' 10.6h3.4a1.4 1.4 0 0 1 0 2.8H' + artR(6.8 + dx) + 'a1.4 1.4 0 0 1 0-2.8z';
    return swdP('t', o + i, ' fill-rule="evenodd"') + swdP('lt', o + i, ' fill-rule="evenodd"') + swdP('o', o + i);
  }).join('') + '</g>',
  list: swdR('g', 3, 4.9, 2.3, 2.3, .4) + swdR('s', 3, 10.85, 2.3, 2.3, .4) + swdR('s', 3, 16.8, 2.3, 2.3, .4) + swdP('o', 'M8 6.05h12.6M8 12h12.6M8 17.95h8.6'),
  agenda: swdB(SWD_CAL) + swdP('u', SWD_CAL_HEAD) + swdP('o', 'M8 3.1v4M16 3.1v4')
    + swdR('g', 6.1, 12.5, 2.2, 2.2, .3) + swdR('s', 6.1, 16.3, 2.2, 2.2, .3) + swdP('n', 'M10.2 13.6h7.8M10.2 17.4h5.4'),
  calendar: swdB(SWD_CAL) + swdP('u', SWD_CAL_HEAD) + swdP('o', 'M8 3.1v4M16 3.1v4')
    + swdR('s', 6.5, 12.5, 2.2, 2.2, .3) + swdR('s', 10.9, 12.5, 2.2, 2.2, .3) + swdR('s', 15.3, 12.5, 2.2, 2.2, .3) + swdR('s', 6.5, 16.3, 2.2, 2.2, .3)
    + swdR('g', 10.9, 16.3, 2.2, 2.2, .3),
  layers: swdP('o', 'M2.6 16.6 12 21.4l9.4-4.8') + swdP('o', 'M2.6 12.1 12 16.9l9.4-4.8') + swdB('M12 2.6 21.4 7.4 12 12.2 2.6 7.4z') + swdP('e', 'M5 7.4 12 3.9'),
  sliders: swdP('n', 'M6 3.6v8.6M12 3.6v2.8M18 3.6v10.8') + swdP('w', 'M6 15.8v4.6M12 9.8v10.6M18 18v2.4')
    + swdR('s', 3.7, 12.3, 4.6, 3.4, .7) + swdR('s', 9.7, 6.3, 4.6, 3.4, .7) + swdR('s', 15.7, 14.5, 4.6, 3.4, .7) + swdP('k', 'M4.8 14h2.4M10.8 8h2.4M16.8 16.2h2.4'),

  // ---- machines and gear
  monitor: swdB('M3.9 4h16.2a1.4 1.4 0 0 1 1.4 1.4v9.9a1.4 1.4 0 0 1-1.4 1.4H3.9a1.4 1.4 0 0 1-1.4-1.4V5.4A1.4 1.4 0 0 1 3.9 4z')
    + swdR('d', 4.7, 6.1, 14.6, 8.1, .3) + swdP('e', 'M6.6 12.4 9.4 7.8') + swdP('o', 'M12 16.7v3.7M8.4 20.6h7.2') + swdC('g', 18.6, 15.45, .75),
  server: swdBR(3, 3.6, 18, 7, 1.2) + swdBR(3, 13.4, 18, 7, 1.2) + swdC('g', 6.6, 7.1, 1.15) + swdC('bl', 9.7, 7.1, .9) + swdC('g', 6.6, 16.9, 1.15)
    + swdP('n', 'M13.2 5.9v2.4M15.5 5.9v2.4M17.8 5.9v2.4M13.2 15.7v2.4M15.5 15.7v2.4M17.8 15.7v2.4'),
  cpu: swdP('n', 'M9 2.6v3M12 2.6v3M15 2.6v3M9 18.4v3M12 18.4v3M15 18.4v3M2.6 9h3M2.6 12h3M2.6 15h3M18.4 9h3M18.4 12h3M18.4 15h3')
    + swdBR(5.6, 5.6, 12.8, 12.8, 1.4) + swdR('d', 8.6, 8.6, 6.8, 6.8, .6) + swdR('bl', 10.7, 10.7, 2.6, 2.6, .3) + swdC('g', 7.7, 7.7, .7),
  gauge: swdB('M3.2 17.6A9.2 9.2 0 1 1 20.8 17.6z') + swdP('gl', 'M5.4 14.3a6.8 6.8 0 0 1 1.9-4.4')
    + swdP('n', 'M5.1 9.4l1.3.8M12 5.7v1.5M18.9 9.4l-1.3.8') + swdP('o', 'M12 15.2l3.9-5.4') + swdC('s', 12, 15.2, 1.7),
  bot: swdP('n', 'M12 7.2V4.7') + swdC('g', 12, 3.7, 1.2) + swdBR(2.8, 11, 2.2, 4.8, .5) + swdBR(19, 11, 2.2, 4.8, .5)
    + swdB('M5 9.4a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v7.6l-2.4 2.6H7.4L5 17z') + swdR('d', 7.1, 10.3, 9.8, 4.5, 1.4)
    + swdC('g', 9.9, 12.55, 1.1) + swdC('g', 14.1, 12.55, 1.1) + swdP('n', 'M9.6 17.3h4.8'),
  drone: swdB('M6.6 9.4 2.8 8v8l3.8-1.4z') + swdB('M17.4 9.4 21.2 8v8l-3.8-1.4z') + swdB('M12 4.6 17.4 7.7v8.6L12 19.4l-5.4-3.1V7.7z')
    + swdC('d', 12, 12, 3.2) + swdC('bl', 12, 12, 1.7),
  ship: swdB('M12 2.6 19.6 19.8 12 16.4 4.4 19.8z') + swdP('u', 'M12 2.6 4.4 19.8 12 16.4z') + swdE('bl', 12, 9.8, .95, 2) + swdC('g', 12, 19, .95),
  wrench: swdB('M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94z')
    + swdP('e', 'M10.1 8.2a4.1 4.1 0 0 1 3.2-3.5') + swdC('d', 5.1, 18.9, .85),
  gift: swdBR(2.8, 7.4, 18.4, 3.8, .8) + swdB('M4.4 11.2h15.2v8.6a1.4 1.4 0 0 1-1.4 1.4H5.8a1.4 1.4 0 0 1-1.4-1.4z')
    + swdP('s', 'M10.9 7.4h2.2v13.8h-2.2z') + swdP('o', 'M12 7.4c-.7-2.5-3.9-3.9-5.1-2.4-.9 1.2.7 2.4 5.1 2.4zM12 7.4c.7-2.5 3.9-3.9 5.1-2.4.9 1.2-.7 2.4-5.1 2.4z')
    + swdP('e', 'M4 8.5h5.6M14.4 8.5H20'),
  box: swdP('u', 'M12 2.8 20.4 7.4 12 12 3.6 7.4z') + swdB('M3.6 7.4 12 12v9.4l-8.4-4.6z') + swdP('t', 'M20.4 7.4 12 12v9.4l8.4-4.6z')
    + swdP('o', 'M12 2.8 20.4 7.4v9.4L12 21.4l-8.4-4.6V7.4zM3.6 7.4 12 12l8.4-4.6M12 12v9.4') + swdP('gl', 'M7.8 5.1l8.4 4.6') + swdP('e', 'M5.1 7.4 12 3.7'),
  // two cartridges, the right one with a green band
  ammo: [6, 13.6].map(x => swdP('s', 'M' + x + ' 9.4c0-2.6 1-4.5 2.4-5 1.4.5 2.4 2.4 2.4 5z') + swdB('M' + x + ' 9.4h4.8v10.2H' + x + 'z')
    + swdBR(artR(x - .4), 19.6, 5.6, 1.8, .4) + swdP('e', 'M' + artR(x + 1.1) + ' 11v7')).join('') + swdP('n', 'M6 12.6h4.8') + swdR('g', 13.6, 12, 4.8, 1.6),
  gem: swdB('M6.4 3.4h11.2l4 5.8L12 21 2.4 9.2z') + swdP('u', 'M2.4 9.2 6.4 3.4h4.2L8.6 9.2z') + swdP('n', 'M2.4 9.2h19.2M8.6 9.2 12 21l3.4-11.8M8.6 9.2l2-5.8M15.4 9.2l-2-5.8')
    + swdP('e', 'M6.9 4.6 4.6 8'),
  cursor: swdB('M5.4 2.8v15.6l4.3-4.1 2.8 6.4 2.7-1.2-2.8-6.3h5.9z') + swdP('e', 'M6.9 6.4v8.4'),
  eraser: '<g transform="rotate(45 12 12)">' + swdBR(8.2, 3.4, 7.6, 15.6, 1.4) + swdP('u', 'M8.2 13.4h7.6v4.2a1.4 1.4 0 0 1-1.4 1.4H9.6a1.4 1.4 0 0 1-1.4-1.4z') + swdP('n', 'M8.2 13.4h7.6')
    + swdP('e', 'M9.6 5v6.8') + '</g>' + swdP('o', 'M12.6 20.8h7.8'),
  wand: swdP('w', 'M3.6 20.4 13 11', ' style="stroke-width:2.5px"') + swdP('hl', 'M13 11l2.3-2.3', ' style="stroke-width:2.5px"') + swdP('s', swdSpark(17.8, 5.2, 3.8))
    + swdP('bls', swdSpark(20.5, 12, 2.2)) + swdP('s', swdSpark(10, 4.2, 2)),

  // ---- maps, targets, frames
  map: swdB('M2.8 6.2 8.6 3.8l6.8 2.4 5.8-2.4v14l-5.8 2.4-6.8-2.4-5.8 2.4z') + swdP('u', 'M8.6 3.8v14l6.8 2.4v-14z') + swdP('n', 'M8.6 3.8v14M15.4 6.2v14')
    + swdP('gl', 'M4.9 15.5c1.6-.5 2.6-2.8 4.9-3.2s3.6 1.6 5.6-.3l1.5-1.5') + swdP('s', 'm18.4 7.3 1.4 1.4-1.4 1.4-1.4-1.4z'),
  globe: swdBC(12, 12, 8.8) + swdE('n', 12, 12, 3.7, 8.8) + swdP('n', 'M3.2 12h17.6M4.5 7.7h15M4.5 16.3h15') + swdP('e', 'M5.2 8.5a7.2 7.2 0 0 1 3.1-3.3'),
  target: swdBC(12, 12, 8.6) + swdC('u', 12, 12, 5.2) + swdC('n', 12, 12, 5.2) + swdP('n', 'M12 1.6v2.8M12 19.6v2.8M1.6 12h2.8M19.6 12h2.8') + swdC('rl', 12, 12, 1.8),
  crosshair: swdBC(12, 12, 7.2) + swdP('o', 'M12 2v5.2M12 16.8V22M2 12h5.2M16.8 12H22') + swdC('rl', 12, 12, 1.4),
  // a galaxy gate: the ring, its four clamps, a blue light inside
  ring: swdP('t', 'M12 2.8a9.2 9.2 0 1 1 0 18.4 9.2 9.2 0 1 1 0-18.4zM12 6.4a5.6 5.6 0 1 0 0 11.2 5.6 5.6 0 1 0 0-11.2z', ' fill-rule="evenodd"')
    + swdC('o', 12, 12, 9.2) + swdC('n', 12, 12, 5.6) + swdP('s', 'M11 2.8h2v3.6h-2zM11 17.6h2v3.6h-2zM2.8 11h3.6v2H2.8zM17.6 11h3.6v2h-3.6z') + swdC('bl', 12, 12, 1.6),
  // an alien lair: a hexagonal nest with a red light in its dark core
  nest: swdB('M12 2.4 20.4 7.2v9.6L12 21.6l-8.4-4.8V7.2z') + swdC('d', 12, 12, 4.2) + swdC('n', 12, 12, 4.2) + swdC('rl', 12, 12, 1.7) + swdP('e', 'M4.9 7.6 12 3.7'),
  move: swdP('n', 'M12 4.4v15.2M4.4 12h15.2') + swdP('s', 'M12 2.2 14.7 5.4H9.3zM12 21.8l2.7-3.2H9.3zM2.2 12l3.2-2.7v5.4zM21.8 12l-3.2-2.7v5.4z') + swdBR(9.5, 9.5, 5, 5, .7),
  maximize: swdP('o', 'M20.6 3.4v6.4l-6.4-6.4zM3.4 20.6v-6.4l6.4 6.4z') + swdP('s', 'M20.6 3.4v6.4l-6.4-6.4zM3.4 20.6v-6.4l6.4 6.4z') + swdP('w', 'M17.4 6.6 13.6 10.4M6.6 17.4l3.8-3.8'),
  area: swdP('o', 'M3 8V3h5M16 3h5v5M21 16v5h-5M8 21H3v-5') + swdR('t', 8, 8, 8, 8, .6) + swdR('n', 8, 8, 8, 8, .6) + swdC('bl', 12, 12, 1.2),
  fit: swdP('o', 'M3.6 8.6v-5h5M15.4 3.6h5v5M20.4 15.4v5h-5M8.6 20.4h-5v-5') + swdP('n', 'M12 8.2v2M12 13.8v2M8.2 12h2M13.8 12h2') + swdC('bl', 12, 12, 1.2),

  // ---- people and creatures
  user: swdBC(12, 8, 4.3) + swdP('bv', 'M8.7 8.3h6.6') + swdB('M4.4 20.8c.6-4.1 3.6-6.6 7.6-6.6s7 2.5 7.6 6.6z') + swdP('k', 'M12 14.6v6'),
  users: swdC('t', 16.4, 7.4, 3) + swdC('o', 16.4, 7.4, 3) + swdP('o', 'M15.3 13.5c3.1.2 5.3 2.4 5.9 6.1')
    + swdBC(9.1, 8.4, 3.9) + swdP('bv', 'M6.2 8.6h5.8') + swdB('M2.5 20.6c.5-4 3.1-6.4 6.6-6.4s6.1 2.4 6.6 6.4z'),
  paw: swdBC(5.5, 10.6, 1.95) + swdBC(9.2, 5.8, 2.05) + swdBC(14.8, 5.8, 2.05) + swdBC(18.5, 10.6, 1.95)
    + swdB('M12 11.6c-3 0-6 3.4-6 6 0 1.7 1.3 3 3 3 1.2 0 2-.6 3-.6s1.8.6 3 .6c1.7 0 3-1.3 3-3 0-2.6-3-6-6-6z') + swdC('g', 12, 16.6, 1),
  brain: swdB('M12 4.6c-1-1.2-3.4-1.4-4.6.3-1.8-.1-3.3 1.4-3 3.2-1.5.9-2 2.8-1 4.1-.9 1.4-.4 3.3 1 4 0 1.9 1.7 3.3 3.6 3 1 1.4 3 1.6 4 .6 1 1 3 .8 4-.6 1.9.3 3.6-1.1 3.6-3 1.4-.7 1.9-2.6 1-4 1-1.3.5-3.2-1-4.1.3-1.8-1.2-3.3-3-3.2-1.2-1.7-3.6-1.5-4.6-.3z')
    + swdP('n', 'M12 4.6v15.3M7.6 8.6c1.2.2 2 1 2.2 2.2M5.9 13.4c1.4-.4 2.8 0 3.4 1.2M16.4 8.6c-1.2.2-2 1-2.2 2.2M18.1 13.4c-1.4-.4-2.8 0-3.4 1.2')
    + swdC('g', 9.8, 10.9, .95) + swdC('bl', 14.2, 14.6, .95),
  chat: swdB('M4.2 4.4h15.6a1.6 1.6 0 0 1 1.6 1.6v9.6a1.6 1.6 0 0 1-1.6 1.6H9.4L5 20.8v-3.6h-.8a1.6 1.6 0 0 1-1.6-1.6V6a1.6 1.6 0 0 1 1.6-1.6z')
    + swdP('n', 'M6.6 8.8h10.8M6.6 12.4h6.8') + swdC('g', 16.6, 12.4, 1),
  alien: swdB('M12 2.8c4.6 0 7.8 3.2 7.8 7.6 0 4.8-4 10.6-7.8 10.6S4.2 15.2 4.2 10.4C4.2 6 7.4 2.8 12 2.8z')
    + swdP('rf', 'M6.7 10.5c2.1-.4 3.9.8 4.2 2.9-2.1.4-3.9-.8-4.2-2.9zM17.3 10.5c-2.1-.4-3.9.8-4.2 2.9 2.1.4 3.9-.8 4.2-2.9z') + swdP('n', 'M10.6 17.2h2.8')
    + swdP('e', 'M6.3 7.5a5.8 5.8 0 0 1 3.4-3.1'),

  // ---- places of the game (the in-game pages' tabs when the game's sprite is missing)
  hangar: swdB('M2.6 20.8V9.6L12 3.6l9.4 6v11.2z') + swdR('d', 6.2, 12.2, 11.6, 8.6) + swdP('n', 'M6.2 20.8v-8.6h11.6v8.6') + swdP('s', 'M12 13.8 14.3 19.2 12 18.1 9.7 19.2z')
    + swdC('g', 12, 8.5, 1.1) + swdP('e', 'M4 9.9 12 4.9'),
  lab: swdB('M10.1 3.6v5.8l-5.4 9.3A1.6 1.6 0 0 0 6.1 21.1h11.8a1.6 1.6 0 0 0 1.4-2.4l-5.4-9.3V3.6') + swdP('o', 'M8.6 3.6h6.8')
    + swdP('u', 'M7.1 14.6h9.8l2.3 4.1a.9.9 0 0 1-.8 1.4H5.6a.9.9 0 0 1-.8-1.4z') + swdC('g', 10.5, 17.4, 1.05) + swdC('hs', 13.7, 16.4, .7) + swdP('n', 'M10.1 6.4h1.8'),
  bell: swdB('M18 16.3v-5.4a6 6 0 0 0-12 0v5.4l-1.7 2.1h15.4z') + swdP('o', 'M12 2.9v2') + swdC('s', 12, 20.3, 1.6) + swdP('n', 'M6 14.1h12')
    + swdP('e', 'M8.3 9.7a3.8 3.8 0 0 1 2.4-2.7'),
  gavel: swdP('w', 'M12.4 9.4 4.5 17.3', ' style="stroke-width:2.3px"') + swdB('M13.6 2.4 21.2 10l-3 3-7.6-7.6z') + swdP('n', 'm15.6 4.4-3 3M19.2 8l-3 3') + swdP('e', 'm14.1 3.7 5.8 5.8')
    + swdBR(12.2, 18.6, 9, 2.8, .6) + swdC('g', 19.4, 20, .7),
  cart: swdP('o', 'M2 4.4h2.6l2 3.3') + swdB('M6.4 7.7h15l-2.2 7.5H8.5z') + swdP('n', 'M10.6 7.7l.5 7.5M14.8 7.7v7.5M19 7.7l-.5 7.5') + swdP('e', 'M7.8 8.8h12.3')
    + swdP('o', 'M8.5 15.2l-.9 2.3h12') + swdC('s', 9.6, 20.1, 1.65) + swdC('s', 17.4, 20.1, 1.65),
};
// detailIcon(name): the drawing for panel.js icon(), or null for a name drawn nowhere here (icon() then uses its line icon)
function detailIcon(name) {
  const g = Object.prototype.hasOwnProperty.call(SWD, name) ? SWD[name] : null;
  if (!g) return null;
  swIconDefs();
  const s = document.createElementNS(ART_SVGNS, 'svg');
  s.setAttribute('viewBox', '0 0 24 24');
  s.setAttribute('fill', 'none');                   // a presentation attribute: a context's own fill (a favourite star's "on") overrides it
  s.setAttribute('aria-hidden', 'true');
  s.setAttribute('focusable', 'false');
  s.setAttribute('class', 'sw-d');
  s.setAttribute('data-ic', name);
  s.innerHTML = g;
  return s;
}
// resource pictures for stylesheets (theme.css .stat::before): set once as CSS variables; a rendered picture is an image-set of its
// masters for the tile's box (38 px; --ic-<name>-34 for the four-in-a-row tiles), the browser taking the first at or above the
// screen's scale, the 256 px picture past them
const artFileSet = (m, px) => 'image-set(' + ART_RES_PX.filter(w => w >= px).map(w => 'url("' + m.small + w + '.png") ' + artR(w / px) + 'x')
  .concat('url("' + m.src + '") ' + artR(256 / px) + 'x').join(', ') + ')';
function artCssVars() {
  const root = document.documentElement.style;
  for (const [k, n] of [['credits', 'source_credits'], ['uridium', 'source_uridium'], ['honor', 'source_honor'], ['experience', 'source_experience'],
    ['level', 'source_level']]) {
    const m = ART_MAP[n];
    if (m.kind !== 'file') root.setProperty('--ic-' + k, 'url("' + artHref(n) + '")');
    else {
      root.setProperty('--ic-' + k, artFileSet(m, 38));
      root.setProperty('--ic-' + k + '-34', artFileSet(m, 34));
    }
  }
}
artCssVars();
swIconDefs();
