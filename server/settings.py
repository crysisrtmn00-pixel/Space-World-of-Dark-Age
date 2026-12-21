"""Game settings (admin panel, panel/): multipliers, event selection, auction rivals and end times, server options.

The single definition of the settings is SCHEMA: the panel UI is built from it, the server reads values with get(). Values are in save/settings.json
({key: value, 'events': {event: 'on' | 'off'}}); a key missing from the file is the default, unknown ones are ignored,
numbers are clamped to the limits, a corrupt file falls back to the defaults.
Limits (2026-10-19, user request: "I can't set the uridium multiplier above 50"): 'min'..'max' is the recommended range of the panel's slider;
any value up to `limit` can be typed by hand into the number box (UPPER_LIMIT if missing). `limit` is for safety only: overflow of values that
go to the client in a 32-bit field (HP, shield, damage), the server's load (number of aliens and boxes) or a logical upper bound (number of gates).
When the file changes (saved from the panel) it is re-read within REFRESH_SEC at the latest, and takes effect while the game is open too. Each setting's
'apply_mode' says when it takes effect:
  instant   at the next event (damage, reward, box contents ...)
  map       when the map is rebuilt (map change, respawn after death): number of NPCs and boxes
  login     when re-entering the game (events are announced to the client at login; popup windows)
  restart   when the server restarts
Sub-settings (2026-10-24, user request: adjust uridium separately for boxes, aliens, gates): the multipliers in SUBS have sub-multipliers by
source (key <parent>_<source>: uridium_npc, shop_price_credits ...; in the schema they follow their parent right after it with the 'parent' and 'source'
fields). The effective multiplier is parent x sub: multiplier('uridium', 'npc'); if the source has no sub-setting, only the parent. Range,
limit and apply mode come from the parent, default x1; presets change only the parents. The panel shows the sub-settings in the
"By source" section that opens under the parent.
The game server binds the file with configure() (game.main, the --settings=<path> option or save/settings.json). While unbound
(tests, tools) all settings are defaults: the user's settings do not affect the tests.
"""
import json, os, random, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_PATH = os.path.join(HERE, 'save', 'settings.json')
REFRESH_SEC = 1.0

GROUPS = (('ship', 'Your ship'), ('combat', 'Combat and aliens'), ('reward', 'Rewards'), ('progress', 'Progression'), ('world', 'World'),
           ('gate', 'Gates and modes'), ('economy', 'Economy'), ('duration', 'Timers'), ('auction', 'Auction'), ('ui', 'Interface'),
           ('manager', 'Admin'), ('developer', 'Developer'))
RIVAL_LEVELS = ('Off', 'Timid', 'Moderate', 'Competitive', 'Aggressive')
UPPER_LIMIT = 10000.0             # the largest value multipliers can be typed by hand ('limit' if not given)
I32 = 2 ** 31 - 1               # the upper bound of a 32-bit field; values are not capped at it since 2026-11-28 (fit32.py scales the fields)


def _c(key, name, group, description, apply_mode='instant', lo=0.0, hi=10.0, step=0.1, default=1.0, limit=UPPER_LIMIT, condition=None, base=None):
    """Multiplier: a slider (lo..hi, recommended) and a number box (lo..limit) in the panel. condition: visible only while that on/off setting is on.
    base [[units, label], ...]: the panel shows and takes the value as distance units (the first one: x1 = units) instead of x1, x2 …
    (user request 2026-11-12); the file keeps the multiplier."""
    return dict(key=key, name=name, group=group, type='multiplier', default=default, min=lo, max=hi, cap=max(hi, limit), step=step,
                description=description, apply_mode=apply_mode, **({'condition': condition} if condition else {}), **({'base': base} if base else {}))


def _b(key, name, group, description, apply_mode='instant', default=False):
    return dict(key=key, name=name, group=group, type='bool', default=default, description=description, apply_mode=apply_mode)


def _n(key, name, group, description, apply_mode='instant', lo=0, hi=10, default=1, unit='', limit=None):
    """Integer (count, hours): a number box in the panel; hi is the recommended upper bound, limit the largest that can be typed by hand (hi if missing)."""
    return dict(key=key, name=name, group=group, type='number', default=default, min=lo, max=hi, cap=max(hi, limit or hi),
                unit=unit, description=description, apply_mode=apply_mode)


CLOCK_DAYS = ('Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun')


def _clock(key, name, group, description, span, default, apply_mode='instant'):
    """A moment of every hour, day or week (user request 2026-12-15 "в панеле добавь возможность изменить время окончание аукциона"):
    minutes after the start of the UTC hour (span 60), day (1440) or week (10080, counted from Monday 00:00 UTC). Type 'number', so
    clean() keeps it in 0..span-1 and an older panel still shows a plain number box; the panel shows and takes it in the computer's own
    time ('clock': panel.js settingRow, panel.py settings_summary)."""
    return dict(key=key, name=name, group=group, type='number', default=default, min=0, max=span - 1, cap=span - 1, unit='',
                clock=span, description=description, apply_mode=apply_mode)


def clock_text(v, span, offset_min=0, name=lambda x: x):
    """A _clock value as text: ':30' (hour), '22:30' (day), 'Sun 22:30' (week). offset_min: minutes east of UTC (the computer's time);
    name: the day names' translation (panel)."""
    v = (int(v) + int(offset_min)) % span
    if span <= 60:
        return ':%02d' % v
    text = '%02d:%02d' % (v % 1440 // 60, v % 60)
    return '%s %s' % (name(CLOCK_DAYS[v // 1440]), text) if span > 1440 else text


SCHEMA = [
    # ---------------------------------------------------------------- ship
    _c('ship_hp', 'Ship HP', 'ship', "Your ship's maximum HP (hull), together with formation, booster and lab bonuses. Also changes while "
                                     'the game is running.', lo=0.1, limit=1000.0),
    _c('ship_shield', 'Ship shield', 'ship', "Your ship's maximum shield (shield generators on the ship and drones, with bonuses). Also changes "
                                             'while the game is running.', limit=500.0),
    _c('ship_speed', 'Ship speed', 'ship', "Your ship's flight speed (with speed generators and bonuses). Effects like slowdowns and Fortify "
                                           'still apply.', lo=0.25, hi=3.0, limit=10.0),
    _c('shield_regen', 'Shield regeneration', 'ship', 'How fast the shield refills by itself out of combat (game value 4% per second). 0: the shield never '
                                                      'refills by itself.', limit=100.0),
    _c('repair_speed', 'Repair bot speed', 'ship', 'How fast the repair bot (REP) repairs the hull.', lo=0.1, limit=1000.0),
    _c('player_hit_chance', 'Your hit chance', 'ship', "Hit chance of your lasers, rockets and P.E.T. (game value 80%, at most 100%). x1.25: every shot "
                                                       "hits.", lo=0.1, hi=2.0, limit=100.0),
    _c('rocket_cooldown', 'Rocket cooldown', 'ship', 'Cooldown and reload time of rockets and the rocket launcher. Lower value: more frequent shots.', lo=0.05, hi=5.0, limit=100.0),
    _c('view_range', 'View range', 'ship', 'How far around your ship the server shows ships, aliens, boxes and ores (game value 1,800 units, boxes 1,000). Raise it '
                                           'when you zoom out with - in the game. Bots still decide what to attack at the game distance.', lo=1.0, hi=4.0, limit=6.0,
       base=[[1800, 'ships'], [1000, 'boxes']]),
    _c('weapon_range', 'Weapon range', 'ship', 'How far your weapons reach: lasers (game value 700), rockets (900), rocket launcher (650), '
                                               'particle cannons and Singularity drives (600) and the P.E.T.\'s lasers.', lo=0.5, hi=5.0, limit=10.0,
       base=[[700, 'lasers'], [900, 'rockets']]),
    _b('box_vacuum', 'Bonus box vacuum', 'ship', 'Bonus boxes, resource boxes (Scrapium, Mucosum …), the cargo boxes you may take (yours, your '
                                                 "group's or nobody's) and everything events drop (Spaceball, H.I.T.A.C., Chromin, map events, "
                                                 'Vortex, world boss, Galactic Strife …) around your ship are collected by themselves, without '
                                                 'flying to them; boxes opened with a key are opened only by your ship. In the game: Z turns it '
                                                 'on, X turns it off.'),
    _n('box_vacuum_radius', 'Vacuum radius', 'ship', 'How far around your ship the bonus box vacuum collects boxes (boxes are shown up to 1,000 '
                                                     'units: raise View range for more).', lo=100, hi=5000, default=1000, unit='units', limit=20000),
    _b('immune_until', 'Invulnerable ship', 'ship', 'Alien shots are shown, but your ship loses no hit points or shield.'),
    _b('infinite_ammo', 'Infinite ammo', 'ship', 'Laser ammo, rockets, launcher ammo and mines are not used up (you need at least one).'),
    _b('infinite_technology', 'Infinite tech', 'ship', 'Tech items (Energy Leech, Battle Repair Bot, Speed Burst …) are not used up when activated (you '
                                                       'need at least one). Cooldowns still apply.'),
    _b('own_mine', 'Your own mines hurt you', 'ship', 'The blast of a mine you placed also damages your ship (as in the game). When off, only aliens are '
                                                      'hit.', default=True),
    _n('on_spot_hp', 'HP on on-the-spot repair', 'ship', 'HP you get when you repair on the spot after your ship is destroyed (game value 10%; the shield '
                                                         'starts empty).', lo=1, hi=100, default=10, unit='%'),
    _n('on_spot_protection', 'Protection after on-the-spot repair', 'ship', 'How long you take no damage after repairing on the spot (game value 10 s). Ends when you fire.', lo=0, hi=60, default=10, unit='s', limit=3600),
    # ---------------------------------------------------------------- combat and aliens
    _c('npc_damage', 'Damage from aliens', 'combat', 'Damage aliens (NPCs) deal to your ship, your P.E.T. and friendly ships. 0: you take no damage at '
                                                    'all.', limit=1000.0),
    _c('player_damage', 'Damage you deal', 'combat', 'Damage you deal to aliens, players and bots with lasers, rockets, launchers, mines, Smart Bomb, '
                                                    'cannons, the P.E.T. and abilities.', lo=0.1, limit=1000.0),
    _c('npc_hp', 'Alien hit points and shields', 'combat', 'Alien hit points and shields. A lower value kills aliens faster.', apply_mode='map', lo=0.1, limit=100.0),
    _c('npc_hit_chance', 'Alien hit chance', 'combat', 'Chance that aliens hit your ship and P.E.T. (game value 60%, at most 100%). 0: they never hit.', hi=2.0, limit=100.0),
    _c('npc_speed', 'Alien speed', 'combat', 'Flight speed of aliens (stationary ones stay put).', lo=0.1, hi=3.0, limit=10.0),
    dict(key='npc_aggression', name='Alien aggression', group='combat', type='level', default=0,
         options=['By type', 'All aggressive', 'None aggressive'], colors=['', 'err', 'ok'], apply_mode='instant',
         option_description=['As in the game: aggressive types attack when they see you, the others fight back when shot.',
                           'Every alien chases and attacks you once it notices you.',
                           'No alien attacks on its own; an alien you shoot still fights back.'],
         description='Whether aliens chase you on their own (including those in gate and mode waves).'),
    _c('npc_notice', 'Alien detection range', 'combat', 'Distance at which aggressive aliens notice you and start chasing (game value 1,000 units).', lo=0.1, hi=3.0, limit=20.0),
    _c('npc_range', 'Alien firing range', 'combat', 'Distance from which aliens can fire lasers, rockets and bombs at you (game value 450 for most, 550 '
                                                   'for Kristallons, 1,000 for stationary ones; world boss attacks included).', lo=0.1, hi=3.0, limit=20.0),
    _b('slowing_shots', 'Slowing alien shots', 'combat', 'Shots from aliens such as Barb, The Stinger, Saboteur and Mindfire Behemoth slow your ship down. '
                                                        'When off, they only deal damage.', default=True),
    # 2026-12-19 "бить мобов кругом, а не таскать их за собой": read by the client plugin (OmegaOrbit.cs, its default OrbitMath.DEFAULT_DISTANCE);
    # 0 leaves the client's own escape (Patches.cs AutopilotEscape)
    _n('omega_orbit', 'Omega: circle distance', 'combat', 'Omega AutoTactic flies round the alien it attacks at about this distance and fires, so the '
                                                         'aliens stay where the fight is instead of following your ship across the map. Fast '
                                                         'ships circle wider (one lap takes at least 4 seconds); the circle always stays inside '
                                                         'your laser range. 0: the game\'s own way (the ship backs away from aliens that come '
                                                         'close).', lo=0, hi=800, default=350, unit='units', limit=3000),
    # 2026-12-19 «при бое с пришельцем во время боя переключение мышкой на другого пришельца начинало огонь моментально ... если NPC слит,
    # то есть 4 сек, чтобы переключиться на другого мышкой и атака продолжится, чтобы не надо было нажимать клавишу Ctrl»: world.autofire
    # (the server moves / starts the hero's laser itself on the selection; aliens only)
    _b('autofire_switch', 'Fire moves to the clicked alien', 'combat', 'While your lasers fire at an alien, clicking another alien moves the '
                                                                      'fire to it at once: no need to press Ctrl again. Bots and players are '
                                                                      'still attacked with Ctrl. When off, a new target stops the fire as in '
                                                                      'the original game.', default=True),
    _n('autofire_after_kill', 'Fire on the next alien after a kill', 'combat', 'When the alien your lasers fired at is destroyed, clicking '
                                                                               'another alien within this many seconds starts the fire on it '
                                                                               'by itself (no Ctrl). 0: off.', lo=0, hi=10, default=4, unit='s',
       limit=30),
    # 2026-12-20 «сделай автолок на клавише Q для ботов и для НПС самого близкого, чтобы брал, и если мочишь кого-то, то автоматом берёт в
    # лок следующую цель и бьёт непрерывно»: world.autolock (the plugin's Q sends 'ALQ') and world.chain_go (after a kill)
    _b('autolock_bots', 'Q locks enemy ships too', 'combat', 'Q locks the nearest target you can attack; Q again: the next nearest. On: aliens and '
                                                            'enemy ships (bots and players of another company not allied with your clan, or of a '
                                                            'clan at war with yours). Off: aliens only. Never your own company, clan or group, '
                                                            'nor a ship in its safe zone or under protection.', default=True),
    _b('autolock_chain', 'Lock the next target after a kill', 'combat', 'When the target your lasers fire at is destroyed, the nearest target '
                                                                        'Q could lock within the auto-lock range is locked and your lasers '
                                                                        'go on firing at it by themselves (no Ctrl), kill after kill, until '
                                                                        'nothing is in range. Ctrl or another selection stops it. Off: the '
                                                                        'fire ends with the kill.', default=True),
    _n('autolock_range', 'Auto-lock range after a kill', 'combat', 'How far from your ship the next target after a kill may be. A target beyond '
                                                                   'your laser range is locked and fired at as soon as you are close enough. 0: '
                                                                   'your laser range.', lo=0, hi=2000, default=1000, unit='units', limit=5000),
    # 2026-12-20 «сделай отключение автолока на клавишу „ ... если автолок отключен то корабль не должен прыгать на другие цели»: the switch
    # (world.chain_note / chain_go / autolock_tick) and its key in the game (the plugin's Autolock.cs AutolockSwitch writes autolock_on into
    # this file, as I does for target_info). The key options are appended-only (a saved choice keeps its key): ' is "Э" on the Russian
    # layout; none of them is in the client's key bindings nor among the plugin's other keys (Q, Z, X, I, the kamikaze key, + / -).
    _b('autolock_on', 'Auto-lock', 'combat', 'On: after a kill the nearest next target is locked and fired at by itself (see "Lock the next target '
                                             'after a kill"). Off: after a kill your ship never locks or fires at another target by itself; click the '
                                             'next target to fire at it (an alien clicked within "Fire on the next alien after a kill" is fired at at '
                                             'once). Q locks the nearest target and switches the auto-lock on; the auto-lock off key (Ё) switches it '
                                             'off.', default=True),
    dict(key='autolock_key', name='Auto-lock off key', group='combat', type='level', default=10,
         options=['Off', "'", ';', '[', ']', '\\', 'P', 'U', 'Y', 'O', '` (Ё)'], colors=['', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info'],
         apply_mode='instant',
         description="In the game this key switches the auto-lock off (a message on screen says so); Q switches it on again. ` is the key left of 1 "
                     "(Ё on the Russian layout, the default); ' is the key next to Enter (Э). The state is kept between sessions."),
    _b('company_pvp', 'Attacking your own company', 'combat', 'You can attack players and bots of your own company and of allied clans (alliance or '
                                                             'non-aggression pact): forbidden on the X-1 and X-2 maps; destroying your own company\'s '
                                                             'pilots brings a penalty. Your own clan and group are never attacked. When off, you cannot '
                                                             'attack them (except clans at war).', default=True),
    # 2026-12-18 "пусть боты станут агрессивнее друг к другу на всех картах": bot/abstract_sim.BOT_PVP (ship.pvp_target on your map,
    # manager.pvp_tick on the others); 0 is the behaviour before that day
    # 2026-12-19 "приоритет это вражеские боты потом мобы ... пвп и 4-5 ... спейсбол": above 0 enemy bots first on 4-X (ship.enemy_bot_first)
    dict(key='bot_pvp', name='Bots fight each other', group='combat', type='level', default=1,
         options=['Rarely', 'Often', 'Very often', 'All the time'], colors=['', 'info', 'err', 'err'], apply_mode='instant',
         option_description=['As before December 18: two enemy bots that meet seldom fight.',
                           'Enemy bots that meet start a fight about four times as readily and take on a slightly stronger one.',
                           'Ten times as readily, also against a clearly stronger bot.',
                           'An enemy bot in sight is attacked within seconds unless it is far stronger.'],
         description='How readily bots attack the bots of the other companies, on every map: the one you are on and the ones you do '
                     'not see. From Often up a bot also leaves a box for a fight with an enemy in sight, and on the war maps (4-1 to 4-5) '
                     'enemy bots come first: a bot leaves an alien or the Spaceball for an enemy bot in sight. They still never attack their '
                     'own company, clan or allies, nor a bot in its safe zone, and they judge whether to attack you as before.'),
    # 2026-12-19 "Если кто-то получает урон на пвп картах то он не может прыгнуть через порт ... боты прыгают если я стреляю в них":
    # combat_items.pvp_portal_lock (World.jump, the jump CPU, bot ships' portal jumps, flight and logout); was the jump CPU's combat_sec (5 s)
    _n('pvp_portal_lock', 'Portal lock after PvP damage', 'combat', 'On the war maps (4-1 to 4-5) a ship hit by a player or a bot cannot jump '
                                                                    'through a portal or with a jump CPU until this many seconds have passed '
                                                                    'without such a hit. For you, firing at a player or a bot also counts. '
                                                                    'Bots under fire stay and fight or flee on the map. The 4-5 portals to the '
                                                                    'pirate maps stay open. 0: no lock.', lo=0, hi=60, default=15, unit='s',
       limit=3600),
    _c('radiation', 'Radiation damage', 'combat', 'Hull damage from radiation outside the map border. 0: radiation does no harm.', lo=0.0, hi=5.0, limit=100.0),
    _c('cbs_hp', 'Clan Battle Station HP', 'combat', "Health and shield of every Clan Battle Station module (yours, bot clans' and rival clans'). When "
                                                     "changed, the modules' current health scales proportionally; in-game bars refresh when you re-enter "
                                                     'the map or a module is hit.', apply_mode='map', lo=0.1, hi=10.0, limit=1000.0),
    _c('cbs_damage', 'Clan Battle Station damage', 'combat', 'Damage dealt by the weapon modules of every Clan Battle Station (to aliens, and by a rival station '
                                                            'to you).', lo=0.0, hi=10.0, limit=1000.0),
    _b('cbs_deflector', 'Battle station shields', 'combat', "Other clans' Clan Battle Stations are protected by their deflector shield while it is up. When off, their deflectors don't stop your attacks: a station another clan has just built can be destroyed at once and the asteroid taken. Your own station's deflector still protects it.", default=True),
    # ---------------------------------------------------------------- rewards
    _c('credits', 'Credit gain', 'reward', 'Credits earned from aliens, boxes, missions, gates and events (sales and refunds excluded).', hi=50.0, limit=100000.0),
    _c('uridium', 'Uridium gain', 'reward', 'Uridium earned from aliens, boxes, missions, gates and events.', hi=50.0,
       limit=100000.0),
    _c('ep', 'Experience (EP) gain', 'reward', 'Experience points earned: how fast you level up.', hi=50.0, limit=100000.0),
    _c('honor', 'Honor gain', 'reward', 'Honor points earned.', hi=50.0, limit=100000.0),
    _c('collecting', 'Collected item amount', 'reward', 'Ammo and items in boxes, ore in alien cargo boxes and from mining, extra alien rewards (Palladium, '
                                                        'event currency …). Credits and uridium from boxes use their own multipliers.', hi=50.0),
    _c('mode_reward', 'Quest, gate and event item rewards', 'reward', 'Amount of ammo, resources, keys and tech items given by quests, Galaxy Gates, event gates, modes '
                                                                      '(Astral, EBL, Mimesis, Galaxy Trek …), Urgent Missions and Dispatch. Single items such as ships, '
                                                                      'lasers and designs stay at one; money and EP use their own multipliers.', hi=50.0),
    _c('drop', 'Item drop chance', 'reward', 'Chance that aliens drop boosters, equipment, resources and event boxes; Galaxy Gate lucky rewards '
                                             '(at most 100%).', hi=20.0, limit=1000.0),
    _b('x1_cargo', "Reduced X-1 cargo and rewards at high level", 'reward', "On X-1 maps the aliens' cargo boxes shrink as your level rises (level 7: 50%, 10 and up: none), and "
                                                                            "on your own X-1 map kill rewards drop too (level 15 and up: none; as in the game). When off, full "
                                                                            "cargo and rewards at every level.", default=True),
    _b('tag', 'Alien tagging', 'reward', 'The first to fire at an alien tags it: its reward, quest count and cargo box belong to them (or '
                                            'their group), even if someone else finishes it. The tag drops if its owner does not hit for 15 '
                                            'seconds. If off, the reward goes to whoever lands the last hit.',
       default=True),
    _b('player_tag', "Player takes the bot's tag", 'reward', "If you shoot an alien that a bot has tagged, the tag passes to you: reward, quest count and cargo "
                                                             "box become yours (bots in your group still share). Not for aliens fought together such as Cubikon, "
                                                             "Mindfire Behemoth and world bosses: there the reward is split between players and bots by damage "
                                                             "dealt, and the cargo box goes to the top damage dealer. Has no effect while alien tagging is off.", default=False),
    _b('group_split', 'Shared rewards on group aliens', 'reward', 'Cubikon, Ice Meteoroids, Hitac and world bosses: the reward is split '
                                                                  'between players and bots by damage dealt, and the cargo box goes to the '
                                                                  'top damage dealer. If off, they follow the usual tagging rule: whoever '
                                                                  'tags it gets everything (handy for levelling up a friend).', default=True),
    _b('cargo_ownership', 'Cargo box ownership', 'reward', "An alien's cargo box belongs to its owner only; others see it in blue (if the game's Settings > "
                                                           "Display option for other players' cargo boxes is on). Collecting the box of someone from your own "
                                                           "company costs honor: 10 for the first that day, twice as much each time. If off, anyone can collect "
                                                           "it with no penalty.", default=True),
    _b('jackpot', 'Euro jackpot in bonus boxes', 'reward', 'As in the old game, bonus boxes sometimes hold a few euro cents. The total '
                                                            'shows in the User window in the game (under the booty keys) and in the log.',
       default=True),
    _n('jackpot_chance', 'Jackpot chance', 'reward', 'Chance that a bonus box holds euro cents.', lo=0, hi=100, default=5, unit='%'),
    _n('jackpot_cents', 'Jackpot per box', 'reward', 'Largest amount in one box, in euro cents (each find is 1 cent up to this).',
       lo=1, hi=100, default=5, unit='cents', limit=10000),
    # ---------------------------------------------------------------- progress
    _c('drone_xp', 'Drone experience', 'progress', 'Points your drones earn when you kill aliens: how fast drones level up.',
       hi=50.0),
    _c('pet_ep', "P.E.T. experience", 'progress', "Experience your P.E.T. earns (game value 5% of the EP you earn): how fast the P.E.T. levels up.", hi=50.0),
    _c('season_points', 'Season Pass points', 'progress', 'Points earned from Season Pass missions: how fast you level up the season.',
       hi=50.0),
    _n('season_duration', 'Season Pass duration', 'progress', "Length of a season. The season starts from day 1 on the save's first login; when it ends, unclaimed "
                                                              'rewards are booked and the next season starts (about 3 months in the real game). A change also '
                                                              'applies to the running season.',
       lo=1, hi=180, default=7, unit='days', limit=3650),            # 7 days (user request 2026-11-24: "длительность 7 дней а не 90")
    _n('battle_pass_duration', 'Battle Pass duration', 'progress', "Length of the Battle Pass. When an event with a pass opens, the save's pass starts from day 1 and "
                                                                   "runs together with the event for this long (even if its calendar period ends sooner); one pass at a "
                                                                   "time (about 2 weeks in the real game).", lo=1, hi=60, default=14, unit='days', limit=365),
    # user request 2026-11-24 "сделать дни и для пропусков Voyagers и Trinity" (mode_passes.py)
    _n('mode_pass_duration', "Voyagers' and Trinity pass duration", 'progress', "Length of the Voyagers' Ascent and Trinity Trials passes. 0: the "
                                                                              "calendar month (a new pass on the 1st, as in the real game); otherwise a new "
                                                                              "pass every N days, counted from Monday 1 January 2024 (7: every Monday). When "
                                                                              "a pass ends, its points, level, claimed rewards and VIP reset. A change keeps "
                                                                              "the running pass until the end of the current period of the new length.",
       lo=0, hi=90, default=0, unit='days', limit=3650),
    _c('booster_power', 'Booster strength', 'progress', 'The bonus of boosters (damage, HP, shield, EP, honor …) and the cap of each type. x2: a 10% damage '
                                                        'booster gives 20%.', hi=10.0, limit=100.0),
    # on by default since 2026-12-19 (user report "в панели чтобы получить наивысший ранг нужно больше очков": the ship showed General
    # with 83,686 rank points while the World Editor's thresholds asked 4,200,000 for it)
    _b('level_rank_threshold', 'Level Based Rank Threshold', 'progress', 'Your rank cannot go above the one your rank points reach on the World '
                                                                         "Editor's rank thresholds, even when your place in the company is higher "
                                                                         '(the same applies to bots); with bots the place in the company can still '
                                                                         "keep it lower. When off, only the place among the company's pilots "
                                                                         "decides the rank, so the company's best pilot is Chief General even at "
                                                                         'a low level. Without bots the thresholds always apply.', default=True),
    # ---------------------------------------------------------------- world
    _c('box_abundance', 'Bonus box abundance', 'world', 'Number of bonus boxes on the maps (event boxes included).',
       apply_mode='map', hi=10.0, limit=100.0),
    _c('box_respawn', 'Box respawn time', 'world', 'Time until a collected box is replaced. Lower value: sooner.', lo=0.01, hi=5.0, limit=100.0),
    _c('npc_count', 'Alien count', 'world', 'Number of aliens on the maps (bosses included; gate and mode waves excluded).',
       apply_mode='map', hi=5.0, limit=50.0),
    _c('npc_respawn', 'Alien respawn time', 'world', 'Time until a dead alien is replaced. Lower value: sooner.', lo=0.01, hi=5.0, limit=100.0),
    _c('ore_abundance', 'Ore abundance', 'world', 'Number of collectable ores (Prometium, Endurium, Terbium …) on the maps.',
       apply_mode='map', hi=10.0, limit=50.0),
    _c('ore_respawn', 'Ore respawn time', 'world', 'Time until a collected ore is replaced. Lower value: faster.', lo=0.01, hi=5.0, limit=100.0),
    _n('max_quests', 'Quests at the same time', 'world', 'How many quests you can run at the same time in the quest window (game value 5). When all slots are '
                                                         'taken, no new quest can be accepted until one is completed or cancelled. Lowering it does not '
                                                         'cancel running quests.', lo=1, hi=10, default=5, unit='quests', limit=100),
    _b('campaign', 'Starter campaign', 'world', 'The "Level N" starter quests are always shown in the quest window. When off, they show only for the '
                                                'first month and only if chosen when the save was created; a running quest can always be finished.'),
    _b('jump_deviation', "Jump CPU occasionally misjumps", 'world', "With a small chance (2%) the jump CPU takes you to the Cubikon Graveyard (as in the game). When "
                                                                    "off, it always goes to the map you picked.", default=True),
    _b('pack_limit', 'Unique packages once', 'world', "Shop packages containing a ship, ship design, formation, P.E.T. or unique drone (Defcom-Raven, "
                                                      "Stellar, Dusklight …) can be bought once, as in the game, and then leave the list. When off they "
                                                      "can be bought again (content you already own is skipped).", default=True),
    _b('portal_hangar', 'Hangar at portals', 'world', "You can also open the hangar and change equipment in the safe zone of portals (convenience; in the "
                                                      "real game only at the station). When off, only at the station.", default=True),
    _b('clan_cooldown', 'Clan 48-hour rules', 'world', 'After leaving a clan you cannot found or join another clan for 48 hours; the clan name/tag can only '
                                                       'be changed every 48 hours. When off there is no waiting time.', default=True),
    # clan and group size (player requests 2026-11-28: "Option in panel to increase clan members from 50 to 300", "... group members to 32")
    _n('clan_max_members', 'Clan members', 'world', 'Most players in one clan (game value 50): your clan, rival and bot clans. Lowering it removes '
                                                    'nobody; a full clan just takes no new member.', lo=5, hi=300, default=50, unit='players', limit=300),
    _n('group_max_members', 'Group members', 'world', 'Most players in one group (game value 8). The game\'s group window grows with every member.',
       lo=2, hi=32, default=8, unit='players', limit=32),
    # ---------------------------------------------------------------- gates and modes
    _c('gate_part', 'Gate part chance', 'gate', "Chance of getting a gate part per energy in the Galaxy Gate generator (the game's value is 13%; the "
                                                "window's odds list changes too).", lo=0.1, hi=7.0, limit=1000.0),
    _n('duplicate_to_missing', 'Duplicate part becomes a missing one', 'gate', 'When you draw a gate part you already have, the chance that you get a missing part instead (game '
                                                                               'value 50%). 100%: no duplicate parts at all (until the gate is built).', lo=0, hi=100,
       default=50, unit='%'),
    _c('gate_energy', 'Gate energy amount', 'gate', 'Amount of free Galaxy Gate energy from bonus boxes (the Palladium trade at the 5-2 merchant and '
                                                    "packages don't change).", hi=20.0),
    _c('gate_price', 'Gate prices', 'gate', 'Uridium price of energy in the Galaxy Gate generator and of extra lives at a gate. 0: free.', hi=5.0, limit=300.0),
    _c('gate_lives', 'Lives in gates', 'gate', 'Lives given when a Galaxy Gate or an event gate (Plutus, Quarantine …) is prepared (game value 5 '
                                               'for most gates).', lo=0.2, hi=10.0, limit=1000.0),
    _b('infinite_lives', 'No lives lost in gates', 'gate', 'Being destroyed in a Galaxy Gate or an event gate costs no life: the gate is never lost.'),
    _c('wave_aliens', 'Aliens per wave', 'gate', 'Number of aliens in the waves of Galaxy Gates, event gates and modes (Astral, EBL, Voyagers, '
                                                 'Trinity, Echoes). Guarding bosses stay single.', lo=0.1, hi=5.0, limit=20.0),
    _c('wave_wait', 'Pause between waves', 'gate', 'Start, sub-wave and break times of gate and mode waves (Galaxy Gate: start 6 s, break 30 s). 0: no '
                                                   'waiting.', hi=5.0, limit=100.0),
    # user report 2026-12-16 (the Zeta Devourer took hits but its HP never went down): off by default, the old rule as an option (galaxy_gates.py)
    _b('devourer_escort_shield', 'Devourer escort shield (Zeta Gate)', 'gate',
       "The Zeta Gate's original rule for the Devourer: while one of its escort groups is alive, an Insta-Shield absorbs all damage (the hits show "
       "0); when the group is destroyed the shield drops for a few seconds (Pause between waves), and the Devourer's hull cannot fall below the "
       'share of the groups still to come, so it can only be destroyed after the last group. Off: the Devourer takes damage like any other '
       'alien; its escort groups still come one after another and the wave ends when they and the Devourer are destroyed.'),
    # user request 2026-12-19 (screenshot 37, «и возможность проходить все GG»): Omega AutoTactic plays the gates to the end (omega_gates.py)
    _b('omega_gates', 'Omega in gates', 'gate',
       'Omega AutoTactic plays Galaxy Gates and event gates to the end: inside a gate it destroys every wave and takes the portal to the '
       'next one (Kuiper and the event gates too). When the ship is destroyed in a gate while Omega runs, it is repaired at the base after '
       'a few seconds and, while the gate has lives, goes back in through the gate\'s portal with Omega switched on again. Off: as the '
       'game alone does it, Omega stops when the ship is destroyed and does not take the next wave\'s portal in Kuiper and the event gates.',
       default=True),
    dict(key='omega_gate', name="Omega's gate", group='gate', type='level', default=0,
         options=['Off', 'Any prepared gate', 'Alpha Gate', 'Beta Gate', 'Gamma Gate', 'Delta Gate', 'Epsilon Gate', 'Zeta Gate', 'Kappa Gate',
                  'Lambda Gate', 'Kronos Gate', 'Hades Gate', 'Kuiper Gate', 'Hermes Gate'],
         colors=['', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info'],
         apply_mode='instant',
         description="When you switch Omega AutoTactic on (APPLY AND START or F12) on the map where this gate's portal stands (your "
                     "company's X-1), the ship goes into the gate if it is prepared and has lives, and Omega plays it (see Omega in gates). "
                     'Any prepared gate: '
                     'the first prepared one in the order of the Galaxy Gates window, then the open event gates. Off: Omega stays on the map.'),
    _b('no_entry_limit', 'No gate and mode entry limits', 'gate', 'Event gates have no daily, yearly or one-time entry limits and no cooldowns; the free entries of '
                                                                  'Voyagers and Trinity never run out.'),
    _n('gate_bonus_count', 'Galaxy Gates with a bonus', 'gate', 'Number of gates in the gate window that have a timed bonus reward at the same time. Gates and '
                                                                'rewards are picked at random at the start of each period; finish a gate before the period ends '
                                                                '(Dispatch gate missions included) to get the bonus once. 0: no bonus.', lo=0, hi=11, default=3, unit='gates'),
    _c('gate_bonus_multiplier', 'Gate bonus amount', 'gate', 'Size of the gate bonus (honor, uridium, ammo, log disks, keys); single items such as lasers and '
                                                             'designs stay at one.', lo=0.1, hi=20.0),
    _n('gate_bonus_hours', 'Gate bonus period', 'gate', 'How often the bonus gates change (aligned to midnight; 24: every day). Changing it renews the '
                                                        'selection right away.', lo=1, hi=168, default=24, unit='hours', limit=8760),
    # ---------------------------------------------------------------- economy
    _c('shop_price', 'Shop prices', 'economy', 'Price of everything sold in the shop for credits and uridium.', lo=0.0,
       hi=5.0, limit=1000.0),
    # the client's "Monthly Deluxe" (VIP pack of the month) window, bought with the bonus-box euro jackpot (user request 2026-12-18):
    # the package's price in every world, whatever the World Editor's shop says (shop.Shop.world_price); daily_rewards.DELUXE_DAYS
    _n('monthly_deluxe_price', 'Monthly Deluxe price', 'economy', 'Price of the Monthly Deluxe Pack (the VIP pack of the month window) in euro of '
                                                                  'the bonus-box jackpot (the € in the User window). The pack gives 10,000 '
                                                                  'uridium and a daily login reward for 30 days; one bought while it runs '
                                                                  'adds 30 days. 0: free.', lo=0, hi=100, default=10, unit='€',
       limit=100000),
    _b('event_looks_in_shop', 'Event designs in the shop', 'economy', "Ship, drone and P.E.T. designs from events (Galactic Strife's Arios and Neikos, Trial of Terrors' "
                                                                      "Dusklight, past seasons' designs …) are sold in the shop. If turned off they are hidden in the shop "
                                                                      "and can't be bought; they are earned only in their own events: Battle Pass key exchange, event and "
                                                                      "booty boxes, GG weekend gates, Season Pass. The shop's own designs are always sold.",
       default=True),
    _c('service_price', 'Service fees', 'economy', "P.E.T. slots, repair and fuel; Skylab upgrades, instant finish, fast transport and robots; ship "
                                                   "warp. 0: free.", hi=5.0, limit=1000.0),
    _c('repair_cost', 'Repair cost after death', 'economy', 'Uridium cost of repairing at the portal and on the spot.',
       lo=0.0, hi=5.0, limit=1000.0),
    _c('ore_price', 'Ore sell price', 'economy', 'Credits and uridium you get for ores sold at the refinery (also shown in the window).', hi=10.0, limit=10000.0),
    _c('cargo', 'Cargo capacity', 'economy', "The ship's cargo space (together with Logistics, the cargo CPU and the P.E.T. protocol).",
       lo=0.5, hi=10.0, limit=1000.0),
    _b('infinite_cargo', 'Infinite cargo', 'economy', 'Cargo never fills up: every box and ore can always be collected without a "cargo full" warning.'),
    _b('infinite_pet_range', 'Infinite P.E.T. locator range', 'economy', "The P.E.T.'s enemy and resource locator gears point to the nearest target on the map with no range "
                                                                         "limit."),
    _b('assembly_free', 'Free Assembly', 'economy', 'No materials are spent in the Assembly and Upgrade/Disassembly tabs; the client shows every '
                                                    'material as sufficient. Production and wait times and daily use limits stay the same.'),
    _b('legacy_upgrade', 'Old upgrade system', 'economy', "Item upgrades as in 2018, with uridium only: the Assembly's Upgrade tab no longer asks for ABR, "
                                                          "Indoctrine Oil, Diametrion or other materials. The price is the old Item Upgrading's 100% success "
                                                          "price (3,905 U. for level 2, +435 per level; 104,250 U. in total up to 16). Also changes while the "
                                                          "game is running."),
    _c('legacy_upgrade_price', 'Old upgrade prices', 'economy', 'Uridium price of upgrades in the old system (the Upgrade Hour discount still applies). 0: free.',
       lo=0.0, hi=5.0, limit=1000.0, condition='legacy_upgrade'),
    # the Assembly's Disassembly tab (user report 2026-12-18: «Разборка» was empty; upgrades.dis_table, plugin Disassembly.cs)
    _b('disassembly_plain', 'Disassembly of never-upgraded items', 'economy', "The Assembly's Disassembly tab also lists items that were never "
       "upgraded (the game itself lists only upgraded ones). They give back half of the resources of their Assembly recipe and the first "
       "upgrade material of their class, with no fee.", default=True),
    _n('disassembly_refund', 'Disassembly refund', 'economy', "Share of what an item's upgrades cost (credits, uridium, materials) that "
       "disassembling it gives back, on top of its other returns. Above 45% upgrading and disassembling while discounts run earns uridium.",
       lo=0, hi=45, default=40, unit='%', limit=100),
    # user request 2026-12-20 «добавления всех уриковых предметов в разборке»: every item sold for uridium is in the tab (upgrades.uri_prices)
    _n('disassembly_uri_share', 'Disassembly: uridium back', 'economy', "Share of its uridium shop price that disassembling an item sold for "
       "uridium gives back (CPUs, robots, ship upgrades, drone and P.E.T. designs, P.E.T. gears, lasers, shields ...), on top of its other "
       "returns. At 70% or more buying during discounts and disassembling would earn uridium.", lo=0, hi=50, default=10, unit='%', limit=69),
    _c('pet_fuel', 'P.E.T. fuel use', 'economy', "The P.E.T.'s fuel use per minute. 0: it uses no fuel.", lo=0.0, hi=5.0,
       limit=100.0),
    _c('skylab_production', 'Skylab production', 'economy', 'Hourly output of Skylab collectors and refineries.', hi=20.0),
    _b('skylab_auto_build', 'Skylab auto-build', 'economy', 'Skylab modules are upgraded by themselves whenever the credits and the ore in the '
                                                           'Skylab storage are enough: the solar module first when energy runs short, the base module '
                                                           'when it holds the others back, then the lowest module. Works in the game and on the '
                                                           "panel's Skylab page."),
    _n('skylab_auto_keep', 'Credits kept by auto-build', 'economy', 'Skylab auto-build never spends below this many credits.', lo=0,
       hi=100000000, default=0, unit='C', limit=10 ** 15),       # credits are 64-bit: up to 10^15 like the editors (was 2,000,000,000)
    _c('skylab_storage', 'Skylab storage capacity', 'economy', 'Capacity of the Skylab storage for each resource.', hi=20.0,
       limit=1000.0),
    # ---------------------------------------------------------------- timers
    _c('cooldown', 'Crafting and waiting times', 'duration', 'Assembly crafting, Skylab upgrades and transport, Dispatch missions, item upgrades, reactor delivery and research. Lower value: '
                                                         'faster (applies to newly started ones).', lo=0.0, hi=5.0, limit=100.0),
    _c('skill_cooldown', 'Ability and item cooldowns', 'duration', "Cooldown of ship abilities, CPUs, mines, Smart Bomb, Insta-Shield, tech items and special rockets.", lo=0.05, hi=5.0, limit=100.0),
    _c('booster_duration', 'Booster duration', 'duration', 'How long boosters stay active (applies to newly activated ones).', lo=0.1,
       hi=10.0, limit=1000.0),
    _b('no_level_limit', 'No level restrictions', 'duration', "Portals and the jump CPU have no level requirement: you can enter every map. "
                                                              "Reactors, their cargo generators and research need no pilot level either."),
    _b('session_always_open', 'Session events always open', 'duration', 'Events that open at set hours (Vortex of Greed, Treacherous Domain, Mimesis Mutiny) stay open for '
                                                                    'the whole event: the portal is always open, and a session, battle or run starts when you enter. '
                                                                    "Event aliens (Curcubitor, Agatus, Lanatum, Chaos Protegit) also spawn outside the game's hourly "
                                                                    'windows.'),
    # ---------------------------------------------------------------- auction
    dict(key='auction_rivals', name='Virtual rivals', group='auction', type='level', default=0,
         options=list(RIVAL_LEVELS), colors=['', 'ok', 'ok', 'info', 'err'], apply_mode='instant',
         option_description=['No rivals: only you place bids.',
                           'They place small bids now and then; they never outbid you, so any lot you bid on is yours.',
                           'More frequent and slightly higher bids; they still never outbid you.',
                           'When you outbid them they answer after a while. Go past their budget and the lot is yours; if you lose, your credits come back.',
                           'They answer very often, quickly and with big budgets. Bid well to keep the lot.'],
         description='Virtual bidders who compete with you at the auction. Timid and Moderate: they bid a little but '
                  'never outbid you, so any lot you bid on is yours. Competitive and Aggressive: they answer when you '
                  'outbid them; unless you go past their budget you may lose the lot (your credits come back). Off '
                  'while a bot pack is running in the world: the bots bid instead.'),
    # user request 2026-12-15 "в панеле добавь возможность изменить время окончание аукциона" (auction.period_end; the defaults are the
    # game's values of data/social.json auction.end_time: minute 30, 22:30 UTC, Sunday 22:30 UTC; a change moves the running bids,
    # auction.move_bids)
    _clock('auction_hour_end', 'Hourly lots end', 'auction', "Minute of every hour at which the hourly lots end, in this computer's time "
                                                           '(game value: minute 30 UTC). A change applies at once: the running hour ends '
                                                           'at the next new end time, and bids already placed stay in it.', 60, 30),
    _clock('auction_day_end', 'Daily lots end', 'auction', "Time of day at which the daily lots end, in this computer's time (game value: "
                                                         '22:30 UTC). A change applies at once: the running day ends at the next new end '
                                                         'time, and bids already placed stay in it. The game keeps the time in UTC, so '
                                                         'with summer time it moves by an hour on your clock.', 1440, 22 * 60 + 30),
    _clock('auction_week_end', 'Weekly lots end', 'auction', "Day and time at which the weekly lots end, in this computer's time (game "
                                                           'value: Sunday 22:30 UTC). A change applies at once: the running week ends at '
                                                           'the next new end time, and bids already placed stay in it. The game keeps the '
                                                           'time in UTC, so with summer time it moves by an hour on your clock.',
           10080, 6 * 1440 + 22 * 60 + 30),
    # ---------------------------------------------------------------- interface
    _b('dark', 'Dark maps (flashlight)', 'ui', 'On the Trial of Terrors gate maps the screen goes dark and only the direction your ship faces is '
                                               "lit (the client's flashlight effect). Turn it off for bright maps.", apply_mode='map',
       default=True),
    _b('cinematic', 'Cinematic boss entrances', 'ui', "When an event boss spawns and in a Galaxy Gate's last wave, the camera turns to the boss for a few "
                                                      'seconds (controls are locked meanwhile), then returns to your ship.', default=True),
    _b('hints', 'Beginner tips', 'ui', "Tip windows when something happens for the first time (cargo full, out of ammo, another company's "
                                       'map) and as you level up, plus a description of the running event. Each shows once; tips you closed '
                                       'stay closed and can be reread in the tip archive.', default=True),
    _b('kill_streak', 'Kill streak announcements', 'ui', 'Destroy aliens in quick succession to get the "Triple Kill", "Unstoppable", "Godlike", "Like a '
                                                         'Boss" announcement and sound (3, 6, 10, 15 kills; at most 10 s apart).'),
    _b('no_ads', 'Hide login pop-ups', 'ui', 'The daily bonus, tip and Season Pass windows that open at login are not sent (you can still open '
                                             'them from the menus; the daily login bonus is collected for you).', apply_mode='login'),
    # player requests 2026-11-28 (buff_panel.py and the plugin's BuffPanel.cs, PetKamikazeKey.cs, EffectStyle.cs)
    _b('buff_timers', 'Buff timers', 'ui', "A small panel in the game lists the buffs the game shows no timer for, with their level and the time "
                                          'left: Asmodeus Fervor, company winner bonuses and the effects on your ship (slowed, frozen, '
                                          'weakness …).', default=True),
    # player request 2026-12-08 ("How can I turn this off?"; world.target_info_tick, the plugin's TargetInfoKey.cs)
    _b('target_info', 'Target HP and shield in numbers', 'ui', "The selected alien's or bot's HP and shield in numbers in the message line "
                                                             '(when they change, at most once a second). In the game: I turns it on or off.',
       default=True),
    # user request 2026-12-12 "найди на моем пк клиент и извлечь из него таргет и лог и бэкграунд бои и бэкграунд корабли и добавь комне
    # в space world с возможностью отключение": the reference client's Target window, Log and background life rebuilt by the plugin (TargetWindow.cs,
    # LogWindow.cs, HudKit.cs, BgAmbience.cs); it reads these five live through PanelSettings (its defaults = these), the server does not
    # 2026-12-15 (user 2026-12-13: «таргет окно пропало после нажатие закрыть оно не свернулась как все значки а просто пропало»): the
    # plugin adds the Target window's own crosshair icon to the client's menu itself, the last of the icon column at the left edge
    # (TargetWindow.cs, MenuColumn.cs); the × folds the window into it, the icon opens and closes it, off: no window and no icon. The server
    # sends no menu item for it and still does not read this setting
    _b('target_window', 'Target window', 'ui', "A window with the selected alien's, ship's or station's picture, name, hit points, shield and "
                                               'nano hull in numbers. Its × folds it into a crosshair icon at the bottom of the icon column at '
                                               'the left edge; the icon opens and closes it. Drag it by its title.',
       default=True),
    # user request 2026-12-19 (a screenshot: "cred, uri, exp, hon" under the window's shield bar): the server tells the plugin what a kill
    # pays this pilot once per selection (target_rewards.py, '0|OO|LOOT|' line, always sent); the plugin reads this live (TargetWindow.cs)
    _b('target_rewards', 'Kill rewards in the Target window', 'ui', 'Under the bars of the Target window: the credits, uridium, experience '
                                                                    'and honor that destroying the selected alien gives you now (with your '
                                                                    'boosters, formation, skills, event and panel multipliers and your '
                                                                    'share in a group); for a pilot, the experience and honor, or the '
                                                                    'penalty for one of your own company.',
       default=True),
    _b('log_window', 'Log and gains bar', 'ui', 'A tab at the top centre: the credits, uridium, experience, honor, ores and items you gain add '
                                                'up in it for a few seconds; a click opens the log with the time of every line. Drag it by the tab.',
       default=True),
    # user request 2026-12-13 "убери эти надписи" (a screenshot: the client's own "Получено …" lines under the gains bar): while the Log tab
    # shows, the client's on-screen line of each gain the bar and the log already have is left out (LogWindow.KeepLine); on: shown too
    _b('gain_lines', 'Gain lines on screen', 'ui', 'The game\'s own lines at the top centre for each gain ("Received 1400 URI!", ammunition, extra '
                                                   'energy, ores …). Off: while the gains bar shows, the gains are only in the bar and its log; '
                                                   'with the bar switched off the lines always show.',
       default=False),
    _b('bg_ships', 'Background ships', 'ui', "Far-away ships in the map's background (2D view): the map's aliens drifting slowly and pilots of "
                                             'the three companies flying past. Only a picture: they cannot be clicked and are not on the '
                                             'minimap. Never in gates or instances; on 4-1 to 4-4 only pilots.', default=True),
    _b('bg_battles', 'Background battles', 'ui', "Far-away fights in the map's background (2D view): squads of two companies fighting each other "
                                                 'or attacking an alien, with lasers and explosions. Only a picture: nothing in them can be '
                                                 'clicked. Never in gates or instances.', default=True),
    dict(key='bg_density', name='Background life', group='ui', type='level', default=1, options=['Calm', 'Normal', 'Busy'],
         colors=['', 'info', 'info'], apply_mode='instant',
         description='How busy the background ships and battles are: Calm half as many, Busy half again as many. With many ships around you '
                     'or when the game runs slowly they thin out by themselves.'),
    # F added and made the default on 2026-11-28 ("Добавь камикадзе на клавишу F"); appended so that a choice already saved keeps its letter
    dict(key='pet_kamikaze_key', name='P.E.T. kamikaze key', group='ui', type='level', default=8,
         options=['Off', 'K', 'G', 'B', 'N', 'V', 'M', 'T', 'F'], colors=['', 'info', 'info', 'info', 'info', 'info', 'info', 'info', 'info'],
         apply_mode='instant',
         description="In the game this key switches your P.E.T. to its Kamikaze gear (G-KK1 fitted; a P.E.T. in the hangar is launched first): it "
                     "flies at the nearest enemy and explodes. F is the game's key for the performance monitor (FPS): while F is chosen the "
                     "monitor is on G (from the next login). The other letters are free in the game's key bindings."),
    # 2026-11-28 "Сделай в 2 столбика группу если такого нету" (the plugin's GroupColumns.cs)
    dict(key='group_columns', name='Group window', group='ui', type='level', default=1, options=['One column', 'Two columns', 'Three columns'],
         colors=['', 'info', 'info'], apply_mode='instant',
         description="How the game's group window lists its members: in one column as the game, or in two or three columns side by side, so "
                     "a big group (up to 32, see Group members) stays low on the screen. With one member it is always one column."),
    dict(key='fx_emp', name='EMP effect', group='ui', type='level', default=0, options=['As the graphics mode', 'Old (2D)', 'New (3D)'],
         colors=['', 'info', 'info'], apply_mode='instant',
         description="How the EMP-01 burst looks: the 2D mode's effect (the classic one) or the 3D mode's, whichever graphics mode you play in."),
    dict(key='fx_smart_bomb', name='Smart Bomb effect', group='ui', type='level', default=0, options=['As the graphics mode', 'Old (2D)', 'New (3D)'],
         colors=['', 'info', 'info'], apply_mode='instant',
         description="How the Smart Bomb's blast looks: Old (2D) is the 2D mode's effect with the old game's blast wave, a fiery ring running out "
                     "to the bomb's reach; New (3D) is the 3D mode's effect; whichever graphics mode you play in."),
    dict(key='fx_insta_shield', name='Insta-Shield effect', group='ui', type='level', default=0, options=['As the graphics mode', 'Old (2D)', 'New (3D)'],
         colors=['', 'info', 'info'], apply_mode='instant',
         description="How the Insta-Shield looks: the 2D mode's effect (the classic one) or the 3D mode's, whichever graphics mode you play in."),
    # ---------------------------------------------------------------- admin (admin_mode.py)
    _b('admin_mode', 'Admin mode', 'manager', 'You become an administrator in the game: an admin badge (yellow A) before your name, and you are '
                                              'left out of the rank system, the Hall of Fame rankings and the company ranking. Bots know you as an '
                                              'admin: they never attack you, follow your warnings in chat and react when they see you. On a friend '
                                              'server only for the host player.', apply_mode='login'),
    dict(key='admin_ship', name='Admin ship', group='manager', type='level', default=0,
         options=['Your own ship', 'UFO', 'Police', 'G-Admincloak', 'Goliath Admin'], colors=['', 'info', 'info', 'info', 'info'],
         apply_mode='login',
         option_description=['In admin mode you still show your own ship.',
                           "Admin ship (ship_admin): the same model as the game's UFO alien.",
                           'Police ship (ship_police).',
                           "The admin's cloaking ship (ship_g-admincloak).",
                           "The Goliath's admin design (admincloak)."],
         description="In admin mode your ship looks like this; its stats (hit points, speed, equipment) are your own ship's."),
    _b('admin_spectator', 'Spectator (invulnerable)', 'manager', 'In admin mode aliens and bots do not attack you and you take no damage; you can roam the maps '
                                                                 'freely and watch the bots.', apply_mode='instant'),
    _b('admin_chat', 'Admin in chat', 'manager', "In admin mode your chat messages show as an admin's (in the game's admin colour).", apply_mode='login', default=True),
    _b('gm_console', 'GM console', 'manager', "The game's hidden admin window: in game press Ctrl+Shift (the old Ctrl, then Shift, then Z works too). Teleport to maps, spawn "
                                              'aliens and boxes, give items and packages, finish quests, set up gates, reset cooldowns, '
                                              'invulnerability. While on, an admin badge shows before your name (the client recognises the admin '
                                              'by rank 6000).', apply_mode='login'),
    # ---------------------------------------------------------------- developer
    _b('nearby_npc', 'Spawn aliens nearby', 'developer', 'Testing aid: one of each of the first four alien types spawns right next to your ship.', apply_mode='map'),
    _b('control', 'Live test control channel', 'developer', 'Developer tool (control.py, 127.0.0.1:8099): message trace and request injection.', apply_mode='restart'),
    # 2026-12-13 (user: "также вижу что есть фризы, исправь"): the client logs every ship, missile and drone it creates with a stack trace,
    # hundreds of lines in one frame in a crowd; the plugin (ClientLog.cs) reads this live, the server does not
    _b('client_debug_log', 'Client debug log', 'developer', "The client's own debug lines (every ship, missile, drone and box it creates or "
                                                            'removes, each with a stack trace) in the client log. Off: only warnings '
                                                            'and errors are written and big battles run smoother.'),
]

# sub-settings: parent multiplier -> its sources [(source, name, description)]; the counterpart in the game is where multiplier(parent, source) is called
_NPC = ('npc', 'Aliens', 'When you destroy an alien (NPC).')
_BOX = ('box', 'Boxes and chests', 'Bonus boxes, event boxes and booty chests.')
_QUEST = ('quest', 'Quests', 'Quests from the quest window and Urgent Missions.')
_GATE = ('gate', 'Gates', "When you complete Galaxy Gates (Dispatch gate runs included) and event gates (Plutus, Quarantine "
                          "…).")
_MOD = ('mod', 'Modes and events', 'Rewards of Astral, EBL, Galaxy Trek, Mimesis, Apotheosis, Voyagers, Trinity, Deep Space Echoes, the '
                                   'Labyrinth, world bosses, Battle Station, Dispatch and events.')
_EXTRA = ('extra', 'Extra alien rewards', 'Palladium, event currency and resources you get for destroying an alien.')
_PLACE = (('map', 'On maps', 'Aliens and bosses roaming the maps.'),
        ('wave', 'In gate and mode waves', 'Aliens in the waves of Galaxy Gates, event gates and modes (Astral, EBL, Voyagers, Trinity, Mimesis '
                                            '…).'))
_MONEY = (_NPC, _BOX, _QUEST, _GATE, _MOD)
SUBS = {
    'credits': _MONEY, 'uridium': _MONEY, 'ep': _MONEY, 'honor': _MONEY,
    'collecting': (_BOX, ('cargo', 'Alien cargo boxes', 'Ore in the cargo box an alien leaves behind.'),
                ('ore', 'Mining', 'Amount collected from ores on the map.'), _EXTRA),
    'mode_reward': (_QUEST, _GATE, _MOD),
    'drop': (('booster', 'Booster', 'Booster drops from Boss and Uber aliens.'), _EXTRA,
              ('event', 'Event drops', 'Boxes from event and event gate aliens, Chromin boxes, Hitac lottery letters.'),
              ('gate', 'Gates', 'Lucky rewards of Galaxy Gates and event gates (designs, LF-4 …).'),
              ('mod', 'Modes', "Astral's salvage core and keys, EBL's extra reward.")),
    'npc_damage': _PLACE, 'npc_hp': _PLACE,
    'player_damage': (('pve', 'Vs aliens (PvE)', 'Damage you deal to aliens (NPCs).'),
                     ('pvp', 'Vs players (PvP)', 'Damage you deal to other players with lasers and rockets.'),
                     ('bot', 'Vs bots', 'Damage you deal to bots.')),
    'box_abundance': (('bonus', 'Bonus boxes', 'Bonus boxes scattered across the maps.'),
                    ('booty', 'Booty chests', 'Booty chests opened with a key.'),
                    ('event', 'Event boxes', 'Boxes that events bring to the maps.')),
    'npc_count': (('map', 'Map aliens', "The map's own aliens and bosses."),
                 ('event', 'Event aliens', 'Aliens that events bring to the maps.')),
    'shop_price': (('credits', 'Sold for credits', 'Everything priced in credits in the shop.'),
                     ('uridium', 'Sold for uridium', 'Everything priced in uridium in the shop.')),
    'service_price': (('pet', 'P.E.T.', "P.E.T. slots, repair and fuel."),
                     ('skylab', 'Skylab', 'Upgrades, instant finish, fast transport and robots.'),
                     ('warp', 'Ship warp', 'Bringing another of your ships to you without going to the hangar.')),
    'cooldown': (('assembly', 'Assembly crafting', "Crafting items in the Assembly."),
                ('skylab', 'Skylab', 'Module upgrades and transport.'),
                ('dispatch', 'Dispatch', 'Missions and gate runs.'),
                ('upgrade', 'Item upgrades', 'Level upgrades of lasers, generators, drones and modules.'),
                ('reactor', 'Reactors', 'Delivery of ordered reactors and cargo generators, reactor research.')),
    'skill_cooldown': (('skill', 'Ship abilities', "Your ship's own abilities."),
                        ('item', "Combat items and CPUs", "Mines, Smart Bomb, Insta-Shield, EMP, special rockets and CPUs."),
                        ('technology', 'Tech items', 'Energy Leech, Chain Impulse, Battle Repair Bot, Speed Burst …'),
                        ('particle', 'Particle cannons and drive', 'Particle weapons and the Singularity Drive.')),
    # distances (user request 2026-11-12): a 4th element is the source's own base [[units, label]] (the panel shows its total in units)
    'weapon_range': (('laser', 'Lasers', "Your ship's and drones' lasers, and the reach of ship abilities (game value 700).", [[700, 'lasers']]),
                     ('rocket', 'Rockets', 'Rockets (game value 900).', [[900, 'rockets']]),
                     ('launcher', 'Rocket launcher', 'Rocket launcher salvos (game value 650).', [[650, 'launcher']]),
                     ('particle', 'Particle cannons and drive', 'Particle cannons and the Singularity Drive (game value 600).', [[600, 'cannons']]),
                     ('pet', 'P.E.T.', "The P.E.T.'s lasers (game value 700).", [[700, 'P.E.T.']])),
    'view_range': (('ships', 'Ships and aliens', 'Ships, aliens and bots around you (game value 1,800).', [[1800, 'ships']]),
                   ('boxes', 'Boxes and ores', 'Bonus boxes, cargo boxes, booty chests and ores (game value 1,000).', [[1000, 'boxes']])),
}
SCHEMA = [x for s in SCHEMA for x in [s] + [dict(s, key='%s_%s' % (s['key'], sub[0]), name=sub[1], description=sub[2],
                                                 default=1.0, parent=s['key'], source=sub[0], **({'base': sub[3]} if len(sub) > 3 else {}))
                                            for sub in SUBS.get(s['key'], ())]]
SUB = {(s['parent'], s['source']): s['key'] for s in SCHEMA if s.get('parent')}
BY_KEY = {s['key']: s for s in SCHEMA}
DEFAULTS = {s['key']: s['default'] for s in SCHEMA}
EVENT_STATES = ('on', 'off')         # otherwise by the calendar

# presets (the panel's "Presets" list): only the changed keys, the others are default
PRESETS = {
    'default': {'name': 'Default', 'description': "The game's own values.", 'values': {}},
    'casual': {'name': 'Relaxed', 'description': 'You take less damage; rewards and boxes are plentiful.',
              'values': {'npc_damage': 0.5, 'credits': 2.0, 'uridium': 2.0, 'ep': 2.0, 'honor': 2.0, 'collecting': 2.0, 'drop': 2.0,
                           'box_abundance': 2.0, 'box_respawn': 0.5, 'mode_reward': 2.0, 'drone_xp': 2.0, 'pet_ep': 2.0,
                           'shield_regen': 2.0}},
    'fast': {'name': 'Fast progress', 'description': 'Five times the rewards; aliens are plentiful and respawn quickly.',
              'values': {'credits': 5.0, 'uridium': 5.0, 'ep': 5.0, 'honor': 5.0, 'collecting': 5.0, 'drop': 3.0, 'box_abundance': 3.0,
                           'box_respawn': 0.3, 'npc_count': 1.5, 'npc_respawn': 0.3, 'shop_price': 0.5, 'mode_reward': 5.0,
                           'drone_xp': 5.0, 'pet_ep': 5.0, 'season_points': 3.0, 'skylab_production': 3.0, 'ore_abundance': 2.0,
                           'wave_wait': 0.5}},
    'hard': {'name': 'Hard', 'description': 'Aliens hit harder and last longer, rewards are low, rivals are aggressive.',
              'values': {'npc_damage': 2.0, 'npc_hp': 1.5, 'credits': 0.75, 'uridium': 0.75, 'box_abundance': 0.5,
                           'repair_cost': 2.0, 'auction_rivals': 4, 'npc_hit_chance': 1.25, 'npc_aggression': 1,
                           'shield_regen': 0.5}},
    'creative': {'name': 'Creative', 'description': "Your ship can't be destroyed, ammo never runs out, the shop and services are free, no waiting.",
                 'values': {'immune_until': True, 'infinite_ammo': True, 'infinite_technology': True, 'shop_price': 0.0, 'service_price': 0.0,
                              'gate_price': 0.0, 'repair_cost': 0.0, 'cooldown': 0.0, 'no_level_limit': True,
                              'infinite_lives': True, 'no_entry_limit': True, 'pet_fuel': 0.0, 'assembly_free': True,
                              'infinite_cargo': True, 'infinite_pet_range': True}},
}

_lock = threading.Lock()
_state = {'route': None, 'mtime': None, 'read_at': 0.0, 'd': {}}


def clean(raw):
    """Dict from the file -> valid values (no unknown keys, numbers at the limits, types correct)."""
    out = {}
    if not isinstance(raw, dict):
        return out
    for key, v in raw.items():
        s = BY_KEY.get(key)
        if s is None:
            continue
        try:
            if s['type'] == 'multiplier':
                v = float(v)
                if v != v:                                # NaN
                    continue
                out[key] = min(s['cap'], max(s['min'], v))
            elif s['type'] == 'bool':
                out[key] = bool(v)
            elif s['type'] == 'level':
                out[key] = min(len(s['options']) - 1, max(0, int(v)))
            elif s['type'] == 'number':
                v = float(v)
                if v != v:                                # NaN
                    continue
                out[key] = int(round(min(s['cap'], max(s['min'], v))))       # infinity also to the limit
        except (TypeError, ValueError):
            continue
    ev = raw.get('events')
    if isinstance(ev, dict):
        out['events'] = {str(k): v for k, v in ev.items() if v in EVENT_STATES}
    return out


def read(path):
    """The settings in the file (cleaned); {} if the file is missing or corrupt."""
    try:
        with open(path, encoding='utf8') as fh:
            return clean(json.load(fh))
    except (OSError, ValueError):
        return {}


def write(path, values):
    """Write the settings atomically (panel). Values equal to the default are written too: the file is the user's choice."""
    d = clean(values)
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    tmp = '%s.%d.%d.tmp' % (path, os.getpid(), threading.get_ident())      # unique per writer: parallel writes must not share the file
    with open(tmp, 'w', encoding='utf8', newline='\n') as fh:
        json.dump(d, fh, ensure_ascii=False, indent=1)
    for k in range(6):                         # Windows: the game server reading it or a virus scanner can lock it for a moment
        try:
            os.replace(tmp, path)
            break
        except PermissionError:
            if k == 5:
                raise
            time.sleep(0.05 * (k + 1))
    return d


def configure(argv=None, path=None):
    """Bind the settings file: path, otherwise the --settings=<path> option, otherwise save/settings.json. path=False: unbind (defaults)."""
    if path is None:
        argv = sys.argv if argv is None else argv
        path = next((a.split('=', 1)[1] for a in argv if a.startswith('--settings=')), DEFAULT_PATH)
    with _lock:
        _state.update(route=path or None, mtime=None, read_at=0.0, d={})
    return path


def _current():
    # without the lock while the last look is fresh: get() runs thousands of times a second with a big bot pack (500 bot ships on the
    # map, 2026-12-09) and taking the lock was a few percent of both loops; _state's values are replaced whole, never changed in place
    # (a reader during a re-read gets the previous settings, a moment later the new ones)
    if _state['route'] and _state['mtime'] is not None and time.monotonic() - _state['read_at'] < REFRESH_SEC:
        return _state['d']
    with _lock:
        if not _state['route']:
            return _state['d']
        now = time.monotonic()
        if _state['mtime'] is not None and now - _state['read_at'] < REFRESH_SEC:
            return _state['d']
        _state['read_at'] = now
        try:
            m = os.stat(_state['route']).st_mtime_ns
        except OSError:
            m = 0
        if m != _state['mtime']:
            if m:
                try:
                    with open(_state['route'], encoding='utf8') as fh:
                        d = clean(json.load(fh))
                except (OSError, ValueError):     # locked for a moment (a virus scanner, the panel's replace) or half written: the last good
                    return _state['d']            # settings stay and it is read again at the next look (it used to stay at the defaults)
            _state['mtime'], _state['d'] = m, d if m else {}
        return _state['d']


def get(key):
    return _current().get(key, DEFAULTS[key])


def multiplier(key, source=None):
    """Multiplier; if source is given it is multiplied by the sub-setting (multiplier('uridium', 'npc') = uridium x uridium_npc). If the source has no
    sub-setting, only the parent."""
    sub = SUB.get((key, source))
    return float(get(key)) * (float(get(sub)) if sub else 1.0)


def version():
    """Version of the settings file (time of modification; None if unbound): to notice a setting changed while the game is open (world.settings_tick)."""
    _current()
    with _lock:
        return _state['mtime']


def price(key, n, source=None):
    """Scale a price by the multiplier (service fees ...): integer, at least 0. No 32-bit cap since 2026-11-28 ("везде убери макс лимит в
    2.14 лярда"): the server charges the real price (with the panel's limits the dearest one, a Skylab upgrade's credits x1000, is ~1.2 billion)."""
    m = multiplier(key, source)
    return n if m == 1.0 or not n else max(0, int(round(n * m)))


def count(key, n, source=None):
    """Scale a number (aliens, box count) by the multiplier: rounded, a positive number stays at least 1 (a boss does not vanish); 0 if the multiplier is 0."""
    m = multiplier(key, source)
    if m == 1.0 or not n or n < 0:
        return n
    return 0 if m <= 0 else max(1, int(round(n * m)))


def amount(key, n, source=None):
    """Scale an amount (reward, collected item) by the multiplier: the fraction is rounded probabilistically (with x1.5, 1 -> half the time 1 or 2),
    the expected value is exactly the multiplier."""
    m = multiplier(key, source)
    if m == 1.0 or not n or n < 0:
        return n
    v = n * m
    whole = int(v)
    return whole + (1 if random.random() < v - whole else 0)


def duration(sec, source=None):
    """Production and cooldown time (the panel's 'cooldown' multiplier; sources: assembly, skylab, dispatch, upgrade) -> seconds (at least 1)."""
    m = multiplier('cooldown', source)
    return sec if m == 1.0 else max(1, int(round(sec * m)))


def chance(key, p, source=None):
    """Scale a probability by the multiplier (0..1)."""
    m = multiplier(key, source)
    return p if m == 1.0 else min(1.0, max(0.0, p * m))


def event_state(key):
    """The player's event choice: 'on', 'off' or None (by the calendar)."""
    return (_current().get('events') or {}).get(key)


def full_name(s, name=lambda x: x):
    """The setting's name in summaries: a sub-setting together with its parent ('Uridium gain › Aliens'); name: translation (panel)."""
    return name(BY_KEY[s['parent']]['name']) + ' › ' + name(s['name']) if s.get('parent') else name(s['name'])


def summary(values=None):
    """Settings that differ from the default [(name, value text)] (the panel's summary chips)."""
    d = _current() if values is None else clean(values)
    out = []
    for s in SCHEMA:
        v = d.get(s['key'], s['default'])
        if v == s['default']:
            continue
        if s['type'] == 'multiplier':
            out.append((full_name(s), 'x%g' % v))
        elif s['type'] == 'bool':
            out.append((s['name'], 'on' if v else 'off'))
        elif s['type'] == 'number' and s.get('clock'):
            out.append((s['name'], clock_text(v, s['clock']) + ' UTC'))
        elif s['type'] == 'number':
            out.append((s['name'], ('%d %s' % (v, s.get('unit', ''))).strip()))
        else:
            out.append((s['name'], s['options'][v]))
    return out
