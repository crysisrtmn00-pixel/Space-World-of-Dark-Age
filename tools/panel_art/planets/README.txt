The panel's company planets and its window icon (2026-12-13), rendered from code for this build: nothing in them is copied from other
games or photos. User: "поменяй на планеты под стиль марса земли и венеры" (MMO Mars, EIC Earth, VRU Venus in place of the shields) and
"поменяй значки" (the panel window's title bar and taskbar icon).

  render.js (planets.html runs it) -> server/panel/ui/images/res/company_mmo.png, company_eic.png, company_vru.png (256 x 256, straight
                                      alpha) and the small masters server/panel/ui/images/res/small/company_<mmo|eic|vru>_<px>.png for
                                      px = 20 24 25 28 30 33 36 38 39 43 45 48 50 51 57 60 64 72 (icons.js ART_RES_PX; ART_MAP company_*
                                      is kind 'file');
                                   -> server/panel/ui/images/app/icon_<px>.png for px = 16 20 24 32 40 48 64 128 256: the page's icons
                                      (index.html), which the panel's app window shows in its title bar and on the taskbar; the 256 px
                                      one is also server/panel/ui/icon.png, and server/panel/ui/icon.ico holds all nine (the desktop
                                      shortcut, panel.py create_shortcut).

To render again: serve this folder (python -m http.server 8765 --bind 127.0.0.1 --directory <this folder>), open
http://127.0.0.1:8765/planets.html in Edge or Chrome, press F12, then in the Console
  await window.__show('mars', [256, 45, 24], 6)         a preview on the panel's dark blue (also 'earth', 'venus', 'emblem')
  await window.__planet('venus', 256, 6)                -> a data: URL of one PNG
  await window.__planetAll(6)                           -> { 'res/company_mmo.png': dataURL, ..., 'app/icon_16.png': dataURL, ... }
The last number is the samples per pixel along each side (6 = 36 samples; the small masters and icons use 8). It is a WebGL2 shader;
the same settings give the same bytes every time. The look lives in render.js: surface() (Mars rust and basalt plains, craters, a small
polar cap; Earth oceans, continents, ice, clouds and the sun's glint; Venus pale-gold cloud bands), shadePlanet() (light from the upper
left, terminator, atmosphere rim and halo), emblem() (a teal ringed planet: the ring's far half behind it, the near half in front, the
planet's shadow on the ring and the ring's on the planet).
