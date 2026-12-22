# Space World of Dark Age

## Added

### In the game

- **Custom map looks**: the build's custom maps and the Hermes Gate map have their own background, name at teleport and minimap; their planets and decor stay. A map with no background layer in the client (the Hermes Gate map) gets its picture on a backdrop of its own that follows the camera and the zoom.
- **Custom maps on the galaxy map**: the build's new maps are drawn as hexes on the star system map; their pictures load once per session.
- **Zoom**: the **+** / **−** keys and the mouse wheel zoom out and in, in 2D and 3D; name labels and the background stay correct.
- **Background covers the screen**: on every map and at every zoom the map's picture fills the whole screen. Near a map's edge the background's parallax used to slide the picture away until up to half the screen was black; now the picture stops at the screen's edge and moves on again once it covers the screen by itself. A picture smaller than the view is enlarged.
- **Autolock**: **Q** locks the nearest alien, Q again picks the next nearest; Q does nothing else.
- **Target HP / shield**: the HP and shield of the selected alien or bot show in the top message line, at most once a second and only when they change.
  - 8 December: **I** turns the line off and on again, like the panel's Interface > Target HP and shield in numbers; an on-screen line (in 8 languages) says which way it went.
- **Box vacuum**: **Z** turns it on, **X** turns it off; an on-screen message shows the state.
- **Slots from the world**: ship, drone (including design cells) and P.E.T. slot counts set in the World Editor show in the in-game hangar.
  - 8 December: a drone with more item slots than the client's row has cells for (Apis and Zeus have 4 in the Dark Age world, the row draws 2) gets the missing cells under its picture, and its row grows so they show whole. Before, the hangar stopped at the 3rd item, so the Apis's 3rd and 4th laser, its texts and designs and the whole Zeus row stayed empty.
- **Names and tooltips with your values**: ammo names show their damage in brackets, e.g. "RSB-75 (x7.5)" or "Hellstorm (6000)". Tooltips of ammo, rockets, launcher rockets, mines, CPUs, shield generators, P.E.T. gear and protocols, techs, formations and refinery ores show the world's numbers instead of the standard ones (68 items in the Dark Age world).
- **Ship, drone and P.E.T. descriptions with your slots**:
  - The shop's ship panel (lasers, generators, extras, ship modules, HP, speed, cargo) shows the server's own numbers for every ship and design. The client showed its own: e.g. 12 lasers / 14 generators for the Hammerclaw Plus, while the server gives 14 / 16 and the Dark Age world 18 / 18.
  - A ship, drone or the P.E.T. whose slots the world changed gets a line under its description with all its slots ("Slots in this world: Lasers 30 · Generators 30 · Extra slots 7 · …"), and a drone's own slot count in its text follows the world ("two slots" becomes "4 slots").
- **Assembly recipes**: the Assembly window shows the recipes as edited in the World Editor, with the build time the server really waits: the panel's Assembly waiting time applies (at 0 every build shows and takes 1 second).
- **Have / need numbers**: the have / need cells of Assembly, Upgrade (and its skip cost), Hyperforge and Xeno Resonator group numbers with dots, e.g. 999.999.999 instead of 999999999, and the text shrinks until every digit fits (it used to be cut off with "…"). An Assembly material above 2,147,483,647 per build shows its real need (the client's recipe stops at 2,147,483,647).
- **Euro jackpot and premium**: a jackpot row in the User window, updated as soon as euro is collected, and a premium countdown next to PREMIUM.
- **Hit points line in the Upgrade tab**: an item whose upgrade also raises the ship's HP (UGS-HP01: +0.1% per level) gets a second bonus line under the shield line, with the game's hit points icon and a tooltip; it follows the shield line's levels.
- **Copy names from chat**: clicking a name or avatar in chat copies the name to the clipboard.
- **Missing pictures and texts**:
  - The blue and red keys have their large pictures (they were white squares).
  - The Extra Gold Pass has the Gold Pass picture.
  - The Extra Gold Pass and Monthly Deluxe have a name and a description, written in the panel's language.
  - 5 December: an item the client has no picture for at all gets its picture from the panel (UGS-HP01: in the Assembly's Upgrade tab and the shop; the hangar uses the same item pictures).
  - An item the client has no code for shows the world's name on its shop tile and above the amount, and its kind under the name (for UGS-HP01: shield generator); they were empty.
  - The Upgrade tab offers the items the panel adds to an upgrade class.
  - 8 December: a P.E.T. above level 20 shows the level-20 look in its window. The client has P.E.T. pictures only for levels 0–20 and the server's P.E.T. goes up to 50, so the window's picture was empty.
- **GM window**: **Ctrl+Shift** opens it. It was brought back from an older client and works, with its data from the server and its commands, in clients 1.1.119 and 1.1.120 (since 8 December), although the client blocks it.
- **No refinery cap**:
  - Refinery (lab) upgrade counters go past 999,999 and, since 28 November, past 2,147,483,647: the client showed such an amount as a negative number ("-2.145.967.296"), now the real amount shows.
  - The refinery's numbers are grouped with dots.
  - The amount list's largest choice is all of the ore, up to 2,147,483,647 per action (it stopped at 214,748,364).
- **Numbers above 2,147,483,647**: shields, hit points and Skylab storage can be bigger than the client can hold. Their bars keep the right ratio, and the ship window's shield and nano hull, the P.E.T. window, the hangar's ship info and the Skylab storage show the real numbers, shrunk to fit their cell. A credits or uridium gain above 2,147,483,647 shows as one log line with the real amount.
- **Assembly amount**: the amount chosen in the Assembly window stays while the same recipe is selected, even when the window redraws.
- **Galaxy Gate window**: a small gold GG icon with the token count under "Extra energy", and a "Complete now" button between "Buy lives" and "Prepare to teleport".
- **Hermes Gate in the gate window**: a 12th button, "HERMES GATE", under the client's 11 gates.
  - It shows the Hermes Gate with its title, background and gate picture as the door. The door appears with the parts found, from 30% to fully visible, as the client has no part pictures for this gate.
  - Parts (of 264), waves (of 15), lives and multiplier come from the server, and the energy button builds the gate like the other gates.
  - The gate appears in the window only with the plugin installed.
- **Clan window**: a new clan window fully replaces the old one (see Clans).
  - 28 November: its numbers are grouped with dots (8.909.134.402), and "Members" shows the panel's clan size ("50 / 300"; it always said "/ 50").
- **Buff timers**: a small panel at the top left, under the menu bars, lists the buffs the game shows no timer for, each with its level and the time left, counted down every quarter second.
  - Buffs: Asmodeus Fervor ("3/5 · +48%"), and the Spaceball, Team Deathmatch and Capture the Beacon winner bonuses.
  - Effects on the ship: slowed −30%, frozen, accuracy loss, weakness −15%, poison, infection, invulnerable, speed limit or boost.
  - Good ones are green, bad ones red. The panel shows only while there is a buff, can be dragged with the mouse and keeps its place; open windows are drawn over it.
  - Panel: Interface > Buff timers.
- **Target window** (12 December): a window with the selected alien's, ship's or station's picture and name, and its hit points, shield and nano hull as bars with the numbers ("2.000 / 2.000", grouped with dots; a shield above 2,147,483,647 shows its real number).
  - The picture is the target's own 2D ship picture, turning about once every 4 s; an alien's name is red, any other target's name is light.
  - With nothing selected it says "Select a target" (since 13 December on two lines, in the middle of the empty picture square).
  - Drag it by its title. Since 15 December its × folds it into its own crosshair icon at the bottom of the icon column at the left edge, like the game's windows: a click on the icon opens it again and another closes it. A closed window stays closed after a jump, a new login or a restart until its icon opens it.
  - The message line on **I** stays as it is.
  - Panel: Interface > Target window (off: no window and no icon).
- **Log tab and gains bar** (12 December): a tab at the top centre, under the menu icons.
  - The credits, uridium, experience, honor, ores and items you gain add up in it as chips with the game's own icons, counting up, with a small falling "+N" for every further gain; 4 s after the last gain the bar fades and starts again.
  - "Log N" counts the lines you have not seen. A click opens the log (up to 200 lines, each with its time; gains of the same moment in one row with their icons; the mouse wheel scrolls it), another click closes it.
  - The first line after a login welcomes you to the build. A big message in the middle of the screen goes into the log without showing again in the tab. The game's own log window stays as it was.
  - 13 December: the game's own message lines at the top centre move down below the tab (and below the open log). The target line of **I** shows only on the screen, not in the log.
  - 13 December: while the bar shows, the game's own lines for the same gains (uridium, ammunition, extra energy, ores …) are left out, as they are in the bar and the log; every other message line shows as before. Interface > Gain lines on screen brings them back, and with the bar switched off they always show.
  - Drag it by the tab. Panel: Interface > Log and gains bar.
- **Background ships and battles** (12 December): the 2D view has life far behind the play area.
  - The map's aliens drift slowly, pilots of the three companies fly past, squads of two companies fight each other or attack an alien with their lasers (MMO red, EIC blue, VRU green) and explosions, and now and then there is an explosion in the distance.
  - Everything is drawn with the game's own ship pictures, lasers and explosions, smaller and hazier with distance, and moves with the background's parallax and the zoom.
  - It is only a picture: nothing in it can be clicked and nothing shows on the minimap.
  - Not in gates or instances; on 4-1 to 4-4 only pilots.
  - It thins out by itself with many ships around you or when the game runs slowly.
  - The backdrop of a map without a background layer (the Hermes Gate map) now stands behind the map's planets and these ships.
  - Panel: Interface > Background ships, Background battles, Background life (calm, normal, busy).
- **P.E.T. kamikaze key**: **F** switches the P.E.T. to its Kamikaze gear like the P.E.T. window's button, and launches the P.E.T. first if it is in the hangar.
  - The key can also be K, G, B, N, V, M, T or off: Interface > P.E.T. kamikaze key. These letters are free in the game's key bindings.
  - The G-KK1 gear must be fitted. The key does nothing while you type in a text field or with Ctrl / Shift / Alt held.
  - F is the game's own key for the performance monitor (an FPS overlay, a debug tool). While F is the kamikaze key, the monitor moves to **G** at login (the key bindings in your save stay as they are), and whichever key is the kamikaze key never toggles the monitor.
- **Group window in columns**: the group window lists its members in two columns (or three, or one like the game: Interface > Group window), so a big group stays low on the screen: 11 members take 6 rows. The window is widened by a column.
  - 28 November: a long name stays on one line, made smaller (12 pt down to 7, then "…"), instead of wrapping over the member's bars.
- **Event score box folds**: a click on the title of the event score box (INFILTRATION, Sector Control, Team Deathmatch) folds it to its title; a second click opens it again. A drag still moves it, and the choice is kept for the next event and session. The client's own fold (a click on the first row) only hid the EIC and VRU rows.
- **EMP, Smart Bomb and Insta-Shield look**: each can be drawn as the 2D mode's effect (the old, classic one) or the 3D mode's, whatever graphics mode you play in: Interface > EMP effect / Smart Bomb effect / Insta-Shield effect (as the graphics mode, old (2D), new (3D)). Changes apply in the running game.
  - EMP: blue rings (2D) or lightning over the ship (3D).
  - Insta-Shield: a dark swirl with a hexagon ring (2D) or a glowing hexagon sphere (3D).
  - Smart Bomb: the client's two looks are almost the same short flash, so old (2D) also draws the old blast wave: a fiery ring with a white shock front runs out from the bomber to the bomb's reach (600) in 0.75 s, over the client's flash.
- **Reactors**: the reactor animation on the map, and a Reactors window (reactors, research, shop, log) opened from the top menu; its text scales with the window.
  - 28 November: a selected reactor's HP and shield bars stand just above its picture (the client put them over the middle of the picture).
- **Event Center**: a window with the H.I.T.A.C. Generator and the Spaceball Fanshop, opened from the top menu.
- **Top-menu icons**: the new Reactors and Event Center items use the same background as the other menu items.
- **Mode and event windows in a column** (13 December): the top menu's icons for the mode and event windows (Voyagers, Trinity Trials, Expedition, Eternal Blacklight, Rogue-Lite and the events that run) stand in a column at the screen's left edge under the menu, top to bottom in their old order, instead of at the end of its second row; clicks, tooltips, red dots and counters work as before. With the menu turned vertical (its rotate button) the game's own layout stays. The buff timers panel now stands to the right of the column.
- **The plugin's languages** (6 December): the plugin's own windows and lines (clan window, Reactors, Event Center, gate tokens, Hermes Gate, jackpot row) speak the client's language: English, Russian, Turkish, German, Spanish, French, Polish and Portuguese, with time units per language (4T 3Std, 4j 3h …).
- **Dispatch window**: the GATE (teleport) tab is removed.
  - 28 November: a closed window no longer leaves the warning "the GATE tab could not be hidden" in the log (it came after the Expedition window was closed).
- **No squares in the new windows**: the new windows fall back to a font with Cyrillic letters, so there are no squares.
- **Russian letters in client fonts**: client fonts that lack some Russian letters take them from a complete client font. Trinity Trials showed "□егко" and "□ксперт".
- **Nicknames without squares**: letters no client font has are drawn with the client's own letters: superscript letters (ᵀᴹ, ᴿᵃᵀᶜᴴᵉᴸ) as the plain letter at 62%, raised like ™; small capitals (ᴀʙᴄ) as the capital at 80%; a few decorations of bot names (Ƭ, Λ, Ł, Š, ㅤ …) as a similar letter. A client font that has the letter still draws it itself.
  - 28 November: these letters come from a font made of the complete client font's own glyphs, the last fallback of every client font, so every text shows them: the group window (bot names like "ᴄʜɪᴄᴄᴏ" were squares there), clan, log, chat and the names over ships.
- **Clickable aliens**: aliens the client made unclickable, such as -=[ Command Freighter ]=- on 7-2, can be selected.
- **Battle station targets**: **Ctrl** attacks a selected Clan Battle Station module, and its HP and shield bars show and follow the damage.
- **No red frame**: the red warning frame (low hull, radiation) is not drawn. It used to stay on screen as red stripes along the left and top edges.
- **Omega AutoTactic window**: opens only from its menu icon or **F12**, no longer by itself.
  - 28 November: when the client puts it on screen by itself (about a minute after a login), it is switched off at once; its icon opens and closes it as usual.
  - 13 December: the client's reaction to the server's Omega answer and its restore at a map change can no longer open it. They had started a loop with the server: up to hundreds of openings a second, with the icon flickering.
- **Client debug log** (13 December): the client's own debug lines (one for every ship, missile, drone and box it creates or removes: about 40,000 lines and 50 MB an hour in a 500-bot battle, hundreds in one frame in a crowd) are no longer written. Warnings and errors still are, except the missing-letter warnings for bot names and clan tags with a letter no game font has. Panel: Developer > Client debug log brings them back.
- **Euro in the shop total**: a product priced in euro shows € in the total (it showed "URI").
- **No booster subscription**: the booster "Subscribe" / "Cancel subscription" button is gone.
- **Upgrades to level 30**: the Assembly's Upgrade tab goes up to level 30, with the world's prices in credits or uridium and its materials. The time shown follows the panel's upgrade waiting time (at 0: 1 second per step). A step above 2,147,483,647 (more than the client can hold) shows its real amount in the need cell, and the server charges the real amount.
- **Item pictures for the panel**: the plugin saves all of the game's item icons so the panel can show them.
- **Quest texts**: quests show their titles and descriptions, the build's new quests included.
  - 6 December: a quest written in Russian shows its text in the client's language (English for a language without one).
- **Test helpers**: automatic checks used to test the build, and a one-time "Start" on the launch screen. They act only when a test switches them on and change nothing in the game otherwise.
- **Pilot profile in the dossier** (18 December): the game's edit-profile window shows its date of birth, gender, country, city, interests and contact rows again and saves them; the pilot dossier shows them, with the age counted from the date of birth. The same fields are on the save card in the panel ("Pilot profile"), also while the game runs. Bots have their own country, city, age and interests.
- **Avatars up to 4096 × 4096** (18 December): Browse in the game's edit-profile window and "Pilot profile" on the panel's save card take a picture up to 4096 × 4096 pixels and 10 MB (PNG or JPG in the game; also GIF, WebP and BMP in the panel). The original is kept with the save; a copy cut to the dossier's frame shows in the dossier, chat and mail.
- **Address a pilot from the chat** (18 December): click a pilot's name in a chat message and "Name, " is added to the end of the chat input (only once), the input gets the focus and the cursor jumps to the end, so you can write to that bot straight away; clicking the avatar still opens the player menu and copies the name.
- **Kill rewards in the Target window** (19 December): under the bars of the Target window you now see what destroying the selected alien gives you: credits, uridium, experience and honor with the game's own icons, the real amounts for your pilot (the active world's alien data, your boosters, formation, skills, event and panel multipliers and your share in a group). For an enemy pilot you see the experience and honor, for one of your own company the penalty in red. Switch: Game settings › Interface › Kill rewards in the Target window.

### New content

- **18 custom maps:** each with its own entry portal, entry level and space colour.
  - **Boss EIC A / Boss MMO A / Boss VRU A** (portal on 2-3 / 1-3 / 3-3, entry level 7): an asteroid ring with the company's homebase inside the nebula; light blue / red / green.
  - **Boss EIC B / Boss MMO B / Boss VRU B** (portal on 2-4 / 1-4 / 3-4, entry level 8): a giant rock under a sun among sea mines and asteroids; blue / red-orange / green.
  - **Big Boss** (portals on 1-5, 2-5 and 3-5, entry level 17): red-orange, a black-hole portal under lightning, in the spirit of the Zeta gate.
  - **Proxima** (portal on Big Boss, entry level 18): red, two planets joined by red lightning.
  - **Infernal** (portal on Proxima, entry level 19): orange, burning dust, a sun, a planet and wrecks.
  - **Frost World EIC / MMO / VRU** (portal on 2-7 / 1-7 / 3-7, entry level 19): a crystal citadel; light blue / red-orange / green (VRU's made darker).
  - **Dark Frost EIC / MMO / VRU** (portal on the same company's Frost World, entry level 20): a crystal field; blue / dark red / dark green.
  - **7-1, 7-2, 7-3** (4-4 → 7-1 → 7-2 → 7-3, entry levels 21 / 22 / 23): purple; a nebula arc with planets / a nebula with a planet / a black hole with lightning and asteroids.
  - The maps are in the Dark Age world and in the World Editor's standard draft; the standard world itself has none.
  - **Backgrounds** (6 December): each map has a painted background that no map of the game shows (Boss B aside, see below), so no custom map looks like one you know. Each picture is tinted to its map's colour and sharpened, and the map's hexagon on the galaxy map is cut from it. They replace the first pictures (9 and 11 November), which were drawn from noise and looked blurred. The Hermes Gate map keeps its own painted picture. The stations, planets and asteroids of the game map a custom map is built on stay in front of the picture (for example the WarGame stations on Frost World / Dark Frost EIC and on 7-1 to 7-3).
  - **Company colours** (6 December): EIC's maps are light blue or blue, MMO's red (Frost World MMO red-orange), VRU's green or yellow-green. The three Boss A maps share one asteroid ring and the three Boss B maps one picture (the giant rock under a sun), each in its company's colour.
  - **Homebases in the Boss A rings:** each company's homebase sits in the middle of its ring, inside the nebula: it takes the nebula's colour, is darker than the nebula around it and has the nebula's light over it as haze.
  - **No borrowed looks:** every picture was compared with all 96 maps of the game. Five that repeated a known map were replaced: Proxima's (the "???" map with the cubes), Big Boss's (2-BL), Boss VRU B's (1-BL), Boss VRU A's (Devolarium's star) and Boss MMO B's (the look of the 5-x maps). Boss MMO A's was replaced too, as it repeated 7-1's picture in another colour. Only the Boss B picture matches a game map, on purpose: it is the 2-BL painting, recoloured.
  - Mode exit portals that led to X-1 were removed from these maps.
- **Dark Age world content:**
  - The aliens of 2-1 to 2-8 were copied to the 1-x and 3-x maps.
  - Quests were matched to the aliens and ores on each map, and 18 new clean-up quests were added for the new maps.
- **Leonov bonus:** works on the Boss A and Boss B maps of your own company, as on the home maps.
- **Ghost Attack:** takes the place of the "NPC blast" tech. It deals 75,000 hull damage per second for 10 seconds to every alien within 5,000, has a 2-minute cooldown and is sold for 5 € of euro jackpot.
- **Xeno Resonator** (client 1.1.119): works on the server, with its window, inventory, upgrade, effects and slots, the drive field, recycling and synthesis tabs, and a top-menu item. On client 1.1.117 it falls back cleanly.
- **New 1.1.119 content:**
  - The 34 new client items can be given and edited in the World Editor.
  - The 4 new designs appear in the Designs section.
  - Erebus has capacity 5 and deals ×3.5 damage to Black Light aliens.
- **New 1.1.120 content** (8 December):
  - **63 items** in the World Editor's lists, with the client's own data: the Midas cannons (C, UC, R, EP, MA, LEG, UL and 15 ship UL-Midas) with their energies, the MR-A01 to MR-A06 cannon shields, the AUS slugs, Neon Prism, the P.E.T. Neon Centurion design and 12 ship designs (Neon, Frost, Citadel Plus Blaze, Orcus Bday Riot), plus Mimesis Empyrian and the Phase-Lock Chip, missing from the lists since 1.1.119.
  - They can be put in the shop and given as rewards (except the Phase-Lock Chip, which the server does not use).
  - **Midas cannons in combat** (Aurum, the fourth particle element):
    - Base damage from the client: C 4,980, UC 9,960, R 11,952, EP 13,944, MA 23,904, LEG 35,856, UL and ship UL 49,800. A ship UL on its own ship gets +5% to +60% depending on the ship (the client's own numbers).
    - AUS slugs: ×4 to ×1.
    - MR-A breakers with the client's defense: 80, 240, 480, 960, 1,120 and 1,280 (twice MR-C's).
    - Aurum attributes under the client's names.
    - A Midas table in Synthesis: the same recipes and costs as Helios, Energy-Midas for the ship cannons.
    - The client shows the Midas shot and a gold burst but has no text for the skill's effect. In this build a hit has a 20% chance of a second hit dealing 40% of its damage.
- **Reactors:**
  - **Types:** XENO-R01, SEP-R01 and OSM-R01 mine Xenomit, Seprom and Osmium, also while you are offline.
  - **Buying:** order with delivery or buy at once; cargo generators in 5 slots.
  - **Growth:** levels 1–20, six research lines, repair and upgrade.
  - **Placing:** within 250 of your ship on allowed maps; collect into the cargo.
  - **Combat:** reactors shoot at attackers. Bots' reactors can be destroyed for loot, and enemy bots attack yours. Since 28 November a reactor's range (1,000) grows with the panel's laser weapon range, so it reaches as far as the pilot's lasers (lasers at ×1.6 = 1,120: reactor 1,600); before, the pilot outranged it. A selected reactor shows its HP and shield bars just above its picture (they sat over its middle).
  - **Bots' reactors** stand only on maps where a bot has reached the level the type needs (XENO 23, SEP 24, OSM 25). No current bot has, so for now the maps have none.
  - **Waiting times:** follow the "Reactors" multiplier in the Timers settings.
- **H.I.T.A.C. Generator and Spaceball Fanshop:** both open in the in-game Event Center, on the panel's Event Center page and in the World Editor.
  - **H.I.T.A.C. Generator:** tickets drop from the H.I.T.A.C. mothership.
  - **Spaceball Fanshop:** coins come from Spaceball goals.
- **Spaceball goals:**
  - 30 goal boxes (coins, uridium, credits and ammo) on top of the 7 prize boxes.
  - The winning company's bonus can be any of 12 bonuses for a set number of hours.
- **Galaxy Gate auto-complete tokens (GGEU):**
  - A token completes a built gate at once with its full rewards, EP and honor included.
  - It works only after you have completed that gate once yourself.
  - Sold for 10 € of euro jackpot.
  - Used from the panel's Galaxy Gates page or from the in-game gate window.
- **Enemy-summoning CPUs:** all 9 were checked.
  - They work on every map except X-1, X-2 and (since 9 December) the PvP maps 4-1 to 4-4, and not inside a gate. The CPUs that open a teleport work as before.
  - The Frozen Portal CPU got its data (X-3 to X-8, 60-second cooldown).
  - The Bountiful CPU works at any time.
  - A refused use shows the reason on screen: cooldown, wrong map or event not running.
- **Hermes Gate:**
  - **Where:** the game's Galaxy Gates window has a fixed set of 11 gates, so the Hermes Gate was first built on the panel's **Galaxy Gates** page, which still works. Since 28 November the plugin adds a 12th button for it to the game's own window, where it is built with energy like the other gates.
  - **Building:** 264 parts from the generator, which spends free energy first and then uridium; duplicates raise the multiplier.
  - **Playing:** "Prepare jump" opens its portal next to your base in X-1. The gate plays on its own map with its own name and background: 15 waves, 5 lives, at any pilot level (since 18 December).
  - **Rewards:** EP, honor, credits, uridium, UCB-100 and RSB-75, log disks, Schism and red booty keys. Lucky rewards: LF-5 (50%), the Hermes drone design (33%), and the SG3N-B03 shield when neither of those comes.
  - Quests that ask for gate completions count it.
- **Quests from level 20:**
  - 86 quests for levels 20–28, with their own titles and descriptions in Russian.
  - Their conditions use the client's own types: kill, damage, travel in radiation, collect, salvage, sell ore, visit a spot, use ammo, complete gates, no death, time limits.
  - Adapted to the Dark Age world: an alien or map the world does not have is replaced by the nearest one or dropped, and a reward item the server does not have is replaced.
  - Since 6 December a client in another language gets them in its own: the panel translates their Russian lines (the level line, kill / collect / sell / damage / visit / time conditions, maps, ores) into the other seven languages when you start the game with PLAY. The same goes for the Dark Age world's clean-up quests.
  - Since 13 December the 11 level-27 quests that had another name are called **Dark-Age** ("Dark-Age Far Lands", "Start Dark-Age Run", "Dark-Age D-Day" and so on).
- **Orcus Carbonite drone design** (20 December): the client's Carbonite Orcus drone look, missing from the server's item data since client 1.1.120, can now be given, sold and worn (new-item detection above).
- **Aliens on the Star system map** (20 December): pointing at a map in the Star system window shows the aliens that really live there in this world and how many of each (with the Alien count settings); the world's new maps now have this tooltip too, and the PvP maps 4-1 to 4-4 say that there are no aliens.

### Languages

- **Server messages in your language** (6 December): the messages this build adds come in the client's language (the one it logs in with) in the panel's eight languages (English, Russian, Turkish, German, Spanish, French, Polish and Portuguese), and in English for any other. This covers the euro shortage, the Hermes Gate's completion, lives and loss, the world boss Dreadfyre's buffs, the summoning CPUs, the target and box-vacuum lines, the Reactors window and its messages (resource and research names too), and the Event Center's messages and ticket names. Before, they were in Russian or English only.
- **Plugin texts, quests and the panel** (6 December): also in all eight languages. The plugin's own texts and the quests follow the client's language; every panel text exists in all eight.

### Ship and combat

- **Friendly fire:** players and bots of your own company and of allied clans (alliance or non-aggression pact) can be attacked again.
  - Not on X-1 and X-2 (1-1, 1-2, 2-1, 2-2, 3-1, 3-2).
  - Never your own clan or your group.
  - An allied bot fights back only when you have attacked it in the last 60 seconds.
  - Same-company reactors can be attacked under the same rule.
- **Emperors on the minimap:** Emperors (-=[ Emperor … ]=-) are always shown on the minimap, at any distance.
- **P.E.T. levels:** up to 50; before, they stopped at 20.
- **View range and weapon range:** panel settings with fine-tuning rows. The values are shown in game units, not as ×1 / ×2.
- **Box vacuum** (Z on, X off in the game):
  - **What it collects:** bonus boxes, resource boxes (Scrapium, Mucosum …), cargo you may take (your own, your group's or nobody's) and every event drop opened by touch: Spaceball, H.I.T.A.C., Chromin, map events, boss chests, Vortex coins, Plutus' Experiments, world-boss buffs and Galactic Strife crates.
  - **What it leaves:** boxes opened with a key (booty, Echo chests, Apotheosis booty). The ship opens those by standing on them.
  - **How much:** up to 30 boxes per pass, within the vacuum radius.
- **Booty chests:**
  - The opening time is set in the World Editor in tenths of a second; the Dark Age world uses 0.5 s instead of 3 s.
  - Each booty box can drop on the maps only during its event or all the time.
- **CBO-100:** also restores hull, not only shield, when firing at aliens.
- **Refinery (lab):** the server's 1,000,000 cap on upgrade charges is gone, and so is the client's 999,999 cap. Since 28 November a part holds up to 10<sup>15</sup> (it stopped at 2,147,483,647).
- **No 2.14 billion cap on amounts** (28 November): amounts now go up to 10<sup>15</sup>.
  - **No longer capped:** rewards of aliens, gates, boxes and events, shop and auction prices, item counts, quest targets, reactor capacity and HP, bot rewards, Assembly amounts and the save editor's item, ore and ammo counts. Credits, uridium, EP, honor, item amounts and ore counts are 64-bit numbers in the profile and in the client.
  - **Later the same day:** the shields of your ship, aliens, Clan Battle Station modules and reactors, those modules' HP, the Skylab storage (with the storage multiplier), service prices (P.E.T., Skylab, warp) and ore prices lost their cap on the server too, and the Skylab auto-build can keep up to 10<sup>15</sup> credits (2,000,000,000 before).
  - **Big numbers in the client:** the client keeps shields, module HP and the storage in 32-bit fields, so the server sends them scaled (the bars keep their ratio) and the plugin shows the real numbers. A credits or uridium gain over 2,147,483,647 shows as one log line with the real amount (as up to 5 lines that add up to it in a client without the plugin; EP and honor lines were never cut).
  - **Prices:** the panel's own limits keep a service price at most about 1.2 billion and an ore price about 60 million, so the client's 32-bit price fields are never reached.
  - **Still capped by the client:** 2,147,483,647 per action when refining, selling ore or moving it from the Skylab, and the damage number of a single hit.
- **Galaxy Gates:** aliens hiding in a corner first stopped regenerating their hull (only their shield). Since 28 November gate aliens do not regenerate at all (no HP, no shield refill, no Cubikon-like regeneration) in Galaxy Gates, event gates and mode waves, and neither do the raiders of a Clan Battle Station.
- **Cloak:** after login and map changes your cloaked ship now shows as cloaked to you too, not only your P.E.T.
- **Energy Leech with every laser ammo but SAB-50** (28 November): the tech's 10% HP transfer worked only with LCB-10, MCB-25, MCB-50 and UCB-100. Now it works with every laser ammo (A-BL, PIB-100, EMAA-20, IDB-125, JOB-100, RB-214, SBL-100, VB-142, RSB-75, RCB-140, CBO-100, the Spacecup ammo) except SAB-50, which deals shield damage only.
- **Buff timers, P.E.T. kamikaze key, effect looks** (28 November): a panel with the time left on buffs the game shows no timer for, a key (F by default) that switches the P.E.T. to its Kamikaze gear, and a choice of the 2D or 3D look for EMP, Smart Bomb and Insta-Shield; all three are set in the panel under Interface.
- **Singularity on clan bases** (4 December): Venom's and Cyborg's Singularity can target a Clan Battle Station module you may attack (centre or satellite, within the ability's reach).
  - The poison hits the module's hull once a second with the same values as on an alien (Venom 1,500 rising by 200, Cyborg 6,900 rising by 300), shows a damage number and the module's HP bar, and ends with the ability. Cyborg's still ends when you click another target, a module too.
  - A module you may not attack (own clan, same company, a protecting deflector) refuses it with the game's own message.
  - The client draws Singularity's swirl only on ships, so a module shows the numbers and the bar.
- **Heal numbers on your own ship** (4 December): every HP or shield gain shows as a rising "+amount", HP in green and shield in blue (the client's own heal line).
  - **New:** Energy Leech (one number per shot, together with CBO-100's hull leech), the shield drained by SAB-50 and CBO-100 from aliens, Clan Battle Station modules and players, SAR / CBR / PIR launcher rockets and SR-5, Orcus' Assimilate, Pusat Plus' Stim Barrier, the World Boss healing beacon and Dreadfyre boxes, the Astral boss heal, a P.E.T.'s Friendly Sacrifice and Aegis' shield repair on group members.
  - **Already shown before:** repair bot, Solace, Aegis / Hammerclaw repairs, Backup Shield, Battle Repair Bot, instant repair, P.E.T. repair, mimesis chest, LoW and Sector Control repairs.
  - The shield's own refill over time (and Diamond's) shows no number, as in the game.
- **Mines and the nano hull** (4 December): ACM-01, DDM-01, IM-01 and Curcubitor's mine take the hull part of their damage from the nano hull first, then from HP, like every other damage. ACM-01 and IM-01 still never destroy a ship on their own.
- **Portal lock in PvP** (19 December): on the war maps 4-1 to 4-5 a ship hit by a player or a bot cannot jump through a portal or with a jump CPU until 15 s pass without such a hit. Bots under fire no longer escape through the portal: they fight back or flee on the map. The 4-5 portals to the pirate maps stay open. The time is the new Game Setting 'Portal lock after PvP damage' (0 = off). A bot under the lock also does not start a gate, mode or match run that would take it off the map.
- **Erebus in the Upgrade tab** (19 December): the Erebus rocket launcher now appears in the Assembly window's Upgrade tab with its own upgrade class (22,000 uridium x level, +1.5% rocket damage per level up to level 30, applied in battle), and the SG3N-A03 shield generator can be upgraded together with SG3N-A01/A02. Midas cannons and MR-A breakers were already upgradable and appear in the tab once owned.
- **Fire follows the clicked alien** (19 December): while your lasers fire at an alien, a click on another alien moves the fire to it at once, and for 4 s after a kill a click on the next alien starts the fire, with no Ctrl. Game Settings > Combat and aliens: Fire moves to the clicked alien (on) and Fire on the next alien after a kill (4 s, 0 = off). Players, bots and your own company still need Ctrl.
- **IDB-125: a flat x15** (19 December): IDB-125 now deals x15 laser damage on every shot, against aliens and players, from the first shot. The old ramp (x1 rising to x6, back to x1 after 3 s) is gone. The ramp used to override the World Editor's damage, so the world's x15 never applied, and the item text read "x15, rises to x6, resets to x15". The game and the panel now show "Laser damage x15 on every shot". Bots fire the IDB-125 they win in gates at players and at aliens that take long to kill.
- **Q locks the nearest target, and the next after a kill** (20 December): Q locks the nearest alien or enemy ship (bot or pilot of another company, or of a clan at war) and, pressed again, the next one; never your own company where it may not be attacked, your clan, group, allies or a ship in a safe zone. When the target you fire at is destroyed (also by someone else), the nearest next target within 1,000 units is locked and fired at at once, with no Ctrl, until nothing is left in range. Game Settings > Combat and aliens: Q locks enemy ships too, Lock the next target after a kill, Auto-lock range after a kill. Not while Auto Mode or Omega runs.

### Economy

- **Euro jackpot**:
  - Bonus boxes give euro cents; their chance and amount are settings.
  - The full Uridium Bank costs 10 € (half full: 5 €).
  - Shop items can be priced in euro (unit "€").
  - Euro can be a reward in boxes, set in the World Editor.
- **Auction**:
  - An outbid bid loses 50% at once, for players and bots alike.
  - Bots bid more aggressively and may raise a bid up to 10,000% (×100) of the lot's price.
  - Bots bid only in the last 10 minutes of a lot's hour, day or week (9 December); before, they bid from its first minute.
  - **End times in the panel** (15 December): the end times of the hourly, daily and weekly lots are set in Game settings > Auction, shown in your computer's time (the game's own: minute 30, 22:30 UTC, Sunday 22:30 UTC). A change applies at once: bids already placed stay in the running period, which ends at the new time, and nothing is refunded or lost.
  - Auto-bid has an "Off" button.
- **Premium**:
  - The panel's premium switch is respected.
  - Daily, weekly and monthly premium items activate at once.
  - The client is told about every premium change.
  - A countdown shows in the User window.
- **Skylab auto-build**: modules are built and upgraded automatically, keeping a minimum amount of credits. Set up in the settings and on the Skylab page.
- **Selling**:
  - All ammo and whole extras tabs can be sold from the panel's Hangar.
  - Special ammo without a price sells for 1,000 credits each.
- **Shop quantity box**: every product that can be bought more than once has the "Quantity" box with 5 / 20 / MAX; before, only some had it. Products you can own only once still have none: ships, designs, drones, levelled P.E.T. gear, once-only packages, N.O.V.A. captains and packages with a unique item.
- **Item upgrades up to level 30**:
  - Every upgrade class of the Assembly's Upgrade tab has a currency (credits or uridium), the price and time of level 1, and optional materials.
  - Level n costs n × the price and n × each material, and takes n × the time. The panel's upgrade waiting-time multiplier still applies, and since 28 November the client shows the waited time too (at 0: 1 second per step).
  - Prices per level step: LF-3 2,151,000 credits, LF-4 7,500 uridium, LF-5 110,100 uridium, and so on.
  - The client shows the same steps and prices, up to level 30. Since 28 November a step may cost more than 2,147,483,647 (up to 10<sup>15</sup> per step in the World Editor): the server charges the real amount, and the Upgrade tab shows it.
  - The upgrade classes are edited in the World Editor's new **Upgrades** section.
  - Since 5 December the UGS-HP01 shield generator can be upgraded too; the client's own upgrade classes left it out. It is upgraded like LF-5, in LF-5's class (class 6): step 1 costs 110,100 uridium, step n costs n × that. The Upgrade tab lists it with its picture. Each level gives +1.0% shield and +0.1% to the ship's maximum HP (set in World Editor > Weapons); the Upgrade tab shows both, the HP line with the game's own hit points icon.
- **UGS-HP01 shield generator** (5 December):
  - 30,000 shield and 80% absorption. Each one fitted, on the ship or on a drone, adds 10% of the ship's base maximum HP, +0.1% more per upgrade level of that generator (12.9% at level 30). The HP bonus is set in World Editor > Weapons.
  - The client had its data but no picture, name or text. The panel and the game now show a picture made from the item's original artwork, the name UGS-HP01 and a full description with the world's values, in the panel's language.
  - Sold in the shop's Generators tab for **5,000 € of the bonus-box euro jackpot per generator** (the price and currency can be changed in World Editor > Shop), and still at the auction. The shop draws it like SG3N-B03, its template (the editor's new Template field), with the same emblem as the other top shield generators.
  - The shop's multipliers and Shop Discount do not apply to euro prices. Without enough euro the purchase is refused with "Not enough euro: … Euro comes from bonus boxes."
- **Assembly times**: the times the Assembly window shows follow the panel's Assembly waiting time, as the server waits them (at 0: 1 second for every recipe).
- **Booster subscriptions are gone**: the shop no longer offers them, the button is hidden in the client, and a subscription in a save ends.
- **EP and honor bonuses on quests and gates** (28 November): quest rewards and Galaxy Gate / event gate completions get the same EP and honor bonuses as an alien kill: boosters, ship modules (SPC-XP), formations, designs, skills and CBS boosters. Before, a quest counted only the CBS boosters (a 20,000,000 EP quest at ×5 with a +70% booster and a +20% module gave 100,000,000; now it gives 190,000,000), and a gate only the gate EP bonus and the CBS boosters. A Dispatch completion still gets no bonus (it is not played); the panel's reward list matches.
- **Shop caps per purchase**: the game's own caps are gone (200 in the extras tab, 30 for boosters, generators and lasers).
  - Boosters, resources and ammo: any quantity the money affords.
  - Equipment (lasers, generators, CPUs, repair bots …): up to 1,000 per purchase. Each piece is an item of its own, and tens of thousands at once would hang the client.
  - Only truly limited products keep their limit: Luminaflux Alloy and the Echo keys.
- **Monthly Deluxe for the euro jackpot** (18 December): the VIP pack of the month is bought with the euro jackpot (the € in the Pilot window). Its Buy button shows the price and opens the shop on the pack. The price is a Game Setting, "Monthly Deluxe price" (Economy, 10 € by default, the same in every world). The pack lasts 30 days with one login reward a day, claimed on its own day; buying it again while it runs adds 30 days at once (up to 100 years).
- **Disassembly returns** (18 December): the Assembly window's Disassembly tab lists every unequipped item it can take apart, upgraded or not, and shows what each one gives back. An item taken apart gives back half of the resources of its own Assembly recipe and its class's upgrade material (an LF-3: a High-frequency Cable and an Axion Beam Regulator); an upgraded item also gives back 40% of what its upgrades cost, minus the game's own fee, and nothing for upgrades made while Free Assembly was on. Game settings > Economy: **Disassembly of never-upgraded items** (on) and **Disassembly refund** (40%).
- **Extend button in the VIP pack of the month** (19 December): while the pack runs, its window shows "EXTEND · 10 €" under Claim (the price from Game Settings). It opens the shop on the pack like Buy does, with the same confirmation, and each pack bought adds 30 days. Before, the window hid Buy while a pack ran, so it could be extended only from the shop's Extras tab.

### Clans

- **New clan window**: a new in-game clan window fully replaces the old one. It can be moved and resized like the other windows, and it has:
  - **Members**: the member list, ranks and rights.
  - **Applications**: accept or decline buttons.
  - **Diplomacy**: alliance requests to accept or decline, and a list of all clans to propose an alliance or declare war.
  - **Clan life**: news, round mail, a change of company, leaving the clan and the clan info.
- **Clan logo**: a button changes it. Any image size is accepted (4K, for example) and resized automatically.
- **Treasury**:
  - No weekly payout limit.
  - A uridium tax of 0–5% next to the credit tax.
  - Payouts in uridium with a 20% fee; credit payouts keep their 10% fee.
- **Clan and group size** (28 November): the settings **Clan members** (5–300) and **Group members** (2–32) set the most players in one clan (the game's value: 50) and in one group (the game's value: 8). The clan size counts for your clan, rival and bot clans; lowering it removes nobody, a full clan just takes no new members. The game's group window grows with every member. The clan window and the panel's Bots > Clans tab show "members / size".
- **Clan bonus and clan upgrade points** (19 December): the clan window has a new BONUS tab. Four clan bonuses (shield, experience, honor, hull) go up 1 % per level to 10 % and are bought with the clan's uridium and clan upgrade points; every member gets them, bots too. The clan earns upgrade points from uridium donations and the uridium tax (1 point per 10 U), from its members' play (1 point per 1,000 EP) and from its battle stations (1 point per minute each).
- **Clan events** (19 December): the clan window has a new EVENT tab. Activating Demaner Escort (25,000 clan points) or Pirate Raid (5,000,000 uridium + 100,000 clan points) opens a portal next to your home base on your company's X-1; fly in and the event starts at once on its own map. Pirate Raid sends 4 waves of 40 pirates and then the 3 Stingers, Demaner Escort has 3 freighters with 12 escorts, all at full strength and with no invulnerable shield, for one pilot or a whole clan. Up to 50 clan members can be inside, and online clan bots join and fight beside you.
- **Clan events: 5 tries** (19 December): if you are destroyed during a clan event it is not lost: you have 5 tries and the event goes on from where it stopped (wave, destroyed freighters, the enemies left); the Demaner timer keeps running. Leaving the map or logging out keeps it waiting too, for up to 24 hours: a run nobody enters for a day is over and can be activated again. A bot destroyed inside comes back after its repair.
- **Clan event rewards for everyone** (19 December): a completed clan event pays its reward once to every member of the clan, bots and members who did not take part included (human members at their next login). The Event tab and the panel's Clans > Event page show the portal's map, the tries left, how many are inside and the reward list.

### Passes

- **Season Pass**:
  - Seasons last **7 days** by default instead of 90.
  - The length is edited right on its card on the panel's Events page and in the "Season Pass seasons" window.
  - A season that has already run longer ends, and its unclaimed rewards are credited to you.
- **Battle Pass**: its length is edited on its card on the panel's Events page.
- **Voyagers' Ascent and Trinity Trials passes**: their length is set in days.
  - **0** is the calendar month, as before.
  - **N** starts a new pass every N days from Monday 1 January 2024, so 7 means every Monday.
  - Changing the length keeps the running pass until the end of the current period.

### Auto Mode

- **Collecting**:
  - Booty boxes are collected and opened with a key or with the green auto-buy.
  - Mining also collects bonus boxes and cargo boxes; these options are on the Mining tab, not under Quests.
- **Quests**: the pilot is sent to the custom boss maps (Boss A, Boss B, Big Boss) instead of always to 4-5. Routes include the portals to the custom maps.
- **Galaxy Gates options**:
  - Jump into another ready gate on X-1 after a gate is done.
  - Complete gates in a circle: Alpha → Beta → Gamma → Delta → Epsilon → Zeta → Kappa → Lambda → Kronos → Hades.
- **Layout**: the left column scrolls, so the last tab is visible.
- **Omega: every ammo kind** (19 December): the Preparation tab of the Omega AutoTactic now lists every laser ammo and rocket the shop sells, including launcher rockets. That is 10 laser ammo kinds and 12 rockets today, plus event ammo while its event runs and World Editor products as they are added or taken off sale, instead of 4 and 6. Icons are in centred rows. A ticked kind is bought automatically as before (10,000 laser rounds when under 1,000, 500 rockets when under 100), and the choice is saved.
- **Omega through every gate** (19 December): Omega AutoTactic now plays every Galaxy Gate, Kuiper and Hermes included, and the event gates (Gauntlet of Plutus, Trial of Terrors, Quarantine Zone, Permafrost Fissure, The Breach, Birthday Gate, Compromising Invasion, Devolarium Attack) to the end. It destroys every wave, takes the portal to the next one and stays on from map to map. If the ship is destroyed in a gate, it is repaired at the base after a few seconds and goes back into the gate with Omega switched on again, while the gate has lives. A finished event gate takes it home. New Game Settings: "Omega in gates" (on by default) and "Omega's gate": switch Omega on at X-1 and the ship goes into the chosen prepared gate.
- **Omega in Kuiper and event gates** (19 December): Omega AutoTactic no longer stops at every map change in the Kuiper Gate and the event gates. It now takes their next wave's portal and attacks all their aliens, not only the ones picked in its list.
- **Omega circles its target** (19 December): Omega AutoTactic no longer backs away from the aliens it fights and drags them across the map. It flies round its target at about 350 units while firing, so the fight stays in one place. Fast ships circle wider, the circle stays inside the laser range and it turns back at the map edge. Game Setting 'Omega: circle distance' (Combat and aliens); 0 brings back the old way.
- **Auto Mode circles its target** (20 December): Auto Mode now flies round the alien it fights instead of backing away, so aliens are no longer dragged across the map. A new choice on the Auto Mode page (Combat): Circle the target (default), Keep distance (as before) or Stand and fire, with the circle distance (350 by default; a fast ship circles a little wider).

### Bots

- **Help and chat**:
  - Bot clanmates always answer help calls.
  - Bots can chat in Russian with the built-in model, and the INT7 pack was switched to Russian.
- **Shop**: bots buy everything:
  - World Editor items, packs, P.E.T.s and their items;
  - boosters and keys;
  - modules, particle cannons, singularity drives, lenses and breakers.
- **Visible P.E.T.s**: bots' P.E.T.s are shown in the game.
- **Names without squares** (13 December): bot names come mostly from real players' nicknames, and 115 of the 3,800 bots in the two bot packs had letters no game font has (Javanese ornaments ꧁꧂, Yi syllables, Cherokee and Canadian letters used as Latin ones, Latin letters with strokes, combining zigzags). They showed as squares over the ship and in the game's windows, with a warning in the client's log for each.
  - When the panel starts, every such name gets look-alike letters the game draws ("ᗰE᙭Iᑕᗩ" → "MEXICA", "꧁꧂18\~КăЯăŤ꧁꧂" → "«»18\~КăЯăŤ«»", "NotᎧImportant" → "NotɑImportant"). This works like a rename on the Bots page: the bot keeps its progress, and its clan, the contacts and the other bots' memories follow the new name. A name with nothing drawable left (only combining marks) gets a new one.
  - New names, from real players' nicknames or the name generator, and the clan tags bots choose for their clans use only letters the game draws. The Bots page refuses a name or a custom bot with other letters and says which ones (in 8 languages).
  - The letters the game draws are read from the client itself: the font it uses for names (38,917 letters) and the plugin's look-alike letters.
  - A bot clan founded earlier with such a tag (shown as "[□λŁ]" over its members' ships) also gets look-alike letters at the panel's start ("[GλŁ]"); a clan led by a player keeps its own tag. Names in history stay as they were stored (auction winners, clan news, mail and treasury log, station module owners), but the game and the clan window now show them with the bot's new name or with look-alike letters.
- **Bots buy and use the P.E.T.** (28 November): from level 8, a bot without a P.E.T. saves its uridium for one (50,000 U) before it saves for top gear; after that, its gears and protocols are ordinary buys. Its P.E.T. fires next to it at the same target, and the P.E.T.'s share of the damage (level, protocols, gears) counts in the bot's own hits, not only in its power. Before, the P.E.T. (+7% power) never won against cheaper buys: in the 3,000-bot pack only 28 of the 736 bots of level 8+ had one, none with a gear or protocol.
- **Revenge for a friendly kill** (28 November): a bot of your own company that you shoot down swears revenge in a whisper and hunts you for 30 minutes, even though you are of its company.
  - When it is weaker than you, it calls its friends first, then its clanmates: online bots of its company that can go hunting (PvP level, power), can reach your map and are not in your clan, until their combined power is 1.3× yours (at most 4 helpers).
  - They head for your map; the caller writes in the clan chat or whispers to them, and one helper answers.
  - The hunt comes before their other jobs and map events (but not before a gate or mode run). It ends when one of them destroys you (the killer tells you), after 30 minutes, or when bot PvP is off in the pack.
  - Never on X-1 / X-2, and not after an agreed duel. Chat lines in 8 languages; at most one whisper a minute to you.
- **Cargo**: bots collect their own cargo boxes.
- **Auction**: bots bid more aggressively, and they lose half of an outbid bid at once, like you. Since 9 December they bid only in the last 10 minutes of a lot's hour, day or week.
- **Events**:
  - **Spaceball**: every bot that can enter 4-4 joins.
  - **H.I.T.A.C.**: about 75% of the bots join.
  - **Other map events**: 60% join.
  - PvE events are chosen far more often.
- **Playing time**:
  - 14–16 hours online a day.
  - Around the clock while your Auto Mode is running.
  - They grind harder and rest less.
- **Top gear**:
  - From level 12, bots save up for top items: Mortifier LF-5 and LF-5, IgniDrive Prime, Grav-Lens Omega, MA-Nidhogg and LEG-Nidhogg, MR-C06, the SG3N-B03 shield and the Plus ships.
  - All 12 Plus ships are now in the shop.
- **Attitude toward you**: set in the panel for bots in your clan.
- **Respect for the top 3 ranks**:
  - **Team calls**: accepted almost always.
  - **Clan invites**: accepted if you hold the highest rank.
  - **Orders**: followed, e.g. hunting on 4-4 or alien hunts.
  - **1-on-1 duels**: accepted with another company if the bot flies at least a Goliath with full LF-3.
- **Performance**: a world with 3,000 bots and 80 online at levels 16–18 no longer lags.
  - Auction bids, clan lookups and the minute save no longer keep the world waiting.
  - The world's step takes 46 ms on average instead of 75, and 95% of steps take under 156 ms instead of 319.
- **Up to 500 bot ships on your map** (9 December): the Bots page's "Most shown as ships on your map" goes up to 500 (was 150).
  - Bots look only at the ships near them, the world no longer waits for the bots, and the server log and the Auto Mode status are written in the background.
  - After a server start, the bots appear in about 10 s instead of 45.
  - With 500 bot ships on one map, a world step takes 9–18 ms on average instead of 33–168 ms, and none takes over 100 ms (before: up to 0.75 s).
  - In the game: about 130 bot ships in view at view range ×3, 55–68 FPS.
  - Spaceball on 4-4 with 500 bots packed around the ball: the server keeps 6–7 steps a second (40 ms on average); the game gives about 44 FPS at view range ×1 (75 ships in view) and 16–24 FPS at ×3 (200–250 ships in view).
  - **60+ FPS with 500 bots** (9 December): in a crowd of 60+ ships, the plugin now switches off the ships and name plates far outside the screen and switches them back on before they come into view. The selected target always stays, and with few ships nothing changes. The same scene gives 91–108 FPS instead of 68–73 with about 60 ships in view, and 33–40 instead of 21–22 in a packed one.
  - Bots looking for loot skip the boxes out of their reach: a big fight leaves 100+ cargo boxes, and every bot used to go through all of them (a quarter of the server's step at Spaceball).
  - With these and the fix for piled-up alien helpers, Spaceball with 500 bots at view range ×3 holds 40–62 FPS over 10 minutes (100–260 ships in view; the densest moments at the ball are in the 40s) and 90–120 FPS with up to 60 ships in view; the server's step averages 34–52 ms.
  - **Long server steps** (13 December): with 500 bot ships, the server's step still took 100–750 ms several times a minute, and the game froze each time. Fixed:
    - the auction (every 5 s) no longer rebuilds all 3,000 bot profiles to read their bids; it reads the bids as they stand, with the same results as before;
    - the Clan Battle Stations (every second) no longer search every station slot for each module, about 800 times a second; a table built once a second finds them;
    - the server's full memory clean-up no longer goes through the whole loaded bot pack, so its pause went from 230–250 ms to 35–60 ms;
    - the profile's autosave (every 10 s) no longer keeps the profile locked while it writes to the disk (up to 200 ms);
    - rebuilding the bot directory (60–290 ms) for the bots and the group and contact lists now lets the server's step run.
  - The result in a still crowd of 500 bots (about 200 in view): the step averages 10 ms instead of 15–16, the slowest takes 193 ms instead of 630–750, and steps over 100 ms come 2.6 times a minute instead of 9; the game runs at 72–77 FPS instead of 68. At Spaceball with the bots fighting, steps over 100 ms come 7.9 times a minute instead of 10–19.
  - Two side effects of these changes were fixed the same day: when many automatic bids fire at once (the end of an hour, day or week), the auction read the bots' bids anew for each one and took longer than before; the bids are now kept for a second, and the hour's end takes 0.3 s instead of 0.6 s. And a bot directory rebuild could keep the server's step waiting up to 0.3 s longer for the clan or group lists; it no longer pauses while holding them. The auction gives the same results as before.
  - **Auto bids in one pass** (13 December): at a period's end, the auction's automatic bids went through one by one as if clicked, each time building the whole auction list, sending it to the game and checking all the player's other bids again. They now go through in one pass, with one list sent to the game at the end, and give the same bids, money, winners and history as before. The hour's end takes 0.07 s instead of 0.3 s, the day's end 0.13 s instead of 0.9 s, and Sunday 22:30 UTC (the week, day and hour ending together) 0.3 s instead of 2.2 s. Every credit spent or gained also worked out the whole event calendar to see whether Galaxy Trek was on; that is now checked once a second.
  - **The same scenes on 13 December** (after the freeze fixes): the packed crowd that gave 22.7 FPS on 9 December (33–40 with the switch-off) now gives 57–58 FPS with 200–250 ships in view and every name shown; a still crowd of about 200 ships in view gives 86–89 FPS, steady over 50 minutes; Spaceball with the bots fighting gives 61–65 FPS (was 40–62).
- **Bot play time in the bot editor** (18 December): the Personality tab shows a bot's real daily play time (14-16 hours by default; it used to show an old figure such as 4.1 hours) and lets you set it: Automatic or 1 to 24 hours (24 = around the clock), and when it plays (daytime, evening, night owl, all day). A set time is kept exactly, in one stretch at that time of day; a bot that logs out early comes back within a quarter of an hour.
- **Bots fight each other more** (18 December): enemy bots now attack each other about four times as readily on every map, the one you are on and the ones you do not see, and a bot that sees an enemy leaves a box for the fight. Game Settings > Combat and aliens > Bots fight each other sets how often: Rarely (as before), Often (default), Very often, All the time. Bots still never attack their own company, clan or allies, nor a bot in its safe zone.
- **Bots understand being addressed by name** (18 December): a bot addressed as "Name, ..." answers, also when its name has symbols, spaces or a clan tag; the words of a name no longer count as the message ("Noob Master, hi" is no insult and gets no moderator warning, "1v1-King, hi" no duel request), a shorter name inside a longer one is not addressed ("Dark" in "Dark Knight"), a clan order written as "Name, ..." goes to that bot only, and bot names in chat are read about 30 times faster.
- **Bots fight on the war maps** (19 December): on 4-1 to 4-5, bots now attack enemy bots in sight before aliens, and during the Spaceball on 4-4 before the ball. This applies on the map you are on and on the maps you do not see. The Game Setting Bots fight each other at Rarely keeps the old behaviour.
- **Bots repaired on the spot** (19 December): a bot that came back where it was destroyed could not be damaged for 10 seconds without showing why. Hits on it showed nothing but other pilots' "МИМО!", and its hit points kept rising while it was being shot at. Now it carries the invincibility look while protected, its protection ends as soon as it fires (as yours does), and it no longer heals while under fire.
- **EMP from bots** (19 December): when a bot's EMP breaks your lock, the game now says so ("Targeting device compromised by enemy EMP burst!") and tells you when you can select it again ("Targeting device back online"). Before, clicking that bot for those 3 seconds silently did nothing, so the bot looked unclickable.
- **Bots pay for Insta-Shield and Smart Bomb** (19 December): like the player, each use takes 10 ACM-01 mines and 100 Xenomit from the bot's own stock. Before, mines or Xenomit was enough, and in bot-vs-bot fights away from you the CPUs counted without anything being paid. Bots that own these CPUs now buy ACM-01 mines at the shop price.
- **Bots' EMP-01 checked** (19 December): every bot of the pack owns EMP-01 (the free Season Pass reward gives 5; booty boxes, quests and the shop give the rest). A bot takes one from its stock for each use, uses none without stock, and none when the pack's extras permission is off.
- **Bot restocking at your shop prices** (19 December): ammo, mines, EMP-01 and launcher rockets that bots buy now cost the Game Settings shop price, as they do for you.
- **Bots repair in the field only once** (19 December): a destroyed bot may come back where it died or at the nearest portal only once. Its next death within an hour, before it has repaired at its base, sends it to its company's home base: X-1, or its company's X-8 (1-8 / 2-8 / 3-8) after a death on 4-4 or another upper map at level 12 and above, as for players. Before, bots with enough uridium came back on the spot after every death.

### Panel

- **New look** (9–12 December): a new look for every page of the panel.
  - Newly drawn icons and pictures: every panel icon, the sidebar's page icons, the resource pictures, the company crests and the larger pictures for empty pages, the setup wizard and the bot modes.
  - The header shows a fleet, a hexagonal badge with the page's icon and a backdrop; the hangar shows the ship in its hangar bay.
  - A faint honeycomb pattern on the panel's plates (blue) and frame (green).
  - The credits (C) and uridium (U) symbols, in icons and stat tiles, are rendered pictures chosen for each size and the screen's scale, so they stay sharp.
  - The backdrop and the hangar bay are original renders made for this build; the World Editor's world covers use the backdrop too.
  - A new logo and new window and shortcut icons.
- **Name, shortcut and support card** (6 December):
  - The build's name, **Space World of Dark Age**, shows in the window title, the sidebar (a long name on two lines), the label above each page title, the setup wizard and its welcome page, notifications and the desktop shortcut.
  - Creating the desktop shortcut removes a shortcut under a different name only if it opens this copy's panel; another copy's shortcut stays.
  - The support card **COFFEE FOR CRYSIS♥️** shows a cup and a heart; since 13 December it is the only card at the bottom of the sidebar. A click opens its link in the browser; its USDT (TRC-20) address shows in a window with a **Copy** button and a warning to send only USDT on TRC-20. With neither a link nor an address set, the card says the link comes with the next version.
- **In-game pages without the client**: the Shop, Hangar, Skylab and Auction pages work without starting the game; the panel starts the game server in the background when needed.
- **Item tooltips with the world's slots** (28 November): ships and designs show the world's slot counts for lasers, generators, extras, modules, cannons, refractors, drives and lenses, and the world's HP, speed and cargo; drones show their item, design and look slots, and the count in their description follows the world; the P.E.T. shows its maximum slots.
- **Hangar**:
  - Ammo and whole extras tabs can be sold.
  - Locked P.E.T. gear levels say which P.E.T. level they need.
- **Galaxy Gates page**:
  - Auto-complete tokens and a **Complete gate** button.
  - The Hermes Gate builder: parts, multiplier, energy, generator, **Prepare jump**, lives, rewards and waves.
- **Event Center page**: H.I.T.A.C. Generator and Spaceball Fanshop.
- **Events page**: day editors on the Season Pass, Battle Pass and Voyagers' / Trinity pass cards.
- **Save editor**:
  - **Pilot ID** can be edited.
  - **Reset all progress**: back to level 1, keeping only the name; the client settings, Auto Mode settings, hints and premium stay.
  - **Item copies**: one or many, with the same upgrade level, P.E.T. gear level, random attributes, rerolls and stars.
- **Client page**:
  - A check for a newer client.
  - Download of a new client (1.1.119, 1.1.120), with the plugin installed and the protocol adapted.
- **Updates card**:
  - No automatic check and no automatic install: updates are looked up only when **Check now** is pressed.
  - The **Automatic updates** switch was removed.
  - The raw word "exists" is replaced by "A new version is available."
  - Since 13 December the panel looks for updates, and installs them, in this build's own repository.
- **Bots page**: an **Attitude toward you** slider for bots in your clan, which can be pinned or released.
- **Item pictures**:
  - Icons are taken from every picture atlas of the client.
  - Shop pack tooltips show the items inside.
  - Booster tooltips show their hours.
- **Panel texts** (6 December): every panel text exists in all eight languages. The build's new texts, which until then had only Russian and Turkish, got their 637 missing translations into German, Spanish, French, Polish and Portuguese.
- **Default world** (6 December): Dark Age is the default world. At the first start every save on the standard world moves to Dark Age, once; new and imported saves start in it. A save can still be set back to the standard world in the World Editor.
- **Company planets** (13 December): the company crests are planets now: MMO Mars (rust, dark plains, craters, a small polar cap), EIC Earth (oceans, continents, clouds, ice) and VRU Venus (pale-gold cloud bands), on the new save form, in the character editor, on the save cards and in the clan window. They are rendered for this build and sharp at every size.
- **Window icon** (13 December): the panel's window, its taskbar button and the desktop shortcut show a new icon, a teal ringed planet that stays clear even at 16 px.
- **The build's name everywhere** (13 December): the About card, the desktop shortcut card, the setup wizard, the world import messages and the game's Credits and Imprint pages say **Space World of Dark Age**.
  - The status card on your chat profile keeps one button, to this build's community server; a click on the card opens this build's repository page.
- **Full reset on the save card** (13 December): a red **Full reset** button next to **Backups** (and in every save's ⋯ menu) starts the pilot over in one step, like the character editor's reset: level 1, starting money, ship and equipment. The name, ID, company, premium, key bindings, pilot profile and avatar stay, and the current state goes to the backups first.
  - Fix: a clan the pilot leads is dissolved, and the pilot leaves any other clan at the next game start. Before, the clan's own member list still had them and the next login took them back in. This is fixed for the character editor's reset too.
- **Auction page** (15 December): hovering over a period's counter shows when it ends in your computer's time, and a key next to the counters opens Game settings at the Auction group, where the end times are set.
- **Auction chronicle** (19 December): the Auction page has a new Chronicle tab after "With alarm". It lists every finished hourly, daily and weekly round, newest first: the lot, the winner (you, a bot or a rival), the winning bid, your own bid and when it ended. It is kept in each save (the last 1000 rounds) and can be filtered like the other tabs, by period, group, search and result (won by me, with my bid, without my bid).
- **Client page: what's new in a new client** (20 December): the empty right side of the Client page now shows a short summary of what a newer game client brings compared with the previous version. It lists new items by kind (ships, designs, lasers, cannons, ammo, rockets, shields and generators, drones, boosters, shop packs, resources and more) with their pictures and the client's own names in the panel's language. It also lists items whose names arrived before their data, new quests, aliens, maps and events, changed item descriptions and technical details. It is read straight from the client's files, even before the new client has ever started; the first read takes a few seconds and is then kept. When the panel's Update deletes the old client, the old version's data is kept for the comparison.

### World Editor

- **Weapons** (new section):
  - Damage and cooldowns of lasers, ammo, rockets and launcher rockets.
  - The CBO-100 hull leech on aliens.
  - Shield generator stats; since 5 December also the UGS-HP01's bonus to the ship's maximum HP, per fitted generator and per upgrade level.
  - **Speed generators** (6 December): the speed each G3N adds to the ship (G3N-1010 +2 … G3N-7900 +10), from 0 to 1,000, with the standard value next to each and percentage buttons for all of them. The rows show the model (such as G3N-7900), because the client's names were cut off. The item texts in the game and the panel's tooltips show the new speed, and since that day a ship gets the new speed at its next login.
  - Refinery ore bonuses for lasers, rockets, engine and shield.
- **Ships and Slots** (new section):
  - **Ships**: laser, generator and extra slots per ship.
  - **Drones**: slots, including drone stat and cosmetic slots.
  - **P.E.T.**: slots.
  - **Special slots**: modules, particle cannons, breakers, singularity drives and lenses, plus the limit of one particle cannon type.
  - Items over a new maximum are removed automatically.
  - Drone formation stats, which can be added or removed.
  - P.E.T. protocol stats at levels 1–4.
- **Cooldowns** (new section): P.E.T. gears (also their range and damage), ship abilities, techs and combat items.
- **Assembly** (new section): the game's recipes, with parts, result, build time and limits. Recipes can be added and removed, and the client shows the edited ones. Since 28 November an amount can go up to 10<sup>15</sup> (before: 2,147,483,647, and 1,000,000,000 before that); above 2,147,483,647 the client's recipe holds 2,147,483,647, while the needed-amount cell shows the real amount and the server charges the real amount.
- **Designs** (new section): stat bonuses of ship, P.E.T. and drone designs, with the new 1.1.119 designs.
- **Reactors** (new section): everything about reactors:
  - prices, delivery and the pilot level each type needs;
  - mining and capacity by level, strength, upgrades;
  - cargo generators, research and rules.
- **Upgrades** (new section): item upgrades up to level 30:
  - the highest level;
  - one card per upgrade class with its items, the currency, the price and time of level 1, and up to 10 materials per level (resources and ores); since 28 November prices and materials go up to 10<sup>15</sup> per level (they stopped at 2,147,483,647);
  - the totals up to the highest level, and a reset to standard per class.
- **Shop** (extended):
  - Any client item can be added, e.g. LF-4.
  - Prices can be in credits, uridium or euro.
- **Boxes and Loot** (extended):
  - Booty opening time in tenths of a second.
  - An "only during the event / always" switch per box.
  - Euro jackpot as a box reward.
- **Galaxy Gates** (extended):
  - Lucky rewards can be added and removed.
  - Gate pictures.
  - Every gate can be edited, event gates too, including their waves. The Hermes Gate is listed with its picture.
- **Aliens** (extended):
  - Icons for aliens that had none.
  - Cargo ores can be added or removed per alien.
  - HP and shield limits raised to what the client accepts; the old limit was 50,000,000. Since 28 November the shield goes up to 2<sup>53</sup> − 1 like the HP (it stopped at 2,147,483,647), and so does a reactor level's shield.
- **Events** (extended):
  - H.I.T.A.C. Generator and Spaceball Fanshop tables.
  - A Spaceball tab: the company bonus and its hours, prize boxes and the number of goal boxes.
- **Rewards and Economy** (extended): log disk cost per skill point and the maximum skill points.
- **Section list**: it has its own scrollbar, so the last section is always reachable.
- **Quest texts in the panel's language** (13 December): a quest's title and description are shown in the panel's language: an automatic translation of the Russian text the build wrote. If you edit it, your own text is saved.
- **Euro jackpot in every reward** (18 December): the World Editor's reward picker has the euro jackpot in its Currency tab. It works for quests, Galaxy Gate and event gate rewards (lucky rewards too), H.I.T.A.C. tickets and the Spaceball boxes. The amount is in cents with its € value beside it, and it is paid exactly as set.
- **VIP pack of the month rewards in the World Editor** (19 December): World Editor > Rewards and Economy has a new "VIP pack of the month" card with all 30 days of the calendar (the gold days too). Click a picture to choose another item and set its amount. Reset to standard brings back the list that is renewed every month. The game window shows the edited list and pays each day exactly as set. A running game gets the change at once, without a restart.
- **Clan event rewards in the World Editor** (19 December): Events > Clan events lists the rewards of Demaner Escort and Pirate Raid. Change the amounts and chances, add items, currencies, euro or a random Pirate Raid ship, or reset to standard; a running game uses the change at once.
- **VIP pack price in the World Editor** (19 December): the World Editor shop card of the VIP pack of the month now has a price box. It sets the same "Monthly Deluxe price" as Game Settings > Economy, so the shop, the VIP window and the panel always show one price, and the running game uses it at once. Whole euro from 0 (free) to 100,000; anything else is refused with a message. "Reset to standard" puts it back to 10 €.
- **New client items in the World Editor** (20 December): items a newer game client brings (ammunition, equipment, shield generators, particle cannons, ships, ship, drone and P.E.T. designs, resources) are found by themselves when the panel starts and are marked "New · <client version>" in the World Editor: a notice lists them, the item pickers have their own tab, and the Weapons, Ships and Designs sections list them. The shop shows them off sale in the most fitting tab with a suggested price until you give them one. Their values come from the client's own data (damage, shield, slots, HP, speed, cargo, upgrade steps, sale value, appearance ids) and from the most similar known item, and the game can give and sell them right away.

### Settings

| Setting | Where in the panel | What it does |
|---|---|---|
| `view_range` | Game settings > Your ship | **View range**, shown in units, with fine-tuning |
| `weapon_range` | Game settings > Your ship | **Weapon range**, shown in units, with fine-tuning |
| `box_vacuum` | Game settings > Your ship | **Bonus box vacuum** on or off; also the Z / X keys in the game |
| `box_vacuum_radius` | Game settings > Your ship | **Vacuum radius** of the bonus box vacuum |
| `jackpot` | Game settings > Rewards | **Euro jackpot in bonus boxes** on or off |
| `jackpot_chance` | Game settings > Rewards | **Jackpot chance**: the chance of a jackpot drop |
| `jackpot_cents` | Game settings > Rewards | **Jackpot per box**: the most euro cents one box can hold |
| `skylab_auto_build` | Game settings > Economy | **Skylab auto-build** on or off |
| `skylab_auto_keep` | Game settings > Economy | **Credits kept by auto-build**: Skylab auto-build never spends below this |
| `mode_pass_duration` | Game settings > Progression | **Voyagers' and Trinity pass duration** in days (0 = calendar month) |
| `clan_max_members` | Game settings > World | **Clan members**: most players in one clan, 5–300 (the game's standard: 50) |
| `group_max_members` | Game settings > World | **Group members**: most players in one group, 2–32 (the game's standard: 8) |
| `auction_hour_end`, `auction_day_end`, `auction_week_end` | Game settings > Auction | **Hourly / Daily / Weekly lots end**: the minute of every hour, the time of day and the day and time of the week when auction lots end, shown in your computer's time (the game's: :30, 22:30 UTC, Sunday 22:30 UTC) |
| `buff_timers` | Game settings > Interface | **Buff timers**: a buff timers panel in the game (on by default) |
| `pet_kamikaze_key` | Game settings > Interface | **P.E.T. kamikaze key**: off, K, G, B, N, V, M, T or F (default) |
| `fx_emp`, `fx_smart_bomb`, `fx_insta_shield` | Game settings > Interface | **EMP effect**, **Smart Bomb effect**, **Insta-Shield effect**: as the graphics mode, old (2D) or new (3D); the old Smart Bomb comes with the game's old blast wave |
| `group_columns` | Game settings > Interface | **Group window**: one, two (default) or three columns |
| `target_info` | Game settings > Interface | **Target HP and shield in numbers**: the selected target's HP / shield line on or off (on by default); also the I key in the game |
| `target_window` | Game settings > Interface | **Target window**: a window in the game with the selected target's picture, name, hit points, shield and nano hull (on by default); its × folds it into an icon at the bottom of the left icon column, off: no window and no icon |
| `log_window` | Game settings > Interface | **Log and gains bar**: the Log tab at the top centre, where your gains add up (on by default) |
| `gain_lines` | Game settings > Interface | **Gain lines on screen**: the game's own line at the top centre for each gain, also while the gains bar shows (off by default: gains show only in the bar and the log; with the bar off, the lines always show) |
| `bg_ships`, `bg_battles` | Game settings > Interface | **Background ships** / **Background battles**: ships and battles in the map's background in the 2D view, only a picture (on by default) |
| `bg_density` | Game settings > Interface | **Background life**: calm, normal (default) or busy; it also thins out by itself in crowds |
| `client_debug_log` | Game settings > Developer | **Client debug log**: the client's own debug lines with stack traces in its log (off by default: only warnings and errors, for smoother big battles) |
| `season_duration` | Game settings > Progression | **Season Pass duration** (changed): 7 days by default instead of 90 |
| `company_pvp` | Game settings > Combat and aliens | **Attacking your own company** (changed; on by default): now also lets you attack allied clans; forbidden on X-1 and X-2, and never allowed against your own clan or group |
| `max_concrete` | Bots page > Behavior | **Most shown as ships on your map** (changed): up to 500 instead of 150 |
| `bot_pvp` | Game settings > Combat and aliens | **Bots fight each other**: how readily enemy bots attack each other on every map: Rarely (as before 18 December), Often (default), Very often, All the time |
| `devourer_escort_shield` | Game settings > Gates and modes | **Devourer escort shield (Zeta Gate)**: the Zeta Gate's original rule: while an escort group is alive the Devourer's Insta-Shield absorbs all damage (hits show 0), and it can only be destroyed after the last group (off by default: it takes damage like any other alien) |
| `monthly_deluxe_price` | Game settings > Economy | **Monthly Deluxe price**: the price of the VIP pack of the month in euro of the euro jackpot (10 by default, 0 = free) |
| `disassembly_plain` | Game settings > Economy | **Disassembly of never-upgraded items**: the Disassembly tab also lists items that were never upgraded (on by default) |
| `disassembly_refund` | Game settings > Economy | **Disassembly refund**: the share of what an item's upgrades cost that taking it apart gives back (40% by default; nothing for upgrades made under Free Assembly) |
| `pvp_portal_lock` | Game settings > Combat and aliens | **Portal lock after PvP damage**: seconds a ship hit by a player or a bot on the war maps 4-1 to 4-5 must wait before it can jump through a portal or with a jump CPU (15 by default, 0 = off) |
| `level_rank_threshold` | Game settings > Progress | **Level Based Rank Threshold**: the rank cannot go above the one the rank points reach on the World Editor's rank thresholds (on by default since 19 December) |
| `target_rewards` | Game settings > Interface | **Kill rewards in the Target window**: the credits, uridium, experience and honor the selected target pays shown under its bars (on by default) |
| `omega_orbit` | Game settings > Combat and aliens | **Omega: circle distance**: Omega AutoTactic flies round the alien it attacks at about this distance (350 by default; 0 = the game's own way) |
| `omega_gates` | Game settings > Gates and modes | **Omega in gates**: Omega plays Galaxy Gates and event gates to the end and, after being destroyed, goes back in while the gate has lives (on by default) |
| `omega_gate` | Game settings > Gates and modes | **Omega's gate**: the gate Omega enters by itself from X-1 (Off, any prepared gate, or one gate) |
| `autofire_switch` | Game settings > Combat and aliens | **Fire moves to the clicked alien**: a click on another alien while firing moves the fire to it, no Ctrl (on by default) |
| `autofire_after_kill` | Game settings > Combat and aliens | **Fire on the next alien after a kill**: seconds after a kill in which a click on the next alien starts the fire (4 by default, 0 = off) |
| `autolock_bots` | Game settings > Combat and aliens | **Q locks enemy ships too**: Q and the chain also pick enemy bots and pilots, not only aliens (on by default) |
| `autolock_chain` | Game settings > Combat and aliens | **Lock the next target after a kill**: the nearest next target is locked and fired at when yours is destroyed (on by default) |
| `autolock_range` | Game settings > Combat and aliens | **Auto-lock range after a kill**: how far the chain looks for the next target (1,000 units by default, 0 = the laser range) |
| `disassembly_uri_share` | Game settings > Economy | **Uridium back from Disassembly**: the share of a uridium item's shop price it gives back when taken apart (10% by default, at most 69%). |
| `autolock_on` | Game settings > Combat and aliens | **Auto-lock**: on, the ship locks and fires at the next enemy after a kill; off, it waits for your click. Also switched in game with a key. |
| `autolock_key` | Game settings > Combat and aliens | **Auto-lock key**: the in-game key that switches auto-lock on and off (' by default, "Э" on the Russian layout). |

- **Multi-disassembly and every uridium item in Disassembly** (20 December): the Assembly window's Disassembly tab lists every item the shop sells for uridium (295 more kinds in the Dark Age world) and has a "Disassemble all (N)" button with a two-click confirm; a uridium item gives back its class's base return, half of its recipe and a share of its uridium price (Game Settings, Economy: 10% by default, at most 69%).
- **1 000 energy charges in the Galaxy Gates window** (20 December): the energy list has a fifth choice, 1 000 charges.
- **Gate parts from the World Editor go live** (20 December): every gate's parts total comes from the world (Hermes showed 264 while the editor said 999); a change in the World Editor shows the next time the window opens, without a restart.
- **Kronos: runs over the need are counted** (20 December): a gate passed twice shows 2 / 1, 3 / 1 and so on.
- **Every ammunition in the Assembly window** (20 December): 68 ammunition items that had no recipe (slugs, spools, lasers, mines, rockets, launcher rockets, special ammo, fireworks) can now be built from Assembly ores; each takes 5 seconds and has no limit.
- **New recipe for any item in the World Editor** (20 December): Assembly has a "New recipe" button: pick any item of the game, then set its materials, amount, build time and limits; it appears in the game's Assembly window after a restart (a recipe needs a free recipe slot; deleting a game recipe frees one).
- **Single spawn maps for boxes** (20 December): in Boxes and loot, any single map of the world (custom maps too) can be added to a box's spawn maps and removed again, next to the map groups.
- **Auto-lock off key** (21 December): a key (Ё / ` by default) turns auto-lock off in game and Q turns it on again (and locks the nearest target), with an on-screen message; with auto-lock off the ship no longer picks a new target by itself after a kill.
- **Boxes in the Auto Mode's Mining tab** (21 December): the Mining tab has its own "Boxes and patrol" card, and both tabs can choose which keyed box types (pirate, Black Light, Astral ...) are taken.
- **Galaxy Gates: every reward in the World Editor** (21 December): a gate's item rewards (Hermes' red trophy keys and credits), its box resources and its extra energy are listed and editable.
- **Everything built up to 999 at once** (21 December): every Assembly recipe that can be built any time (ammunition and all the others) builds up to 999 at once, unless the world set another limit for it.
- **World Editor: sorting in Assembly** (21 December): the recipe list sorts by the game's order, name, type of the result (ammunition by kind, then equipment, ships ...), build time or number of materials.
- **Romanian language** (21 December): the panel (pick "Română" on the Panel page), the texts this build adds inside the game, the server's messages and the translated quests are also in Romanian; a game client set to Romanian gets them.
- **Hangar: characteristics and a short description in the tooltip** (21 December): pointing at an item in the hangar shows, under its name, its characteristics with its upgrade level and the world's values (lasers: damage, damage to players; shield generators: shield, absorption; speed generators; repair robots) and a short description, in the game's language.
- **P.E.T. protocols: level 4 in the shop** (21 December): every AI protocol now has a 4th level button in the shop (for a P.E.T. of level 30 or higher): AI-ECO1 105,000 U., the others in the same ratio to their level 3 (25,000 -> 58,000, 45,000 -> 105,000, 50,000 -> 117,000).
- **P.E.T. gears: level 4 (3X) for every gear with levels** (21 December): G-TRA1, G-REP1, G-KK1, G-FS1, CSR-02, CGM-02 and G-HR1 got the 3X tier the others had (P.E.T. level 20): price level 3 x 4/3, each value one more step the way it went from level 2 to 3 (e.g. G-KK1 100,000 damage, 15 s cooldown, 67,000 U.). The World Editor shows and edits the 3X value of every gear too (a world's own 3-level values get their 3X the same way), and the shop's level text and the hangar tooltip show the world's values of P.E.T. gears and protocols at the chosen level instead of the client's built-in numbers.
- **Shop: quantity for P.E.T. gears and protocols** (21 December): a "- N +" row under the level buttons buys up to 1,000 of the chosen level at once (Shift: by 10); the price shows the total.
- **Hellstorm salvo twice as fast** (21 December): the rocket launcher's rockets fly to the target in half the time on the screen (single rockets unchanged), and the salvo's damage lands when they arrive (1.0 s instead of 1.9 s).

## Bug fixes

### Game client

- **Apis and Zeus with 4 item slots** (8 December): the hangar's Drones tab stopped at the 3rd item of a drone with more item slots than its row has cells (2), so the 3rd and 4th items of Apis and Zeus, the rest of that row and every row after it stayed empty. The plugin now adds the missing cells first and makes the row taller: Apis and Zeus show all four items with their texts and designs, and the rows after them show again.
- **P.E.T. above level 20** (8 December): the P.E.T. window's picture was empty for levels 21-50, because the client has P.E.T. pictures only for levels 0-20. These levels now show the level-20 picture.
- **Assembly amount fell back to 1**: the client redraws the recipe list on every inventory change, and each redraw set the amount box back to 1; with auction auto-bids that happened every 5 seconds. The plugin now puts the chosen amount back.
- **Client crashes after about 3 hours**: the galaxy map's pictures were loaded again every time it was opened and never freed, about 190 MB each time in the 32-bit client. They are now loaded once and kept.
- **Booster list errors**: the booster list had a premium row the client could not handle, which caused errors. The row is removed, and the premium countdown moved to the User window, next to PREMIUM.
- **Euro jackpot not updating**: the client threw away the server's jackpot line as an unsupported command. The plugin now catches it first, so the jackpot updates again.
- **Custom maps**:
  - **Black backgrounds**: a renamed map loaded none of its map graphics, so space was black. Fixed.
  - **Blank IP for map 420**: rewriting the client's map list broke the login data and left map 420 with a blank IP. Fixed.
- **Zoom**: in 2D the view size ran out of control, name labels drifted away from their ships, and the background turned black or vanished while the ship moved. All fixed.
- **In-game hangar**: it was empty after slot changes, fitted CPUs were missing, and drone design cells and P.E.T. slots were wrong. All fixed.
- **GM window**: broken by the 8 November client update; it is restored from an older client's files.
- **Key pictures**: the red and blue booty keys showed as white squares in the shop, and the first fix for their pictures never took effect; now they show their large pictures.
- **Tooltip numbers**: tooltips that show the world's values sometimes replaced the wrong number, e.g. the CBR rocket's shield transfer instead of its damage. Now only the standard value is replaced.
- **Game windows**:
  - The plugin's new windows stayed invisible when opened directly; they are now placed where the game draws its windows.
  - The Reactors window's text did not scale with the window, and Cyrillic letters showed as squares. Fixed.
  - The Reactors and Event Center items of the top menu had a green background; they now have the same background as the other menu items.
- **Omega AutoTactic window**:
  - **In every session**: the window opened by itself; now it opens only from its menu icon or F12.
  - **On screen again about a minute after a login** (28 November): the client put the window on screen past its own window system, so the first guard (27 November) did not see it. A second guard now switches it off at once; its icon opens and closes it as usual.
  - **Opening many times a second** (13 December): the client opens the window whenever the server's Omega answer arrives and the window is not open, and opening it asks the server again; with the guard keeping it shut, this became a loop as fast as the connection allowed, hundreds of requests a second, which also swelled the server's log. The guard now refuses these openings before they start, and the server leaves a repeated request within a second unanswered. The icon still opens and closes the window.
- **Red stripes on the screen's edges**: after about 30 minutes of play the client's warning frame (low hull, radiation) stayed on screen as red stripes along the left and top edges. The frame is no longer drawn.
- **Squares instead of Russian letters**: some client texts showed squares, e.g. "□егко" and "□ксперт" in the Trinity Trials difficulty list. Fonts that lack a Russian letter now take it from a complete game font.
- **Black screen edges**: on some maps and zoom levels the map's background did not cover the whole screen, and the Hermes Gate map was all black because its map in the client has no background layer. The background now covers the screen, and the Hermes Gate map gets its picture on a backdrop of its own.
  - **Near a map's edges and corners** (28 November): the first fix (27 November) enlarged the picture about the screen's centre, which cannot help once the picture's edge has passed the centre, and it measured the whole texture although only its top part holds the picture: on 1-1 at the top-left corner the picture covered only the bottom-right quarter of the screen. Now the picture stops at the screen's edge, and only the part that holds the picture is measured.
- **Numbers cut in the have / need cells**: the player's uridium showed as "10,553,8…" in the Upgrade tab, and needs had no grouping ("1979250"). Numbers are now grouped with dots, and the text shrinks until every digit fits.
- **Squares in nicknames**: letters like ᵀᴹ in a pilot's name showed as squares over the ship and in chat. They are now drawn with look-alike letters from the game's own fonts.
  - **In the group window** (28 November): bot names still showed squares there, because only the names over ships and the chat lines got the superscript and small-capital letters; now every text gets them from the look-alike font. Long names also wrapped over the member's bars; a long name now stays on one line, in a smaller size.
- **Build and upgrade times**: the Assembly window showed the recipes' standard times (hours) and the Upgrade tab the table's time, while the server finished in 1 second with the waiting time at 0. Both now show the time the server really waits.
- **Ship numbers in the shop** (28 November): the ship panel showed the client's own lasers / generators, which match neither the server nor the world (Hammerclaw Plus 12 / 14, Defcom 3 / 5, Yamato 2 / 2, while the server gives 14 / 16, 12 / 8, 8 / 12). It now shows the server's numbers for every ship.
- **Refinery part over 2,147,483,647** (28 November): the client showed it as a negative number ("-2.145.967.296 выстр."), and the server also stopped a part at 2,147,483,647. Both fixed: a part now goes past that number and shows its real amount.
- **Clan income cut at 2,147,483,647**: the client's own clan data cut the clan income at 2,147,483,647, with a warning at every login (e.g. 8,756,821,433 on 25 November). Fixed; the plugin's clan window always showed the real amount.
- **-=[ Command Freighter ]=- not clickable**: this alien on 7-2 could not be clicked; now it can be selected, like every other alien the client made unclickable.
- **Clan Battle Station targets**: a station's HP was not shown and Ctrl did not attack it (e.g. a bot clan's station on 4-1). Now Ctrl attacks a selected module, and its HP and shield bars show and follow the damage.
- **Shop total for euro products**: a product priced at 10 € showed "10 URI" in the total; it now shows €.
- **Clan member count** (28 November): "Members: N / 50" in the clan window stayed at 50 whatever the clan size; it now shows the clan size set in the panel (e.g. "50 / 300").
- **Clans**:
  - The right company crest is shown (EIC showed the MMO crest).
  - Bot names no longer show squares.
  - Changing the clan tax no longer opens a system popup in the client.
- **Warning in the client log after closing the Expedition window** (28 November): the plugin kept reading the closed window, and the log warned that the GATE tab could not be hidden. A closed window is now let go quietly.
- **Raw item ids in the Event Center** (6 December): the reward list and the Fanshop showed "PET FUEL", "ORE SEPROM", "SENTINEL" or only "(x2)" instead of the item names, in every language. They now show the item names in the client's language, e.g. "Топливо для P.E.T.", "Сепром", "MCB-25 (x2)" in Russian.
- **Freezes** (13 December): the game froze for short moments; the causes are fixed:
  - The biggest freezes, 50–200 ms once or twice a minute even with every new feature off, came from the plugin's own memory clean-up, which made the game wait. The game now does this clean-up itself between frames, in about 1 ms.
  - The pictures of the new Target and Log windows were painted pixel by pixel through the client (about 100 ms at their first showing); they are now painted in the background.
  - The background ships' pictures were loaded while the frame waited (10–22 ms each); they now load in the background.
  - Jobs that ran every half second or second during play (looking for the map's background, the fonts and the settings file, and going over all crowd ships at once every 4th frame) now run only when needed or are spread over frames.
  - The client's own debug lines are no longer written (the panel's Developer > Client debug log brings them back).
  - The text engine no longer writes a warning for every name with a letter no font has, and no longer looks through the whole font for kerning pairs at every new letter.
  - The freezes left after that came from the server's long steps with 500 bots; these are cut too.
  - Result over 50 minutes in a still crowd: 86–89 FPS throughout, 99% of the frames within 16 ms. Time alone does not slow the game down.
- **Ships missing near the screen's edges in a crowd when zoomed out** (13 December): the crowd switch-off (since 9 December the plugin switches off ships far off the screen) measured the screen without the zoom, so beyond about ×1.25 ships near the edges were switched off while still on the screen. It now uses the camera's real view, and ships it switched off also come back when the view turns 3D.
- **Ships without names in a crowd** (13 December): since 9 December the crowd switch-off also hid name plates far off the screen, but the client stops moving a hidden plate, so it stayed where it was hidden and never came back when its ship came onto the screen: zoomed out ×3 only the ships in the middle third had names, and around a moving ship most had none. A name plate is now hidden and shown together with its ship. In a packed crowd of 500 bots the names show up to every edge of the screen at ×1 and ×3 and while flying through the crowd, and the switch-off still gives 45–47 FPS instead of 41–42 at ×3 and 56–68 instead of 36–38 while flying.
- **Osmium gains not shown** (13 December): the client knows nine ores for its "collected" line and failed on Osmium, so nothing of an Osmium gain from cargo boxes and rewards was shown. Osmium now comes as an item line (in Russian: "Получено 1000 Осмиум ед. руды").
- **Error with ships of more than 6 modules** (13 December): every redraw of such a ship raised an error in the client, whose module marks have only 6 places. The server now sends at most 6.
- **Client crash at a map change** (13 December): the plugin's writes into the client's objects were not reported to the client's memory manager, which could leave a freed object in a client list and crash the game. They now are, and the new windows check their objects before using them.
- **Text on the black start screen** (13 December): the page the client opens first (it sets the login and moves on to the game) showed a server label in its corner; it is now a black page without text.
- **Target window gone after its ×** (15 December): the × made the window vanish until the next login, with nothing in the game to bring it back. It now folds into its own crosshair icon at the bottom of the icon column at the left edge, and the icon opens and closes it.
- **Auction pictures and names** (15 December): the Shop Discount for 1 week, Voyagers VIP Badge, VoG Vanguard, Return VIP Badge, Ice Portal, Cubi Portal and Bonus Box Doppler lots showed a white square, and the two VIP badges and the New Hope Key had no name. They now show the game's own picture and texts of the matching shop deal or item in the auction list, the lot's info box, the history and the inventory; the Solar Clash and High Score Gate Keys got pictures drawn for this build. The info box of the Apis and Zeus blueprint part lots shows their picture too.
- **Hermes Gate energy button** (18 December): in the Galaxy Gates window the Hermes Gate's energy button no longer turns grey after a spin that finds a new part, so it can be pressed again right away, as on the other gates. The Hermes Gate also shows and uses its own multiplier and its own "next materialization" box instead of those of the gate shown before it, and its parts in the window's log carry the gate's name.
- **Clan window: map names** (18 December): the Map column of the clan members showed a number for galaxy gates, event gates and other special maps (70 in GG ε, 77 in The Breach). Every map now shows its name as the game does: galaxy gates as on the minimap (GG ε, 1-BL), The Breach, the Frozen Labyrinth and the other event gates by their own names, the Hermes Gate and the world's own maps by theirs. The Map column is wider for them. The group's "jumped to" line and the panel's Bots page (bot list, bot window, clan window) show the names too.
- **Clan window: every application by scrolling** (18 December): the Applications tab showed only part of a long list ("and 262 more", later pages of 50) and the window had no scrollbar. Every application and every member is now reached by scrolling, with a scrollbar on the right while the list is longer than the window; long lists stay smooth because only the rows near the view are drawn. The panel's clan window lists every application too.
- **Achievement pictures** (18 December): the pilot dossier's achievements show their own pictures again in the lists, the tips and the completion popups. 80 achievements whose levels do not start at the first grade (Hamster among them) showed white squares, another level's picture or target, and their points were missing from the achievement points total. The Summer Mutation's first level now has its popup picture, and the achievements the game keeps switched off have fitting pictures too.
- **0 instead of MISS** (18 December): a hit on an alien that takes no damage (an Insta-Shield, a boss still guarded by its escort) shows 0 over it instead of "MISS"; your own ship keeps the game's look.
- **Dossier label and lists** (18 December): the dossier's "contact:" label is translated. The edit window's lists no longer save their last rows (Japan, female, 1900) when it is opened a second time; an empty date shows "--", and values saved that way earlier are no longer shown.
- **Clan picture messages** (18 December): the "too big" and "cannot be read" messages of the clan picture dialog were made on the dialog's own thread, which the game does not allow; they are now ready before the dialog opens.
- **Astral Ascension: long names on the BOUNTY cards** (19 December): a long item name wrapped onto a second line that lay over the card's level line (for example "Спектральный скальпель II" in Russian). Card names and level lines now stay on one line and get a little smaller when they do not fit, on the preview cards and on the cards of a real pick 1 of 3 (checked for every bounty item in all 8 languages).
- **Hermes Gate name in the gate log** (19 December): the Galaxy Gates window's log wrote the Hermes Gate's parts without the gate's name ("Часть 93/телепорт"). They now name it like the other gates' lines ("Часть 93/телепорт ГЕРМЕС", "93 parts / Gate HERMES"), and so do the window's finished-gate, buy-lives and duplicate-part messages.
- **Energy button of the Galaxy Gates window** (19 December): the energy button read "Energy(0 U.)" in English on every gate. It now speaks the game's language and shows its price the way the Buy lives button does ("Энергия (0 URI)", "Energie (0 U.)").
- **Galaxy Gates window warning** (19 December): closing the Galaxy Gates window left a "GG tokens … NullReferenceException" warning in the game's log. The closed window is now let go quietly.
- **Shielded gate aliens show their shield** (19 December): Zeta Devourers protected by their escort, Delta's protected aliens and guarded gate bosses now show a visible Insta-Shield bubble when they come near and when your hits are absorbed.
- **Pilot dossier texts shown as typed** (19 December): the dossier's country, city, age, gender, interests and contact rows show exactly what the pilot typed; another player's "<size=500%>" or "<color=red>" no longer changes your dossier. The edit window's fields and lists show it the same way.
- **Avatar hints in the edit window** (19 December): the "?" help icon no longer covers the end of "Max. file size: 10 MB" in any language; it now stands before the hint. Longer messages in that line stay on one line instead of running over the resolution line.
- **Country flags in the dossier** (19 December): the pilot dossier shows the game's own flag before the country for the 33 countries the game has a flag for (Germany, Russia, USA, Poland, Turkey, Brazil and others), also for bots; other countries show no flag and no empty frame.
- **Country list in the edit window** (19 December): a country whose name ends in spaces in the game's list (most Polish names) is no longer listed twice after saving.
- **Pilot dossier in every language** (19 December): the labels of the pilot dossier's PROFILE page (name, player stats, clan stats, player info, the no-clan note) no longer break into two lines or run over each other in Russian and the other languages: the columns widen to fit their texts and the values move along.
- **Clan window title in your language** (19 December): the clan window's title and the clan icon's tooltip read "Clan" in every language, because the game's own text for them is not translated. They now use the game's translated word ("Клан" in Russian).
- **Shop buttons in your language** (19 December): the shop's green "Buy" button and its "Quantity" and "Level" labels were fixed English text in every language. They now show the game's own translation ("Купить", "Кол-во", "Уровень" in Russian).
- **Event Center and reactor window texts in all languages** (19 December): the Event Center's reward line, prices, totals, page numbers and "more" line, and the reactor window's "… min / h / d ago" times and its "/min" unit, stayed English in the 6 other languages. They are now translated into all 8. The reactor window's tab names while it loads were English even in Russian and are translated too.
- **Clan window: short map names** (19 December): the Map column cut gate and event maps ("GG Co…"). Every map now has a short name that fits: GG α … GG ζ 1, GG κ, GG λ, GG Kronos, GG Hades, GG Hermes, Breach (E), Plutus (N), Greed I and so on. The panel's Bots page shows the same short names, with the full name when you hover over one.
- **Visible Breach portals** (19 December): The Breach (Easy) and (Hard) portals show a black-hole portal in space instead of only the round icon. Portal hints name the event or gate: 'The Breach (Hard)', not 'GG Cold Wave (Hard)'. Hermes Gate, the labyrinth zones and the clan events are named too, and Pirate Raid and Demaner Escort are named in the game's language.
- **Shop discount in the Boosters window** (19 December): the pilot's Shop Discount now appears in the in-game Boosters list as its own row with its picture, -25%, and the time left counting down.
- **Hermes Gate look** (19 December): the Hermes Gate's portal tooltip in space names the Hermes Gate in the game's language (it read "GG Orb"), and so does the name of its map; the Galaxy Gates window's Hermes tab and the panel's Hermes card show the red ring portal you see in space, over dark space instead of the planet.
- **Galaxy Gates window texts fit** (19 December): in the Galaxy Gates window the bonus rewards box no longer lets its timer run over the text or the reward name over its picture ('1 Design' now has its space), every gate name in the list shows in full, and the bottom buttons' texts stay inside the buttons; the Hermes tab shows no bonus rewards box and its red ring is bright.
- **Map names** (19 December): the clan window's Map column shows gate and event maps by short gate names in full (GG α, GG ε, GG ζ 1, GG Kronos, GG Hermes, GG Cold Wave (E) ...): the column is wider and a long name gets a smaller font or a second line instead of being cut with '…'. The panel's Bots page and the group chat name event and mode maps in the panel's or the client's language.

### Server

- **P.E.T. uses the laser enrichment** (22 December): P.E.T. salvos now take the lab's laser enrichment like your own lasers, both its damage bonus and one charge per P.E.T. laser per salvo (misses too).
- **P.E.T. fuel gauge moves** (22 December): the fuel reserve in your storage refilled the tank every moment, so the tank always looked full. Now the tank goes down as the P.E.T. works and takes fuel from the reserve only when it falls below 10%. The low-fuel warning shows only when the reserve is empty.
- **Premium**:
  - A daily premium won at auction went to storage instead of activating.
  - Premium won during a session was not shown until the next login.
- **"Reset all progress"**: it also reset the client settings. It keeps them now, and the settings lost this way were restored once.
- **Season Pass**: the window said the season had not started when login pop-ups were hidden. Its data is now sent at login anyway.
- **Lost connection after a port check** (13 December): a program that connected to the game port and closed at once (to check whether the server runs) took over the playing pilot's session, so the game lost its connection, and afterwards the panel had no current session. A connection that closes before sending anything is now ignored.
- **The target's HP / shield line broke in the middle of a number** (13 December): "Shield 0 / 8" on one line and "000" on the next. The numbers are now grouped with dots and the slash has no spaces ("HP 7.444/8.000 · Shield 6.703/8.000"), and the line shows only on the screen, no longer in the log every second. A word and its number are joined by a no-break space, so a long line no longer ends with "Shield" and puts the number on the next line, and a reactor's name keeps its closing brackets (its end was cut off).
- **Game windows that opened by themselves at login** (9 December): both now open only from their menu icons.
  - The Season Pass window opened at the first login of every season (every week with 7-day seasons), whether the panel's "no ads" was on or off.
  - The Omega AutoTactic window opened at every login once it had been left open, and after a map change: the client's own restore went through its menu item, so the plugin's guard took it for your click. The guard now counts only a real mouse click or F12.
- **Xeno Resonator**:
  - Rewards went into invisible storage.
  - Recycling left the game waiting.
- **Apotheosis portal**: it could not be opened because bot kills were not counted.
- **Galaxy Gates**:
  - "Complete now" could be pressed any number of times, even for a gate that was not built or open.
  - The rewards of "Complete now" lacked EP and honor.
  - Gate aliens restored their hull in a corner.
  - Completions (and event gates) ignored the EP / honor boosters, ship modules and other bonuses, and gate aliens still refilled their shield (28 November).
- **Quests ignored EP boosters and modules** (28 November): only CBS boosters counted.
- **Energy Leech did nothing with A-BL** (28 November): nor with the other laser ammo outside LCB-10, MCB-25, MCB-50 and UCB-100. Now only SAB-50 is left out.
- **Item copies** (28 November): the save editor's copy left out the Xeno Resonator effect and the paid upgrade record. A copy now takes every per-item record, and up to 1,000 copies can be made at once (100 before).
- **Bots without a P.E.T.** (28 November): bots of level 8+ almost never bought one and never used one in a fight.
- **Singularity (Venom / Cyborg) could not be used on clan bases** (4 December): a targeted ability looked for its target only among the aliens, so a selected station module got "no target".
- **ACM-01 / DDM-01 ignored the nano hull** (4 December): these health-damage mines took their hull damage straight from the hit points. Now the nano hull takes it first, like any other damage.
- **Energy Leech healed with no number** (4 December): the HP rose on every shot, but no green "+amount" appeared, and the shield leech had no blue one either. Both show now.
- **Rocket launcher salvos at aliens did nothing** (4 December): after the rockets were spent, the launcher's damage against aliens stopped with an error, for manual salvos and the automatic RL-LB1 alike. Salvos at Clan Battle Stations were not affected.
- **Upgrade price shown with an old discount** (5 December): a Shop Discount that started after login (an auction win, a login reward) or ended while the game was open never reached the client, so the Assembly's Upgrade tab kept the login's discount (104,595 U. with 5%) while the server charged the real one (77,070 U. with 30%). The server now sends the new discount at once.
- **Old speed after login** (6 December): the ship's speed is stored when the equipment changes, and login sent the stored value, so a speed generator, ship or speed multiplier changed in the panel showed only after the next change in the hangar (1,436 at login with the G3N-7900 set to +25, 2,462 after a hangar change). Login now takes the speed from the world's values.
- **Particle cannons and refractors matched to the client** (8 December): checked against the client's own item data; the base damage of all 88 cannons already matched.
  - The MR-E refractors had 60, 80, 100, 120, 140 and 160 defense, while the client's tooltip shows 40, 120, 240, 480, 560 and 640 (as for MR-C and MR-T). The server now uses the client's numbers. A refractor's defense matters here only for the bots' strength rating and in the save editor, since no particle weapon fires at the player.
  - A ship UL cannon on its own ship got +25% on every ship. It now gets the extra particle cannon damage its tooltip names for that ship: Citadel Plus 60%, Paladin 50%, Hammerclaw Plus and Spearhead Plus 30%, Diminisher, Hyperion, Orcus and Venom 25%, Cyborg and Spectrum Plus 20%, Pusat Plus, Retiarus Plus and Solaris Plus 10%, Goliath Plus and Solace Plus 5%.
- **Own ship visible to yourself although cloaked**: after login or a map change your cloaked ship showed uncloaked to you, and only your P.E.T. showed cloaked. Now your ship does too.
- **World Editor**:
  - Editing an event gate shrank its waves.
  - A gate event's end crashed after the Bountiful CPU lost its event.
  - The Reactors section failed to load.
  - Spaceball prize vouchers were refused.
- **Reactors**:
  - A smaller generator slot count left extra generators in place; they are now returned to stock.
  - A same-company bot's reactor could not be fired at.
  - Bots got reactors before reaching the level a reactor needs.
  - Reactors from a map's stored state stayed on your screen after you came back to the map or logged in again (28 November): the server had already shown them, then replaced them without telling the client, so they could be neither selected nor hit.
- **Event Center**: a spin table with no chance left could be spun.
- **Shop products copied from another row**: Pulse Core, the resonator materials, the ship energies and others took that row's purchase limit. They showed "Limit 1000/1000" of Luminaflux Alloy with its countdown, and the client cut every purchase to it.
- **Extra Gold Pass and Monthly Deluxe in the Shop**: they showed a blank title and description, and the pass a white square, as the client has no name, text or picture for them. Both now get a name and a description in the panel's language, and the pass gets the Gold Pass picture.
- **Contacts**: fake ids could overflow 32 bits.
- **Panel channel**: spin times were not parsed safely.
- **Server lag with thousands of bots**: a world with 3,000 bots and 80 online at levels 16–18 no longer lags.
- **Alien helpers piled up with many bots** (9 December): Battlerays and Deadly Battlerays hit by bots summon Interceptors against them. When the summoner died, or stopped counting its swarm after you left the map, the swarm stayed for good and the next summoner brought a new one: about 700 Interceptors on 4-4 after 1.5 hours with 500 bots, slowing the server and the game.
  - Now every leftover helper on every map vanishes a minute after its summoner is gone or no longer counts it, fighting or not: summoned swarms (Interceptors, Protegits), helpers called by event aliens (Icy) and aliens spawned on a death.
  - A living summoner keeps its helpers. Galaxy Gate and mode waves keep theirs, since a wave ends only when they die.
- **Code audit**: bugs found by a full audit of the code were fixed across 102 files, with no content, balance, data or performance changes. Unused code was then removed from 55 files.
- **Xeno Resonator and Erebus kept**: the Xeno Resonator stays as this build made it, and Erebus keeps its ×3.5 damage against Black Light aliens, which matches the client's text.
- **Astral Ascension: empty REWARDS tab** (15 December): outside a run the tab only said "No rewards are available at the moment." It now shows what a run pays from its first rift (250 Astralite guaranteed, 25 Salvage Cores by chance), and during a run the payout of the rift reached with the panel's reward multipliers (it used to show the unmultiplied amounts).
- **Astral Ascension: MANAGE tab at the reward gates** (15 December): after an ammo, resource or HP rift the tab said "Equipment management is not available at the moment." The server now sends the run's equipment with the gate info, so it can be managed there.
- **Empty Type column at the auction** (15 December): Dark Age world lots grouped as "other", "equipment" or "drone" showed no type in the game's auction window and its history. The game now gets one of its own groups (special items, weapons, generators, extras, modules …), and lots added in the World Editor are stored with them.
- **Zeta Gate Devourer loses HP again** (18 December): the Devourer now takes damage like any other alien, so every hit lowers its HP bar. Its escort groups still come one after another, and the wave ends when they and every Devourer are destroyed. In the last wave of the Dark Age world (three Devourers), two of them stayed at 1,714,285 HP forever while the hits kept showing full damage numbers, and the gate could not be finished. Game settings > Gates and modes > Devourer escort shield brings back the original rule (off by default).
- **Damage numbers match the damage** (18 December): a hit on an alien held at a minimum HP (the Devourer under its escort-shield rule, the World Boss's Guardians at 1 HP) shows only what it really took, and quests and damage counters count that, not the whole hit.
- **Delta Gate protected aliens** (18 December): two protected aliens in one group (World Editor quantity 2, or Aliens per wave above 1) no longer shield each other forever; both lose the Insta-Shield when their escort is destroyed.
- **Guarded gate bosses** (18 December): Plutus, the Gygerim Overlord and other guarded gate bosses now wear a visible Insta-Shield while they cannot be damaged, and say they are vulnerable as soon as they can be hit (Plutus said it only after its Warheads were gone). The first hit on a shielded alien explains why it takes no damage, and bosses that nothing guards no longer claim they cannot be damaged.
- **Astral Ascension: empty BOUNTY tab** (18 December): between picks the tab only said "No rewards are available at the moment." It now lists what you can win: outside a run every bounty a run's rifts can give (lasers, generators and modules with their level range, ammunition and Atlas Shards with their amounts, boosters), during a run the bounty of the rift you are in, and after a cleared rift the bounties of the two gates on offer. Atlas Shard amounts include the panel's mode reward multiplier. The pick 1 of 3 itself and all payouts are unchanged.
- **Disassembly tab no longer empty** (18 December): the Assembly window's Disassembly tab said "No items" to every pilot who had never upgraded an item, because the game itself lists only upgraded ones. It now lists every unequipped item it can take apart, and taking one apart removes it and pays out at once.
- **Hermes Gate at any level** (18 December): the Hermes Gate no longer needs pilot level 23, neither in the game's Galaxy Gates window nor on the panel's Galaxy Gates page, worlds made before included.
- **Clan window with hundreds of applications** (18 December): opening the clan window held the game server for 1–4 seconds when the clan had hundreds of applications (each one looked up all pilots of the server). They are now looked up together, and the window reads only your own clan's data (about 7 times less every minute).
- **Galaxy Gate item rewards** (18 December): items other than ammunition under a gate's "Ammo and item reward" in the World Editor (resources such as the GG token, currencies, equipment) were never given. Now they are.
- **Monthly Deluxe after midnight** (18 December): a pilot who stays in the game past midnight now sees the new day's reward without logging in again. The shop's message for the pack also showed its euro price as credits.
- **Bots no longer lie about fights** (18 December): a bot you shot down no longer claims it beat you ('after I took you out on 2-4?'). Bots remember the last fight with each pilot (who won, where, when), their chat is told the record plainly, and a line claiming a win the bot never had is replaced by a fitting one such as 'rematch?'. Excuses and revenge threats are left as they are. The harsh 'says the guy I farm every day' goes only to pilots the bot has really beaten.
- **World import keeps edited gates** (18 December): importing a world (share code or file) refused every edited Galaxy Gate ("The server can't give this item yet"), and edited event gates came back with one alien per group. Both now come back as they were exported.
- **Astral Ascension: BOUNTY levels one too low** (19 December): the level ranges on the BOUNTY tab were one lower than the levels the real pick cards and the hangar show (LF-2 "8-19" instead of "9-20"); they now match.
- **Not enough euro: one message** (19 December): buying the VIP pack of the month or a World Editor product priced in euro without enough euro opened an "Item not found." window next to the right text on the screen. Now the shop's error window alone says "Not enough euro: 3.08 € of 20.00 €. Euro comes from bonus boxes." in the game's language. A once-only pack bought before now says that you already have it, and a VIP pack that cannot be extended any further says so.
- **Gate messages in your language** (19 December): Galaxy Gate and event gate messages (waves, final wave, welcome back, protected aliens, lives, the daily reset) now appear in the pilot's language in all 8 languages.
- **Recycling and Synthesis refunds** (19 December): recycling a particle cannon or breaker, or using items up in Synthesis, paid back a share of the upgrades' full price even when they had cost nothing (Free Assembly) or less (Upgrade Hour, Premium, Shop Discount): a C-Helios upgraded to level 10 for free gave 880,000 uridium back, and a discounted upgrade gave back more than it cost. Each upgrade now records what it really took and only a share of that comes back; the Restabilize window shows the same amount. Upgrades made before this fix count at their list price, and not at all while Free Assembly is on.
- **Clan window: labyrinth maps by name** (19 December): members on any of the 16 Frozen Labyrinth maps all showed "Frozen Labyrinth". Each map now shows its own name (ATLAS A, ATLAS B, ATLAS C, Cygni … Maia), the names the labyrinth's own messages use; the same in the panel's Bots page (bot list, bot window, clan window) and the group's "jumped to" line.
- **VIP pack of the month after login** (19 December): with "No ads" on, the game did not learn at login that a VIP pack of the month was running, so its window showed Buy instead of Claim and Extend, the day's reward could not be taken and Buy extended the pack again. The pack's data now always arrives at login; its window still does not open by itself.
- **Ranks follow the rank thresholds** (19 December): the rank next to your name (and the bots' ranks) can no longer go above the rank your points reach in World Editor > Rank thresholds. With bots, the place in the company can still keep it lower. The rank is recalculated at every login and map change. The thresholds card shows your pilot's current rank points and the rank they give.
- **P.E.T. experience on instant gate close** (19 December): closing a galaxy gate at once with a token now gives the P.E.T. its share of the gate's and its waves' experience, even when it is not launched; event gate completions now also give the P.E.T. its 5% of the gate experience
- **P.E.T. fuel rewards kept** (19 December): fuel from passes, quests and boxes that does not fit in a full P.E.T. tank is now kept as a reserve that refills the tank as fuel is used (it used to be lost).
- **Daily login bonus with pop-ups hidden** (19 December): with 'Hide login pop-ups' on, the daily login calendar never opened and its rewards could not be taken; the day's bonus is now collected for you when you enter space (and after midnight while you play).
- **Group chat map names** (19 December): 'member jumped to <map>' now names event, gate and mode maps in the pilot's client language, the same names the clan window uses.
- **Client 1.1.121 adapted** (20 December): its protocol is the same as 1.1.120's (no new, removed or changed messages or enum values), and the adaptation report now also lists new enum values such as ammunition, ores and effects. The six Holo designs (Epion, Frost, Osiris, Prometheus, Smite, Ullrin) are designs in 1.1.121 and now appear under Designs in the save editor. The client fixes need no change for 1.1.121.

### Panel

- **Desktop shortcut** (13 December): **Create shortcut** made a shortcut to a launcher file that is no longer there, so the shortcut opened nothing. It now opens the panel, and an update archive with the launcher's new name is accepted.
- **World Editor, Shop** (5 December): a product added in the world could not take another added product as its template (UGS-HP01 drawn like SG3N-B03); the editor dropped it and the game took the closest row. Any other product of the tab is accepted now, chosen in the product window's new **Template** field (Automatic: the closest row). Euro jackpot prices show as €, and the euro jackpot can be chosen next to credits and uridium.
- **World Editor, Boxes and Loot**: after you switched to another box and back, rewards just added to a bonus box or a keyed box vanished from view, and the next change saved the old list over them. The editor now keeps its view in step with what it saved.
- **World Editor, Spaceball**: the goal boxes' title and text no longer carry a wrong name.
- **Standard world**: quests with their own texts (the 86 quests for levels 20–28) are no longer blank in the game.
- **Character editor, Save** (8 December): the computer can lock the profile file for a moment (the panel's own status reading it, a virus scanner). The Save then answered "Access denied" although the profile was already written, and the editor stayed marked as open. The file is now written again a few times, like the game server's own saves.
- **Drone designs past the first slot** (8 December): the character editor and the Hangar page showed only a drone's first design and first look slot, while the World Editor gives up to 4 of each (the Dark Age world: 4 design slots on every drone), so designs in the other slots, e.g. Spartans, were in the game but not on the panel. Both pages now show every slot; a design picked for an empty cell goes to the drone's first free slot of its kind, as in the game.
- **Drone count** (8 December): the character editor's count said "8 / 8" with Apis and Zeus, which come on top of the drone limit; it now says "10 (8 / 8 + Apis, Zeus)". A P.E.T. above level 20 shows the level-20 picture there too.
- **Adapt card after Apply** (9 December): after **Apply the 1.1.120 protocol**, the Client page kept the client check it had been drawn with, so its card still said the server's protocol was for an older client and offered **Adapt the new client** again; each run then found 0 differences, as there was nothing left to adapt. The page is now drawn again when an Apply finishes: **Active protocol: 1.1.120. Applied; …**, with no button.
- **Pictures after a client update** (9 December): the panel's item pictures (Shop, Hangar, Skylab, World Editor) come from the pictures the plugin saves in the client folder, and a new version's folder has none until the game has run in it, so after the 1.1.120 download every picture was an empty cart. A client folder without them now gets the newest set from the other client folders, and **Update** copies the old folder's set before deleting it. At its first start the plugin saves the new version's own pictures over them, new items included.
- **Turkish**: 12 texts of the World Editor's "New map" dialog had no Turkish translation.
- **Updates card**: it showed the raw state "exists", and a key there still had its old Turkish name.
- **Panel script**: a stray bracket in the panel's script stopped the whole panel.
- **New panel script with an old panel process**: the pages no longer break; new fields are optional until the panel restarts.
- **Console window over the panel** (9 December): depending on the computer's file settings, the panel opened with a console window on top of it. The launcher now hides that window at once and carries on without it, as the desktop shortcut starts it; started from a terminal, the terminal stays.
- **World Editor cover** (13 December): picking a cover changed the small pictures but not the big one on the left until you opened another page. It now changes at once (and goes back if the save fails).
- **Auction lots without a picture or name on the panel** (15 December): the World Editor's Auction section and the in-game Auction page showed no picture for the Voyagers VIP Badge, VoG Vanguard, Return VIP Badge, Cubi Portal, Bonus Box Doppler, Solar Clash and High Score Gate Key and Extra Gold Pass lots, and no name for the two badges and the New Hope Key. They now show the same pictures, names and tooltips as the game.
- **Hermes Gate card** (18 December): the panel's Galaxy Gates page no longer says that the Hermes Gate is missing from the game's gate window (it has been there since 28 November) and no longer shows a pilot level line; its reward line shows euro jackpot amounts in €.
- **Full reset keeps the pilot profile** (19 December): the save card's **Full reset** and the character editor's **Reset all progress** wiped the pilot profile (country, city, date of birth, gender, interests, contact, status line) while the avatar stayed. The profile now stays along with the avatar, since it is personal info and not progress, and both reset texts say so.
- **World Editor: holiday periods visible** (19 December): event periods that follow a holiday (Thanksgiving, Easter, Chinese New Year) or that have a start hour used to show as empty date boxes in the World Editor. They now read e.g. "Thanksgiving −3 – Thanksgiving +8 · Every year", so an event like Spaceball no longer looks broken and gets replaced by a one-off week.
- **Adapt the new client works again** (20 December): on the Client page, "Adapt the new client" stopped at once with "exit 1" (1.1.120 and 1.1.121) because the panel could not see the disassembler module the tool needs. The tool now keeps that module in its own folder and installs it there by itself on the first run (once, about 1.3 MB). A failed run shows its reason and last lines on the card and is kept in logs/protocol_tool.log. Classes a new client changes are skipped and reported instead of stopping the run, and the card shows progress while it works.
- **Short freezes when bots fly in fixed** (20 December): a group of bot ships flying into view was built by the game in one frame (up to 0.6 s); the server now sends the nearest ships first, one or two a step, ships at the edge of the view no longer vanish and come back, and far name labels are laid out only when they near the screen. Measured with bot waves: frames over 0.25 s 9 a minute before, 0-1 after; over 0.1 s 15 before, 4 after.
- **Long freezes when bots fly in, round 2** (20 December): the game added each new letter of a bot's name to its font one by one while the name label was being drawn, which stopped a frame for up to 0.4 s; new letters are now added in batches and a label with many new letters is shown once they are in. Measured with bot waves: no frames over 0.25 s left (1-5 a minute without this fix), longest frame 0.17-0.2 s instead of 0.28-0.42 s.
- **Freezes when bots fly in, round 3** (20 December): all letters of the bots' names and clan tags are now put into the name fonts a few at a time right after login, so a ship flying in no longer brings new letters. Measured with bot waves: no frames over 0.1 s left (6-9 a minute before), longest frame 0.06 s, 88 fps.
- **World Editor: Aliens and Maps open at once** (20 December): the Aliens section took 20-45 seconds to open (the page stayed empty meanwhile) and Maps about 2 seconds, because the world was read again for every map name; both now open in a fraction of a second.
- **Particle cannon base damage in the hangar** (20 December): the hangar tooltip showed a cannon's base damage about 325 times too high (UL-Nidhogg: 10,533,894 instead of 32,406), because the game reads that value as a percent bonus on its own base; it now shows the real base damage, with the cannon's stars and upgrade level, exact to the unit at every star and level.
- **Galaxy Gates window freeze** (20 December): opening and closing the window froze the game because the client drew an invisible copy for each of Hermes' hundreds of parts; it no longer does.
- **Kronos info text** (20 December): the description no longer runs over the parts list, and the gate names are translated.
- **Expedition drop chances** (20 December): the popup showed the retriever's code as its title, white squares and coins instead of amounts and mostly no chance; it now shows the retriever's name, the amounts one run gives and a chance on every row; the button's tooltip is translated.
- **Assembly build time and limit** (20 December): in Russian the values sat outside the window; they now follow their labels in every language, and every recipe sends its build time.
- **Hangar P.E.T. picture** (20 December): a P.E.T. above level 20 showed a white rectangle; it now shows the level-20 picture.
- **Hangar stuck on Loading** (20 December): if the client's own item move gets stuck, the hangar's loading picture is cleared after 20 seconds so the next move goes through.
- **Bots that could not be clicked** (20 December): a bot given a ship object the game had used for a P.E.T. ignored every click; the stale marker is now removed.
- **Galaxy Gates: the gate after Hermes** (20 December): after Hermes had been shown, the gate selected next kept Hermes' door and space picture; they are now given back.
- **Drone design cells** (20 December): clicking a design in a drone's S2-S4 cell did not take it off (the request named the drone as the destination); it now goes back to the inventory.
- **Galaxy Gates window empty after the 1 000 energy choice** (20 December): the server could not send the gates' data once 1 000 was in the energy list, so every gate showed Hermes' ring, 0 / 999 and 0 uridium; the data is sent again, and the list shows all 5 rows.
- **Clicks on overlapping ships** (20 December): a click on a bot next to the current target could go to the target (which does nothing) or to a P.E.T.; the ship whose hull was clicked is now chosen.
- **Hangar P.E.T. tab without equipment** (21 December): a P.E.T. above level 20 showed no slots or equipment because the game knows P.E.T. data only up to level 20; level 20's data is now used.
- **Skill tree stopped at 50 points** (21 December): the game had 50 built in; the World Editor's number of pilot points (99) is now the limit in the window and in the exchange.
- **Hermes counter and 1 000-energy spins** (21 December): after a 1 000-energy spin the gate's counter did not grow and the game stalled for seconds while the log list was rebuilt line by line; the counter now follows every spin and the list is rebuilt once.
- **Long 1 000-energy spins on the server** (21 December): a spin of a gate with many parts took up to 2 seconds; it now takes a few milliseconds.
- **Bots that could not be clicked** (21 December): a ship whose pooled game object had once served a P.E.T. kept the P.E.T.'s mark, so a click on it was swallowed (about one bot in three in a crowd); the mark is now removed before every click.
- **Auto Mode left keyed boxes alone** (21 December): with no ore or target and patrol off, the ship stood still while the ticked boxes (red pirate chests ...) lay beyond the box radius; it now goes for them anywhere on the map, the radius only limits detours from other work.
- **Auto Mode: opened keyed boxes counted, keys running out shown** (21 December): the session's Boxes counter skipped keyed boxes (it showed 0 after 10,000 red chests); they are counted now. When the keys of a ticked box type run out, the journal says so once instead of the ship standing idle without a word.
- **Assembly: the right picture and the 999 limit for every ammunition** (21 December): the big picture of an ammunition recipe whose item has no video of its own (ELS, GSP, THS, AUS and COS ammunition) kept showing the item looked at before (a crate, a rocket); it shows the item's own picture now. CC-01, ICE-01, TB-01 and the Frozen Claw rocket, white squares in the list, have pictures. An ammunition recipe changed in the World Editor without a limit showed "0/0" and built one at a time; it gets 999 like the others.
- **Bots: a big pack opens quickly** (21 December): "Open" on a pack of thousands of bots seemed to do nothing: the pack's record (47 MB for 2,999 bots) was read three times, 9-14 seconds with no sign of loading. It is read once now (1-3 seconds), the bot packs page shows at once, and a loading sign appears right after the click.
- **Assembly: the right description, long names fit** (21 December): an added ammunition recipe showed the text of the recipe it was written over ("Gives 10 plasmids." under 1000x infection laser ammunition); it shows the ammunition's own description now. A long title such as "250000x Infection laser ammunition (x8)" ran past the frame; it shrinks to fit.
- **The client's version line hidden** (21 December): "DarkOrbit:1.1.121" and the time line beside it ("20:27 21 Dec") in the bottom right corner of the connection screen are no longer shown.
- **Reactors: the bay counts the cargo generators** (21 December): the card shows the bay with the generators in its slots, and the next level's bay includes them too (it showed only the level's own 350,000 under five GEM-AC+).
- **Bots: the roster of a big pack no longer freezes the panel** (21 December): the list draws 100 bots at a time with a button for more, and the search waits for a pause in typing.
- **Ship upgrade modules: no limit per type** (21 December): any number of modules of the same type (damage, HP, shield, special) can be fitted, and each one counts ("Only one module of each type" is gone).
- **Panel: a world's own map by its name** (21 December): the save card and the header showed "503" for Dark Age's Infernal; they show the map's name now.
- **Shop: the 3X level of a P.E.T. gear** (21 December): clicking 3X threw an error in the client and the window kept level 1's name and text; it shows the level now.
- **Hangar, Drones tab** (21 December): a row reused after a 4-slot drone (Apis, Zeus) keeps no empty band and no extra cells, and a hangar move whose loading picture hangs is cleared after 6 seconds instead of 20.
- **P.E.T. fights the ship's target from afar** (21 December): when the ship fired at an alien from about 1,000 away (a big boss such as the Devourer), the P.E.T. flew to it and back every second and its lasers never showed; it now keeps fighting the ship's own target up to 3,000 away from the ship.
- **Rockets fired by hand as fast as in Auto Mode** (21 December): a rocket press that reached the server a little before the reload ended was dropped, so by hand the next rocket waited a whole reload more; such a press is now fired the moment the rocket is ready.
- **Group window: the invitation mode button switches** (21 December): the client sends the mode it shows, so the button stayed on; a click now switches between "only the leader invites" and "everyone invites".
