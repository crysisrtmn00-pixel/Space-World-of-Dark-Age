The panel's credits C and uridium U (2026-12-12), rendered from code for this build: the letters are built from circles and lines (no
font, no picture), nothing in them is copied from other games.

  render.js (icons.html runs it) -> server/panel/ui/images/res/credits.png and uridium.png (256 x 256, straight alpha), and the small
                                    masters server/panel/ui/images/res/small/credits_<px>.png and uridium_<px>.png for px = 20 24 25 28
                                    30 33 36 38 39 43 45 48 50 51 57 60 64 72: drawn for whole device pixels (stroke, rims and bands on
                                    pixels), so the 16-40 px icons stay sharp at 100 / 125 / 150 / 200 %
  pngcheck.py                       checks PNGs from their bytes (padding, halo, edge contrast against the plate, hue):
                                    python -I pngcheck.py <file.png> ...

In the panel, icons.js picks the master for each icon's box x the screen's scale (artFilePick; past 72 px the 256 px picture) and
gives the stat tiles an image-set of them (artCssVars). A size the list lacks: add it to ART_RES_PX in icons.js after rendering it.

To render again: open icons.html in Edge or Chrome, press F12 (the developer tools), then in the Console
  await window.__icon('U', 256, 8)                                                   (or 'C')  -> the 256 px picture
  await window.__icon('U', 36, 8, {snap: true, over: window.__smallOver('U', 36)})            -> the 36 px small master
The answer is a data: URL of a PNG; save its contents as the file above. The third number is the samples per pixel along each side
(8 = 64 samples); 2 is fast for trying changes. The look lives in render.js CFG: stroke, channel, band (place, length, proud, ring
profile, polish), metals, studio lights, light colours (a pale core, then #18E6FF -> #1E90FF for U, #FFD447 -> #E0A000 for C), halo,
camera. It is a WebGL2 shader; the same settings give the same bytes every time.
