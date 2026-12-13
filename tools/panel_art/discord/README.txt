The pictures of the Discord profile card (Rich Presence) of Space World of Dark Age's own Discord application (2026-12-13), composed
from this build's own renders: the panel backdrop (../art_bg.js -> server/panel/ui/images/scene/backdrop.webp) and the company planets
and emblem of ../planets/render.js. Nothing is copied from other games.

  oo_rp_logo                    the emblem (in the panel, at the login screen)
  oo_rp_region_mmo / eic / vru  a company's region (maps 1-x, 2-x, 3-x): Mars, Earth, Venus
  oo_rp_region_battle           the shared battle maps (4-x)
  oo_rp_region_upper            the upper maps (5-x, BL)
  oo_rp_region_gate             galaxy gates
  oo_rp_badge_<mmo|eic|vru>_r2  the company's small picture (transparent planets)

The names are the Rich Presence asset keys of server/panel/discord_rp.py; the application is build.json discord_app_id.

To render again: copy render.js (../planets) and backdrop.webp next to these files, run python -I artsrv.py (serves this folder on
127.0.0.1:8765 and saves POST /save/<name> into out/), open http://127.0.0.1:8765/index.html in Edge or Chrome, F12, Console:
  await window.__makeAll(4)
-> out/<key>.jpg / .png (1024 x 1024, for Discord Developer Portal > Rich Presence > Art Assets) and out/preview_<key>.webp (168 px,
badges 64 px: the panel's preview, server/panel/ui/images/discord/<key>.webp).
