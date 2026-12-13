The panel's two pictures, rendered from code for this build (2026-12-12): nothing in them is copied from other games.

  art_bg.js      -> server/panel/ui/images/scene/backdrop.webp   (2400 x 1600: an artificial moon half built over by a city, the
                    night side of a planet with its lit atmosphere, a dark green and blue nebula, stars)
  art_hangar.js  -> server/panel/ui/images/scene/hangar_bay.webp (1600 x 1200: a hangar hall seen from a gallery, a window onto a
                    planet, a landing circle; hangar.js places the player's ship on that circle)

To render again: open the panel, press Ctrl+Shift+I (the browser's developer tools), paste the file into the Console and run
  await window.__artRender(2400, 1600, 3)        (art_bg.js)
  await window.__hangarRender(1600, 1200, 3)     (art_hangar.js; window.__hangarPad then says where the circle fell)
The answer is a data: URL of a WebP picture; save its contents as the file above. The last number is the samples per pixel along each
side (3 = 9 samples); 1 is fast for trying changes. They are WebGL2 shaders; if a change moves the planet of the backdrop, scene.js
BACK (the limb's circle) must follow; if it moves the hangar's camera or circle, hangar.js SWH_BAY (cx, cy, rx, ry) must follow.

currency/       -> server/panel/ui/images/res: the credits C and the uridium U (256 px pictures and small masters for whole device
                   pixels); see currency/README.txt.
