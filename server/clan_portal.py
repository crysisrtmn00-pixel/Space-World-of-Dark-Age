"""Clan event portals and private event maps (user request 2026-12-19: "сделай так что бы я смог активировать порты событий клана
самостоятельно и что бы смог их самостоятельно пройти, то есть зашел в порт и немедленный старт события"; "Если боты онлайн они могут
присоединиться к событиям"). The contract: save/update/round_20261218/clanportal_1219/DESIGN.md.

A human member who activates Demaner Escort or Pirate Raid (clan_bonus.activate: the cost and rights stay) gets a portal next to the home
base of his company's X-1 (portal_tick). Flying into it takes him to the event's own map (INSTANCE_MAP, an instance like a Galaxy Gate) where
the event starts at once (INTRO_SEC after the map loads). Online bots of his clan may join (the bots package, bot/clan_event.py, through
join / leave / run_of / open_runs / targets), up to MAX_INSIDE members inside.

Round 2 (user request 2026-12-19: "4 волны по 40 и босс сильные как задумывались без неуязвимого щита и не важно для одиночки или для
группового прохождения, награда всем участникам клана, ... если погибает лидер клана то есть еще 4 шанса попасть к событию и продолжается а не
с самого начала, порт открывается на х-1 карте в событие могут попадать все 50 участников"):
  strength   the aliens' own values (clan_bonus.PR_WAVES / PR_BOSS / DM_*), the same for one pilot or fifty; nothing is invulnerable
  lives      clan_bonus.LIVES tries per activation: a death pauses the run (pause: its wave, destroyed freighters, the aliens left with their
             HP / shield and the Demaner timer stay in the record, st['resume']), the portal on X-1 waits, the next entry goes on from there;
             leaving the map (exit portal, jump, logout, a server restart) pauses it too without costing a try. The run fails when no try
             is left or (Demaner) the 15 minutes from the first entry are over
  rewards    clan_bonus.reward_rows (clan_rewards.py, the World Editor) for every member of the clan once: the human members through
             clan_events.ClanEvents.pending_reward (now or at their next login), the bots through bot.clan_event.reward_clan_bots

The Instance is the world's gate (world.gate: tick every step, on_death); its bots come through world.mode_bots / mode_spawn
(bot/ship.gate_tick), as in Team Deathmatch. Runs activated before this (no 'portal') and the bots' clans keep the shared-map runs on 4-5 / 5-3
(clan_events.py).
"""
import math, random, threading, time, traceback

import clan as KL
import clan_bonus as KB
import map_links as H
import pve_common as PC
import texts as TX
from galaxy_gates import HOME_MAP, screen

INSTANCE_MAP = H.clan_event_maps()                  # {'demaner': 425, 'pirate': 157}: full-size client maps no mode uses (WarGame 6, R-Zone 8;
                                                    # a world's custom map on one of them: the next free of map_links.CLAN_EVENT_FALLBACK)
INSTANCE_NAME = KB.INSTANCE_NAME                    # {'demaner': 'Demaner Escort', 'pirate': 'Pirate Raid'} (map_links.own_names: the maps' names)
PORTAL_BASE = 154700000                             # free range (astral 1549, echoes 1559, ebl 1569, GG 1509, EKP 1519, arena 1539)
PORTAL_ID = {'demaner': PORTAL_BASE + 1, 'pirate': PORTAL_BASE + 2}         # entry portal (on the pilot's map)
EXIT_ID = {'demaner': PORTAL_BASE + 51, 'pirate': PORTAL_BASE + 52}         # exit portal (in the instance, home)
DESIGN = {'demaner': 41, 'pirate': 82}              # client portal designs (invasion gate / Kuiper); 1 = the standard portal (fallback)
MAX_BOTS = KB.MAX_BOTS                              # 49 clan bots + the pilot = MAX_INSIDE (round 2; was 4)
MAX_INSIDE = KB.MAX_INSIDE
BOT_STEP = KB.BOT_STEP                              # 0: no difficulty per bot (round 2)
LIVES = KB.LIVES                                    # tries per activation (round 2)
ORPHAN_SEC = 30                                     # a run whose world stopped this long ago ends as 'left' (sweep)
INTRO_SEC = 2.0                                     # first spawn 2 s after the world attaches (the client finishes loading); no countdown
PORTAL_DIST = 1600                                  # the entry portal this far from the home base of X-1 (the Galaxy Gates stand at 2200)
PORTAL_TURN = {'demaner': 1.35, 'pirate': -1.35}    # radians off the base -> map middle line (the gates use -0.9 .. 0.9)
EXIT_OFF = 900                                      # the exit portal this far below the arrival point
STEP_SEC = 0.5                                      # the instance's work at most this often (the world calls tick every step)
REMAIN_SEC = 2.0                                    # st['remaining'] at most this often
BREAK_SEC = 4.0                                     # between two pirate waves

LIVE = {}                                           # owner user id -> Instance (running)
PAUSED = {}                                         # owner user id -> the paused Instance whose bots wait for the next try (round 2)
_LOCK = threading.RLock()                           # LIVE, the instances' bot lists and queues (never a world lock or the bot lock)

on_bots_end = None
# set by the bots package at import: fn(w, bots: list[Bot], event: str, ok: bool, reward: dict | None) -> None. Called once per run end,
# from the world thread (under the world lock) or from sweep(); w may be stopped. Must not block.


def _ce():
    import clan_events as CE                         # (lazy: clan_events imports this module)
    return CE


def key_of_map(map_id):
    """The clan event whose private map this is, or None."""
    try:
        m = int(map_id)
    except (TypeError, ValueError):
        return None
    return next((k for k, v in INSTANCE_MAP.items() if v == m), None)


def is_instance_map(map_id):
    return key_of_map(map_id) is not None


def _uid(p):
    try:
        return int(p.user_id or 0)
    except (TypeError, ValueError):
        return 0


def _name(ce, key):
    return TX.say(TX.CLAN_EVENT_NAME[key], ce.lang())


def eligible(w):
    """An ordinary map where the entry portal may stand: no gate, mode, labyrinth or LoW, a known map (or the world's custom map), not an
    instance map."""
    if w is None or w.stopped or w.gate is not None or getattr(w, 'labyrinth', None) is not None or getattr(w, 'low', None) is not None:
        return False
    try:
        m = int(w.map_id)
    except (TypeError, ValueError):
        return False
    if m in INSTANCE_MAP.values():
        return False
    return (m in H.NAMES and m not in H.SPECIAL) or m in H.CUSTOM


def _waiting(st, uid):
    return bool(st.get('active') and st.get('portal') and int(st.get('owner') or 0) == uid and not st.get('entered'))


def _home(p):
    return HOME_MAP.get(p.d['pilot'].get('factionId'), 5)


def _exit_gate(key, p, x, y):
    return dict(gateId=EXIT_ID[key], x=int(x), y=int(y), target=_home(p), designId=1, exit=True, arrival='station', gate='clan_' + key)


# ------------------------------------------------------------ the portal on the pilot's map (ClanEvents.tick, every second, world lock)
def portal_tick(ce, w, k, now):
    """The pilot's waiting portals on this world -> messages for the client."""
    msgs = []
    if w is None or k is None:
        return msgs
    uid = _uid(ce.p)
    me = ce.p.d['pilot'].get('userName', '')
    ev = k.get('clan_events') or {}
    for key in INSTANCE_MAP:
        st = ev.get(key)
        if not isinstance(st, dict):
            continue
        # a run activated before the portals (no 'portal' key), by this pilot and not started: it becomes a portal run (DESIGN.md §2.4)
        if st.get('active') and 'portal' not in st and me and st.get('by') == me and not st.get('start') and not st.get('wave'):
            with KL.LOCK:
                st.update(portal=True, owner=uid, entered=0, joined=[], portal_at='', remaining=0, end=None)
            ce.saved(k)
            ce.log('   clan portal: [%s] %s run taken over as a portal run' % (k.get('tag', ''), key))
        # a run that says it is running, but no instance holds it (the server restarted, the pilot logged out inside): it waits again
        # with its progress (round 2: a pause, not an end)
        if st.get('active') and st.get('portal') and st.get('entered') and int(st.get('owner') or 0) == uid:
            with _LOCK:
                inst = LIVE.get(uid)
            if inst is None or inst.key != 'clan_' + key or inst.run != st.get('run'):
                unstick(ce, k, key, st)
        # Demaner's 15 minutes ran out while nobody was inside
        if KB.expired(key, st, now):
            why = KB.expired_why(key, st, now)
            msgs += close_stale(ce, k, key, st, why)
            msgs.append(ce.say(TX.CP_TIME if why == 'time' else TX.CP_EXPIRED, name=_name(ce, key)))
        here = any(g['gateId'] == PORTAL_ID[key] for g in getattr(w, 'gates', ()))
        if not _waiting(st, uid) or not eligible(w) or not at_home(w, ce.p):
            if here and not w.stopped:
                w.remove_gate(PORTAL_ID[key])
            continue
        if w.hero_dead or (here and not st.get('recall')):
            continue                                          # placed once per world (a new world has none), again on a recall
        if here:
            w.remove_gate(PORTAL_ID[key])
        x, y = portal_xy(w, key)
        tw, th = H.map_size(INSTANCE_MAP[key])
        w.add_gate(dict(gateId=PORTAL_ID[key], x=int(x), y=int(y), target=INSTANCE_MAP[key], designId=DESIGN[key], gate='clan_' + key,
                        clan_event=key, arrival=(tw // 2, th // 2),
                        custom_name=TX.CLAN_EVENT_NAME[key]))      # the hint: "This Jump Gate takes you to Pirate Raid." (map_links.gate_tip)
        label = H.label(w.map_id)
        with KL.LOCK:
            st['portal_at'] = label
            st.pop('recall', None)
        KL.changed(k)
        g = next((x for x in w.gates if x['gateId'] == PORTAL_ID[key]), {})
        ce.log('   clan portal: [%s] %s portal on %s (%s, %s)' % (k.get('tag', ''), key, label, g.get('x'), g.get('y')))
        msgs.append(ce.say(TX.CP_PORTAL, name=_name(ce, key), map=label))
    return msgs


def at_home(w, p):
    """The pilot is on his company's X-1 (round 2: "порт открывается на х-1 карте")."""
    try:
        return int(w.map_id) == int(_home(p))
    except (TypeError, ValueError):
        return False


def portal_xy(w, key):
    """Next to the home base of X-1: PORTAL_DIST from the station, turned PORTAL_TURN off the line to the map's middle (world.fit_gate
    keeps it inside the map and away from other portals)."""
    s = getattr(w, 'station', None) or {}
    cx, cy = w.map_w / 2.0, w.map_h / 2.0
    sx, sy = (float(s['posX']), float(s['posY'])) if 'posX' in s and 'posY' in s else (cx, cy)
    a0 = math.atan2(cy - sy, cx - sx) if (sx, sy) != (cx, cy) else 0.0
    m = w.PORTAL_MARGIN
    t = PORTAL_TURN[key]
    for turn in (t, -t, t / 2, -t / 2, 0.0):          # a base in a corner: the side that stays inside the map (not pushed to its edge)
        x, y = sx + math.cos(a0 + turn) * PORTAL_DIST, sy + math.sin(a0 + turn) * PORTAL_DIST
        if m <= x <= w.map_w - m and m <= y <= w.map_h - m:
            return x, y
    return x, y


def unstick(ce, k, key, st):
    """A run marked as entered without a live instance (a server restart, a crash): it waits for the pilot again, its progress kept
    (st['resume'] is the last snapshot)."""
    with KL.LOCK:
        if not st.get('entered'):
            return
        st.update(entered=0, inside=0, portal_at='', paused_at=time.time())
        for j in st.get('joined') or []:
            if isinstance(j, dict) and j.get('state') == 'in':
                j['state'] = 'left'
    KL.changed(k)
    ce.saved(k)
    ce.log('   clan portal: [%s] %s run without an instance: it waits again (lives %s)' % (k.get('tag', ''), key, st.get('lives')))


def close_stale(ce, k, key, st, reason):
    """A portal run without a live instance ends (no rewards, no world) -> messages."""
    with KL.LOCK:
        if not st.get('active'):
            return []
        st.update(active=False, done=time.time(), ok=False, end=reason, remaining=0)
    KL.changed(k)
    ce.saved(k)
    ce.log('   clan portal: [%s] %s ended: %s (no instance)' % (k.get('tag', ''), key, reason))
    return []


# ------------------------------------------------------------ entering (ClanEvents.attach, under the world lock)
class Void:
    """The gate of an instance map whose run is over (an old position after a restart, a second entry): nothing runs, the pilot is
    sent home."""
    all_visible = True

    def __init__(self, key):
        self.event = key
        self.key = 'clan_' + key
        self.over = True
        self.phase = 'done'

    def tick(self, now):
        return None

    def on_death(self):
        return None


def attach(ce, w):
    """The pilot's world started -> messages. A live run on another (stopped) world ends as 'left'; on an instance map the run starts
    (or the pilot is sent home)."""
    msgs = []
    uid = _uid(ce.p)
    with _LOCK:
        inst = LIVE.get(uid)
    if inst is not None and inst.w is not w:
        msgs += inst.pause('left')                  # (round 2) leaving the map pauses the run; the portal on X-1 waits
    key = key_of_map(w.map_id)
    if key is None:
        return msgs
    k = KL.clan_of(ce.p) if ce.p.d['pilot'].get('clanId') else None
    st = ((k or {}).get('clan_events') or {}).get(key)
    now = time.time()
    if k is not None and isinstance(st, dict) and st.get('active') and st.get('portal') and st.get('entered') \
            and int(st.get('owner') or 0) == uid:
        unstick(ce, k, key, st)                     # (a restart with the pilot on the event map) it goes on from its snapshot
    if k is not None and isinstance(st, dict) and KB.expired(key, st, now):
        close_stale(ce, k, key, st, KB.expired_why(key, st, now))
    if k is not None and isinstance(st, dict) and _waiting(st, uid):
        inst = Instance(ce, w, k, key, now)
        w.gate = inst
        w.mode_bots = inst.roster
        w.mode_spawn = inst.bot_spawn
        first = not st.get('start')
        prev_joined = list(st.get('joined') or [])
        with KL.LOCK:
            if first:
                st.update(entered=now, start=now, joined=[], remaining=0, killed=0, wave=0, present=[], end=None, resume=None, inside=1)
            else:                                   # (round 2) a new try: the run goes on (wave, freighters, timer, the aliens left)
                st.update(entered=now, joined=[], end=None, inside=1)
            st.setdefault('lives', LIVES)
            st.pop('recall', None)
        inst.resumed = not first
        inst.resume_snap = st.get('resume') if not first else None
        with _LOCK:
            prev = PAUSED.pop(uid, None)
            if prev is not None and not first and prev.run == inst.run:     # (rv5) the paused try's bots are inside this one too
                inst.since = prev.since
                for u, b in prev.bots.items():
                    if prev.state.get(u) in ('in', 'died'):
                        inst.bots[u], inst.state[u] = b, prev.state[u]
            LIVE[uid] = inst
        if prev is not None and inst.bots:
            with KL.LOCK:
                st['joined'] = [j for j in (prev_joined or []) if isinstance(j, dict) and j.get('uid') in inst.bots]
        elif prev is not None and prev.run != inst.run:
            _release(prev)
        hx, hy = w.hero_pos(now)
        inst.exit = _exit_gate(key, ce.p, hx, hy + EXIT_OFF)
        w.add_gate(inst.exit)
        inst.exit = next((g for g in w.gates if g['gateId'] == EXIT_ID[key]), inst.exit)
        KL.changed(k)
        ce.saved(k)
        ce.log('   clan portal: [%s] %s instance %s on %s (lives %s, wave %s, freighters destroyed %s)'
               % (k.get('tag', ''), key, 'started' if first else 'resumed', w.map_id, st.get('lives'), st.get('wave'), st.get('killed')))
        if not first:
            msgs.append(ce.say(TX.CP_RESUME, name=_name(ce, key), lives=int(st.get('lives') or 0)))
        return msgs
    w.gate = Void(key)
    hx, hy = w.hero_pos(now)
    g = _exit_gate(key, ce.p, hx, hy + EXIT_OFF)
    w.add_gate(g)
    g = next((x for x in w.gates if x['gateId'] == EXIT_ID[key]), g)
    w.auto_jump(g, 3)
    ce.log('   clan portal: %s map without a run: home' % key)
    return msgs + [ce.say(TX.CP_OVER)]


# ------------------------------------------------------------ the instance (world.gate)
class Instance:
    all_visible = True                  # every enemy on the minimap (world.in_view)
    ring = 200                          # the hunting aliens' distance (world: Galaxy Gate ring)
    corners = ((0, 0), (1, 1))
    keep = frozenset()                  # (alien.flees reads it with corners; the instance's aliens are summoned: they never flee)

    def __init__(self, ce, w, k, key, now):
        self.ce, self.w, self.event = ce, w, key
        self.key = 'clan_' + key
        self.cid = k['id']
        self.tag_name = k.get('tag', '')
        self.k = k
        self.owner = _uid(ce.p)
        self.owner_name = ce.p.d['pilot'].get('userName', '')
        self.run = (k.get('clan_events') or {}).get(key, {}).get('run')
        self.tag = 'cp|%s' % self.run
        self.t0 = now
        self.since = now                # the run key the bots draw on (kept across the tries of a run: attach)
        self.phase = 'intro'
        self.over = False
        self.ended = None
        self.next_step = 0.0
        self.next_remain = 0.0
        self.next_move = 0.0
        self.break_until = 0.0
        self.spawned_at = 0.0
        self.ids, self.kind = set(), {}
        self.bots = {}                 # uid -> Bot (accepted)
        self.state = {}                # uid -> 'in' | 'left' | 'died' | 'offline'
        self.queue = []                # ('join' | 'leave', uid)
        self.hero = (0, 0)
        self.exit = None
        self.stop_seen = None
        self.resumed = False
        self.resume_snap = None
        self.paused = False
        self.route_t0 = now

    # -- the clan record
    def st(self):
        k = KL.CLANS.get(self.cid) or self.k
        st = (k.get('clan_events') or {}).get(self.event)
        if st is None or st.get('run') != self.run:
            return None
        return st

    def lang(self):
        return self.ce.lang()

    def say(self, table, **kw):
        return self.ce.say(table, **kw)

    def name(self):
        return _name(self.ce, self.event)

    def n_in(self):
        with _LOCK:
            return sum(1 for s in self.state.values() if s == 'in')

    def difficulty(self):
        return 100                                   # (round 2) the same strength for one pilot or fifty

    def inside(self):
        return (0 if self.over else 1) + self.n_in()

    # -- the world's hooks
    def tick(self, now):
        if self.over or now < self.next_step:
            return
        self.next_step = now + STEP_SEC
        w = self.w
        try:
            if w.stopped:
                return
            self.hero = tuple(int(v) for v in w.hero_pos(now))
            msgs = self.drain(now)
            st = self.st()
            if st is None or not st.get('active'):
                msgs += self.end(False, 'left', from_world=True)
            elif self.phase == 'intro':
                if now >= self.t0 + INTRO_SEC:
                    msgs += self.start(now)
            elif self.event == 'demaner':
                msgs += self.demaner(st, now)
            else:
                msgs += self.pirate(st, now)
            if not self.over and now >= self.next_remain:
                self.next_remain = now + REMAIN_SEC
                st = self.st()
                if st is not None and self.phase != 'intro':      # (the intro has nothing yet: the pause's snapshot stays)
                    snap = self.snap()
                    with KL.LOCK:
                        st['remaining'] = len(snap['alive'])
                        st['inside'] = self.inside()
                        st['resume'] = snap             # (round 2) what a pause or a restart goes on from
            if msgs:
                w.send(msgs)
        except Exception:
            self.ce.log('   clan portal: instance error\n%s' % traceback.format_exc())

    def on_death(self):
        """The pilot was destroyed: one try less. Tries left: the run pauses (its portal on X-1 waits; the kill screen shows the tries
        left, world.gate_lives); none left: it fails."""
        lives = None
        try:
            st = self.st()
            if self.over or st is None:
                return None
            with KL.LOCK:
                lives = max(0, int(st.get('lives', LIVES)) - 1)
                st['lives'] = lives
            msgs = self.pause('died') if lives > 0 else self.end(False, 'died', from_world=True)
            if msgs:
                self.w.send(msgs)
        except Exception:
            self.ce.log('   clan portal: death error\n%s' % traceback.format_exc())
        return lives or None

    def roster(self, now):
        """The joined bots that should have a ship here now (bot/ship.gate_tick)."""
        if self.over:
            return {}
        with _LOCK:
            out = {}
            for uid, b in self.bots.items():
                try:
                    if (self.state.get(uid) == 'in' and b.online and b.dead_until <= now
                            and int(b.game_map) == int(self.w.map_id)):
                        out[uid] = b
                except (TypeError, ValueError, AttributeError):
                    continue
            return out

    def bot_spawn(self, bot):
        hx, hy = self.hero
        if not hx and not hy:
            hx, hy = self.w.hero_pos()
        a, d = random.uniform(0, 2 * math.pi), random.uniform(250, 450)
        x = min(max(int(hx + math.cos(a) * d), 300), self.w.map_w - 300)
        y = min(max(int(hy + math.sin(a) * d), 300), self.w.map_h - 300)
        return x, y

    def on_bot_spawn(self, ship, now):
        ship.clan_event = self.event

    def targets(self, now=None):
        return self.alive()

    # -- the aliens
    def alive(self):
        return [n for n in (self.w.npcs.get(i) for i in list(self.ids)) if n is not None and n.alive]

    def spawn(self, tip, x, y, hunt=True, hp=None, shield=None):
        """An event alien at its own full strength (round 2: no solo / per-bot scaling) and never invulnerable; hp / shield: what was
        left of it when the run paused."""
        w = self.w
        x = min(max(int(x), 400), w.map_w - 400)
        y = min(max(int(y), 400), w.map_h - 400)

        def prep(n):
            PC.scale_npc(n, hp=1.0, dmg=1.0, reward=1.0)      # its own copy of the type's values
            n.clan_ev = self.tag
            n.summoned = True                 # no respawn (world.kill)
            n.gate = True
            n.hunt = hunt
            n.invulnerable = None             # "без неуязвимого щита": no shield phase of any kind (world.hit: immune)
            if isinstance(getattr(n, 'behavior', None), dict) and n.behavior.get('invulnerable_while_summons_live'):
                n.behavior = {a: v for a, v in n.behavior.items() if a != 'invulnerable_while_summons_live'}
            if hp is not None:
                n.hp = max(1, min(int(hp), int(n.d['hp'])))
            if shield is not None:
                n.shield = max(0, min(int(shield), int(n.d['shield'])))
        n = w.spawn_npc_at(tip, x, y, prep=prep, wave=True)
        self.ids.add(n.id)
        self.kind[n.id] = tip
        return n

    def snap(self):
        """The run's aliens now -> {'wave', 'spawned', 'alive': [[tip, hp, shield], ...], 'route_t0'} (st['resume'])."""
        st = self.st() or {}
        if self.phase == 'intro':                            # nothing spawned yet: the snapshot it started from
            return dict(self.resume_snap or {'wave': int(st.get('wave') or 0), 'spawned': False, 'alive': [], 'route_t0': 0})
        return {'wave': int(st.get('wave') or 0), 'spawned': self.phase in ('fight', 'break') and bool(self.spawned_at),
                'alive': [[n.tip, int(n.hp), int(n.shield)] for n in self.alive()], 'route_t0': self.route_t0}

    def gone(self):
        """The aliens destroyed since the last look -> [tip] (removed ones are not counted: clan_left)."""
        out = []
        for i in list(self.ids):
            n = self.w.npcs.get(i)
            if n is None or not n.alive:
                self.ids.discard(i)
                tip = self.kind.pop(i, None)
                if n is None or not getattr(n, 'clan_left', False):
                    out.append(tip)
        return out

    # -- the phases
    def start(self, now):
        self.phase = 'fight'
        self.spawned_at = now
        self.route_t0 = now
        st = self.st() or {}
        snap = self.resume_snap if self.resumed else None
        if self.event == 'demaner':
            return self.demaner_spawn(now, st, snap)
        wave = int(st.get('wave') or 0)
        if snap and int(snap.get('wave') or 0) == wave:
            if snap.get('alive'):                            # what was left of the wave
                return self.wave_spawn(wave, now, alive=snap['alive'])
            if snap.get('spawned'):                          # the wave was destroyed just before the pause: the next one
                if wave >= len(KB.PR_WAVES):
                    return self.end(True, 'done', from_world=True)
                return self.wave_spawn(wave + 1, now)
        return self.wave_spawn(wave, now)

    def demaner_spawn(self, now, st, snap=None):
        CE = _ce()
        if snap and snap.get('route_t0'):
            self.route_t0 = float(snap['route_t0'])          # the convoy goes on along its route
        lx, ly, _a = self.ce.lead(self.w, now - self.route_t0)
        alive = [a for a in ((snap or {}).get('alive') or []) if isinstance(a, (list, tuple)) and len(a) >= 3]
        if not alive:                                        # a fresh convoy (or no snapshot): what is left of it at full strength
            left = max(0, KB.DM_FREIGHTERS - int(st.get('killed') or 0))
            alive = [[CE.FREIGHTER, None, None]] * left + [[CE.ESCORT, None, None]] * KB.DM_ESCORTS
        fi = ei = 0
        for tip, hp, sh in alive:
            if tip == CE.FREIGHTER:
                off, fi = CE.F_OFF[fi % len(CE.F_OFF)], fi + 1
            else:
                off, ei = CE.E_OFF[ei % len(CE.E_OFF)], ei + 1
            n = self.spawn(tip, lx + off[0], ly + off[1], hunt=False, hp=hp, shield=sh)
            n.dm_off = off
        f = sum(1 for a in alive if a[0] == CE.FREIGHTER)
        e = len(alive) - f
        left = max(0, int(KB.DM_TIME - (now - float(st.get('start') or now))))
        self.ce.log('   clan portal: [%s] demaner convoy: %d freighters, %d escorts' % (self.tag_name, f, e))
        return [self.say(TX.CLAN_DM_START, f=f, e=e, map=INSTANCE_NAME['demaner'], min=left // 60, sec='%02d' % (left % 60))]

    def demaner(self, st, now):
        CE = _ce()
        total = KB.DM_FREIGHTERS
        msgs = []
        for tip in self.gone():
            if tip == CE.FREIGHTER:
                with KL.LOCK:
                    st['killed'] = int(st.get('killed') or 0) + 1
                if st['killed'] < total:
                    msgs.append(self.say(TX.CLAN_DM_KILLED, n=st['killed'], total=total))
        if int(st.get('killed') or 0) >= total:
            return msgs + self.end(True, 'done', from_world=True)
        if now - float(st.get('start') or self.t0) >= KB.DM_TIME:
            return msgs + self.end(False, 'time', from_world=True)
        if now >= self.next_move:                            # the convoy's route (as clan_events.ClanEvents.demaner)
            self.next_move = now + 2.0
            lx, ly, ang = self.ce.lead(self.w, now + 3.0 - self.route_t0)
            ca, sa = math.cos(ang), math.sin(ang)
            ships = self.alive()
            hit = any(n.last_hit > 0 or n.engaged for n in ships)
            for n in ships:
                if n.tip == CE.ESCORT and hit:
                    n.route = None                          # the escorts defend the convoy
                    n.hunt = True
                    if not n.engaged and not self.w.hero_dead:
                        n.engaged = True
                        n.next_think = now
                    continue
                off = getattr(n, 'dm_off', None)
                if off is None:
                    pool = CE.F_OFF if n.tip == CE.FREIGHTER else CE.E_OFF
                    taken = {getattr(o, 'dm_off', None) for o in ships}
                    off = n.dm_off = next((o for o in pool if o not in taken), pool[0])
                ox, oy = off
                tx = min(max(lx + ox * ca - oy * sa, 400), self.w.map_w - 400)
                ty = min(max(ly + ox * sa + oy * ca, 400), self.w.map_h - 400)
                n.route = (tx, ty, now + 3.0)
                n.next_think = min(n.next_think, now)
        return msgs

    def wave_counts(self, wave):
        """The pirates of a wave (4 waves of 40), or the 3 Stingers after the last one: the same for one pilot or fifty (round 2)."""
        if wave < len(KB.PR_WAVES):
            return dict(KB.PR_WAVES[wave])
        return dict(KB.PR_BOSS)

    def wave_spawn(self, wave, now, alive=None):
        """A wave in its corner (the Stingers in the middle); alive: [[tip, hp, shield]] left of it when the run paused."""
        CE = _ce()
        waves = len(KB.PR_WAVES)
        st = self.st()
        if st is not None:
            with KL.LOCK:
                st['wave'] = wave
        cx, cy = CE.WINGS[wave % len(CE.WINGS)] if wave < waves else CE.BOSS_AT
        w = self.w
        if alive:
            todo = [(a[0], a[1], a[2]) for a in alive if isinstance(a, (list, tuple)) and len(a) >= 3]
        else:
            todo = [(tip, None, None) for tip, cnt in self.wave_counts(wave).items() for _ in range(cnt)]
        for tip, hp, sh in todo:
            a, d = random.uniform(0, 2 * math.pi), random.uniform(200, 1400)
            self.spawn(tip, w.map_w * cx + math.cos(a) * d, w.map_h * cy + math.sin(a) * d, hp=hp, shield=sh)
        count = len(self.ids)
        self.ce.log('   clan portal: [%s] pirate wave %d: %d%s (bots %d)' % (self.tag_name, wave + 1, count, ' (left of it)' if alive else '',
                                                                          self.n_in()))
        if wave < waves:
            return [self.say(TX.CLAN_PR_WAVE, n=wave + 1, total=waves, count=count)]
        return [self.say(TX.CLAN_PR_BOSS, count=count)]

    def pirate(self, st, now):
        s = {'waves': len(KB.PR_WAVES)}
        if self.phase == 'break':
            if now < self.break_until:
                return []
            self.phase = 'fight'
            return self.wave_spawn(int(st.get('wave') or 0) + 1, now)
        self.gone()
        if self.ids:
            return []
        wave = int(st.get('wave') or 0)
        if wave < s['waves']:                                   # the wave (or the last wave) is destroyed: the next after a break
            self.phase = 'break'
            self.break_until = now + BREAK_SEC
            return []
        return self.end(True, 'done', from_world=True)

    # -- the bots' queue (applied here, in the world thread)
    def drain(self, now):
        with _LOCK:
            q, self.queue = self.queue, []
        msgs = []
        st = self.st()
        for what, uid in q:
            b = self.bots.get(uid)
            if b is None:
                continue
            if what == 'join':
                pct = self.difficulty()
                if st is not None:
                    with KL.LOCK:
                        lst = st.setdefault('joined', [])
                        row = next((j for j in lst if j.get('uid') == uid), None)
                        if row is None:
                            lst.append({'uid': uid, 'name': b.name, 'level': int(getattr(b, 'level', 0) or 0), 'state': 'in', 'at': now})
                        else:
                            row.update(state='in', at=now)
                msgs.append(self.say(TX.CP_JOINED, bot=b.name, name=self.name(), n=self.inside(), max=MAX_INSIDE))
                self.ce.log('   clan portal: [%s] %s bot %s joined (difficulty %d%%)' % (self.tag_name, self.event, b.name, pct))
            else:
                with _LOCK:
                    state = self.state.get(uid, 'left')
                if st is not None:
                    with KL.LOCK:
                        row = next((j for j in st.setdefault('joined', []) if j.get('uid') == uid), None)
                        if row is not None:
                            row.update(state=state, at=now)
                msgs.append(self.say(TX.CP_BOT_LEFT, bot=b.name, name=self.name()))
                self.ce.log('   clan portal: [%s] %s bot %s left (%s)' % (self.tag_name, self.event, b.name, state))
        if q:
            KL.changed(self.k)
        return msgs

    # -- the end
    def end(self, ok, reason, from_world=False, lang=None):
        """The run ends once -> messages for the client of the world that called it (the instance's, or the new map's from attach). The
        remaining enemies leave (world running), the clan record is written, the bots' hook runs, a completed Pirate Raid pays the owner."""
        with _LOCK:
            if self.over:
                return []
            self.over = True
            self.ended = reason
            self.phase = 'done' if ok else 'failed'
            if LIVE.get(self.owner) is self:
                LIVE.pop(self.owner, None)
            bots = [b for u, b in self.bots.items() if self.state.get(u) == 'in']
        w = self.w
        running = not w.stopped
        msgs, out = [], []
        if running:
            for n in self.alive():
                n.clan_left = True
                out += w.remove_npc(n)
        st = self.st()
        name = self.name()
        if st is not None:
            with KL.LOCK:
                st.update(active=False, done=time.time(), ok=bool(ok), end=reason, remaining=0, inside=0, resume=None)
                if ok:                                  # (round 2) the reward goes to every member of the clan, once each
                    st['present'] = members_of(KL.CLANS.get(self.cid) or self.k, self.owner_name)
            KL.changed(self.k)
            self.ce.saved(self.k)
            if ok:
                self.ce.news(self.k, TX.say(TX.CLAN_EVENT_DONE, self.lang(), name=name))
        self.ce.log('   clan portal: [%s] %s ended: %s' % (self.tag_name, self.event, reason))
        if on_bots_end is not None:
            try:
                on_bots_end(w, bots, self.event, bool(ok), None)      # (round 2) their reward comes with every clan bot's below
            except Exception:
                self.ce.log('   clan portal: bots end error\n%s' % traceback.format_exc())
        if ok and st is not None:
            reward_bots(self.ce, KL.CLANS.get(self.cid) or self.k, self.event, st)
        if ok:
            msgs.append(self.say(TX.CLAN_EVENT_DONE, name=name))
            if st is not None:
                msgs += self.ce.pending_reward(self.k)
            if running and self.exit:
                w.auto_jump(self.exit, 6)
        elif reason == 'died':
            msgs.append(self.say(TX.CP_DIED, name=name))
        elif reason == 'time':
            msgs.append(self.say(TX.CP_TIME, name=name))
            if running and self.exit and not w.hero_dead:
                w.auto_jump(self.exit, 5)
        else:
            msgs.append(self.say(TX.CP_LEFT, name=name))
            if from_world and running and self.exit and not w.hero_dead:
                w.auto_jump(self.exit, 5)
        if running and out:
            w.send(out)
        return msgs

    def pause(self, reason):
        """(round 2) The pilot died with tries left ('died'), or left the map ('left': exit portal, jump, logout, the world stopped): the
        run waits with its progress (st['resume']); its portal on X-1 takes him back -> messages for the client."""
        if self.over:
            return []
        w = self.w
        st = self.st()
        if self.event == 'demaner' and st is not None and self.phase == 'fight':
            # freighters destroyed since the last step (demaner() counts them every STEP_SEC): the snapshot below leaves them out, so they
            # must be in 'killed' too, or the resumed convoy could never reach DM_FREIGHTERS
            CE = _ce()
            n = sum(1 for tip in self.gone() if tip == CE.FREIGHTER)
            if n:
                with KL.LOCK:
                    st['killed'] = int(st.get('killed') or 0) + n
        # (before the phase changes: snap() reads it) a stopped world keeps its aliens (world.stop does not clear npcs); an emptied
        # one: the last snapshot (2 s old)
        snap = self.snap() if not w.stopped or w.npcs or not (st or {}).get('resume') else st['resume']
        with _LOCK:
            if self.over:
                return []
            self.over = True
            self.paused = True
            self.ended = 'pause_' + reason
            self.phase = 'paused'
            if LIVE.get(self.owner) is self:
                LIVE.pop(self.owner, None)
            bots = [b for u, b in self.bots.items() if self.state.get(u) == 'in']
        running = not w.stopped
        out = []
        if running:
            for n in self.alive():
                n.clan_left = True
                out += w.remove_npc(n)
        lives = LIVES
        keep = False
        if st is not None:
            with KL.LOCK:
                st.update(entered=0, inside=0, remaining=len(snap.get('alive') or []), resume=snap, portal_at='', paused_at=time.time())
                lives = int(st.get('lives', LIVES))
                keep = bool(st.get('active')) and lives > 0
                if not keep:
                    for j in st.get('joined') or []:
                        if isinstance(j, dict) and j.get('state') == 'in':
                            j['state'] = 'left'
            KL.changed(self.k)
            self.ce.saved(self.k)
        self.ce.log('   clan portal: [%s] %s paused: %s (lives %d, wave %s, aliens left %d)'
                    % (self.tag_name, self.event, reason, lives, (st or {}).get('wave'), len(snap.get('alive') or [])))
        if keep:                                # (rv5) its bots stay with the run (run_of) and are inside the next try (attach)
            with _LOCK:
                PAUSED[self.owner] = self
        elif on_bots_end is not None:
            try:
                on_bots_end(w, bots, self.event, False, None)
            except Exception:
                self.ce.log('   clan portal: bots end error\n%s' % traceback.format_exc())
        pmap = H.label(_home(self.ce.p))
        msgs = [self.say(TX.CP_PAUSE_DIED if reason == 'died' else TX.CP_PAUSE_LEFT, name=self.name(), lives=lives, map=pmap)]
        if running and out:
            w.send(out)
        return msgs


def members_of(k, owner_name=''):
    """Every member's name of the clan (its human pilots and its bots): who a completed run's reward goes to."""
    names = [str((m or {}).get('name') or a) for a, m in ((k or {}).get('members') or {}).items()]
    if owner_name and owner_name.lower() not in {x.lower() for x in names}:
        names.append(owner_name)
    return names


def reward_bots(ce, k, event, st):
    """A completed run's reward for every bot of the clan, once per run (bot.clan_event.reward_clan_bots; the human members get theirs
    through clan_events.ClanEvents.pending_reward)."""
    run = st.get('run')
    with KL.LOCK:
        if not run or st.get('bots_paid') == run:
            return False
        st['bots_paid'] = run
    try:
        rows = KB.reward_rows(event)
        import bot.clan_event as CEV
        CEV.reward_clan_bots(k, rows, run=run, event=event)
        ce.log('   clan portal: [%s] %s reward to the clan bots (%d rows)' % (k.get('tag', ''), event, len(rows)))
        return True
    except Exception:
        ce.log('   clan portal: clan bots reward error\n%s' % traceback.format_exc())
        return False


# ------------------------------------------------------------ the bots' contract (bot/clan_event.py uses only these)
def _open(inst):
    return not inst.over and inst.phase in ('intro', 'fight', 'break') and not inst.w.stopped


def _shape(inst):
    with _LOCK:
        acc = list(inst.bots)
        ins = [u for u, s in inst.state.items() if s == 'in']
    return {'owner': inst.owner, 'owner_name': inst.owner_name, 'clan': int(inst.cid), 'event': inst.event, 'map': int(inst.w.map_id),
            'since': float(inst.since), 'joined': acc, 'inside': ins, 'free': max(0, MAX_BOTS - len(ins)), 'hero': tuple(inst.hero),
            'difficulty': inst.difficulty(), 'paused': bool(inst.paused)}


def open_runs(now=None):
    """Running instances that bots may join (phase intro / fight / break, world running, not over) -> [dict] (DESIGN.md §2.5)."""
    with _LOCK:
        runs = list(LIVE.values())
    return [_shape(i) for i in runs if _open(i)]


def join(owner, bot):
    """A clan bot takes a place in the owner's run -> True. It does not move the bot (the caller does)."""
    try:
        owner = int(owner)
        clan = int((bot.k or {}).get('clan') or 0)
    except (TypeError, ValueError, AttributeError):
        return False
    with _LOCK:
        inst = LIVE.get(owner)
        if inst is None or not _open(inst) or clan != int(inst.cid) or not getattr(bot, 'online', False):
            return False
        if inst.state.get(bot.uid, 'died') != 'died' or sum(1 for s in inst.state.values() if s == 'in') >= MAX_BOTS:     # already
            # accepted (in, or left / offline: one place per bot per run; one destroyed inside comes back) / full: MAX_INSIDE with the
            # pilot (round 2: 49 bots; a bot that left frees its place)
            return False
        inst.bots[bot.uid] = bot
        inst.state[bot.uid] = 'in'
        inst.queue.append(('join', bot.uid))
    return True


def leave(owner, uid, reason='left'):
    """The bot is out of the owner's run ('left' | 'died' | 'offline'): no reward, no ship. Unknown owner / uid: nothing."""
    reason = reason if reason in ('left', 'died', 'offline') else 'left'
    try:
        owner = int(owner)
    except (TypeError, ValueError):
        return
    with _LOCK:
        inst = LIVE.get(owner) or PAUSED.get(owner)
        if inst is None or inst.state.get(uid) != 'in':
            return
        inst.state[uid] = reason
        if not inst.over:
            inst.queue.append(('leave', uid))
            return
    st = inst.st()                              # (rv5) a paused run: its record now (no world drains the queue)
    with KL.LOCK:
        row = next((j for j in ((st or {}).get('joined') or []) if isinstance(j, dict) and j.get('uid') == uid), None)
        if row is not None:
            row.update(state=reason, at=time.time())


def run_of(uid):
    """The open_runs()-shaped dict of the run this bot is 'in', or None."""
    with _LOCK:
        runs = list(LIVE.values())
        paused = list(PAUSED.values())
    for inst in runs:
        with _LOCK:
            inside = inst.state.get(uid) == 'in'
        if inside and _open(inst):
            return _shape(inst)
    for inst in paused:                         # (rv5) a run between the pilot's tries keeps its bots (lives left)
        with _LOCK:
            inside = inst.state.get(uid) == 'in'
        if inside and _waits(inst):
            return _shape(inst)
    return None


def _waits(inst):
    """A paused run that still waits for the pilot's next try (its record active, not expired)."""
    st = inst.st()
    return st is not None and bool(st.get('active')) and not KB.expired(inst.event, st)


def _release(inst):
    """A paused run that will not go on (ended, expired, replaced): its bots go home (on_bots_end, no reward)."""
    with _LOCK:
        if PAUSED.get(inst.owner) is inst:
            PAUSED.pop(inst.owner, None)
        bots = [b for u, b in inst.bots.items() if inst.state.get(u) == 'in']
    if on_bots_end is not None and bots:
        try:
            on_bots_end(inst.w, bots, inst.event, False, None)
        except Exception:
            traceback.print_exc()


def is_instance(w):
    return isinstance(getattr(w, 'gate', None), Instance)


def targets(w, now=None):
    g = getattr(w, 'gate', None)
    return g.targets(now) if isinstance(g, Instance) else []


def sweep(now=None):
    """Runs whose world stopped more than ORPHAN_SEC ago pause (the pilot logged out inside; round 2: they wait with their progress);
    safe from any thread."""
    now = now or time.time()
    with _LOCK:
        runs = list(LIVE.values())
        paused = list(PAUSED.values())
    for inst in paused:
        if not _waits(inst):
            _release(inst)
    for inst in runs:
        if not inst.w.stopped:
            inst.stop_seen = None
            continue
        if inst.stop_seen is None:
            inst.stop_seen = now
        elif now - inst.stop_seen >= ORPHAN_SEC:
            try:
                inst.pause('left')                 # (round 2) the run waits for him
            except Exception:
                traceback.print_exc()
