"""Clan event portals (2026-12-19): online bots of the pilot's clan join his private event map (Demaner Escort / Pirate Raid).

The server's clan_portal.py runs the instance; this module only decides who joins, moves them in, watches them while they are inside and
sends them home when the run ends (the clan_portal.on_bots_end hook). Everything goes through clan_portal's thread-safe
functions (DESIGN.md §2.5): no world lock is taken here, and the world thread's hook never waits for the bot lock (ship.bots_do).
Without clan_portal (an older server) the feature is off.

User rules of 19 December (round 2): up to 50 clan members inside (the run's 'free' places, no bot cap here), a bot destroyed inside
may come back after its repair while the run goes on (the run has lives and continues), and a completed run pays EVERY bot of the
clan once, inside or not, online or not (reward_clan_bots, called by the server with the clan_rewards rows); the run's end hook no
longer pays anybody itself.
"""
import sys, time

from . import catalog as K

CHECK_SEC = 5.0                # the bots thread looks at the open runs at most this often (manager._tick)
MIN_LEVEL = 1                  # every clan member may come (user 19 Dec: all 50 members, not only 4)
DELAY = (5.0, 45.0)            # personal delay after the run started (or after its repair): they arrive one by one
GRACE_SEC = 15.0               # after the draft the jump may wait in the deferred queue: no "left the map" before this
FORGET_SEC = 60.0              # a run that is over: its bookkeeping on the bot is dropped after this
PLAN_SEC = 7200                # the goal's longest hold (a run with 5 lives and the pilot's way back can be long)
BUSY = ('gate', 'mod', 'duel', 'pvp_match', 'clan_event')    # inside a gate / mode / duel / match: does not come
DRAFTED = {}                   # uid -> Bot: the bots this module moved into a run (bots thread / bots_do only)
PAID_KEEP = 20                 # run keys a bot remembers as paid (b.k['cp_paid']): a repeated call for the same run pays nobody twice
SHIP_RANDOM = 'ship_random'    # clan_rewards' special id: one of clan_bonus.PIRATE_SHIPS
_last = [0.0]


def portal():
    """The server's clan_portal module (hook registered), or None: the feature is off."""
    CP = sys.modules.get('clan_portal')
    if CP is None:
        try:
            import clan_portal as CP
        except ImportError:
            return None
    if getattr(CP, 'on_bots_end', None) is not release:
        CP.on_bots_end = release
    return CP


def _register_at_import():
    # at import only when the server already loaded it (no import cycle from bot.manager's import); tick() registers it otherwise,
    # always before the first bot can join
    CP = sys.modules.get('clan_portal')
    if CP is not None:
        CP.on_bots_end = release


def candidate(b, clan, now):
    t = b.target
    return (b.online and b.saved and int(b.k.get('clan') or 0) == clan and b.dead_until <= now and b.level >= MIN_LEVEL
            and not b.__dict__.get('_deferred') and not b.__dict__.get('cp_run') and (t is None or t.name not in BUSY)
            and not pvp_locked(b, now))


def pvp_locked(b, now):
    """Its ship is under the 4-X PvP portal lock (combat_items.pvp_portal_lock): the draft's jump_to would take it off the war map at once
    (as manager.bot_tick holds a new goal until the lock ends)."""
    body = b.body
    if body is None or not body.alive or not getattr(body, 'pvp_hit', 0):
        return False
    import combat_items as CIT
    return CIT.pvp_portal_lock(b.game_map, None, body.pvp_hit, now) > 0


def tick(y, now=None):
    """From the bots thread (manager._tick, under y.lock), at most every CHECK_SEC: orphaned runs end, bots inside are watched, the
    bots of the run's clan decide whether to join."""
    now = now or time.time()
    if now - _last[0] < CHECK_SEC:
        return
    _last[0] = now
    CP = portal()
    if CP is None:
        return
    try:
        CP.sweep(now)
    except Exception:
        y.log_error('clan_event_sweep')
    watch(CP, y, now)
    if y.mode == 'simple' or not y.permission('clan'):
        return
    for r in CP.open_runs(now):
        if r['free'] > 0:
            offer(CP, y, r, now)


def inside(r):
    """The uids of the run that are inside now: the server's 'inside' list (round 2), else every accepted bot (round 1 server)."""
    return set(int(u) for u in (r['inside'] if r.get('inside') is not None else r['joined']))


def offer(CP, y, r, now):
    """Each bot of the clan draws one decision per run: it joins with probability 0.35 + 0.5 x sociability, after its own delay.
    A bot destroyed inside got a new time at its death (watch): it comes back after its repair while the run is open."""
    key = (int(r['owner']), float(r['since']))
    joined = inside(r)
    free = int(r['free'])
    clan = int(r['clan'])
    for b in y.bots:
        if free <= 0:
            return
        if b.uid in joined or not candidate(b, clan, now):
            continue
        if b.__dict__.get('cp_seen') != key:
            b.cp_seen = key
            p = 0.35 + 0.5 * b.o('sociability')
            b.cp_when = r['since'] + b.r.uniform(*DELAY) if b.r.random() < p else None
        when = b.__dict__.get('cp_when')
        if when is None or now < when:
            continue
        b.cp_when = None                                  # one try per run
        if CP.join(r['owner'], b):
            free -= 1
            draft(y, b, r, now)


def join_now(owner=None, limit=None, now=None):
    """Test helper (live check, the 2-minute rule): every eligible bot of the run's clan joins at once, no delay and no draw, up to the
    run's free places (or limit) -> [bot names]. From the control channel / an in-process test; takes the bot lock like a tick."""
    import bot.manager as MGR
    y = MGR.ACTIVE
    CP = portal()
    if y is None or CP is None:
        return []
    now = now or time.time()
    out = []
    with y.lock:
        for r in CP.open_runs(now):
            if owner is not None and int(r['owner']) != int(owner):
                continue
            joined = inside(r)
            free = min(int(r['free']), limit if limit is not None else int(r['free']))
            for b in y.bots:
                if free <= 0:
                    break
                if b.uid in joined or not candidate(b, int(r['clan']), now):
                    continue
                if CP.join(r['owner'], b):
                    b.cp_seen, b.cp_when = (int(r['owner']), float(r['since'])), None
                    free -= 1
                    draft(y, b, r, now)
                    out.append(b.name)
    return out


def draft(y, b, r, now):
    """Moves the bot into the run (as team_deathmatch.draft_bots): its ship elsewhere goes, it jumps to the instance map with the
    clan_event goal; the instance spawns its ship next to the hero (ship.gate_tick, the run's roster)."""
    from . import ship as BS
    from . import abstract_sim as S
    from .brain import GOALS

    def go():
        if b.body is not None and b.body.alive:
            b.body.alive = False                          # its ship on another map goes (that world removes it)
        b.body = None
        S.jump_to(b, r['map'], y, now)
        b.k['x'] = b.k['y'] = 0
        b.en_route = None
        b.exit_request = b.logout_ready = None
        b.target, b.goal_start = GOALS['clan_event'], now
        b.plan = {'owner': int(r['owner']), 'map': int(r['map']), 'event': r['event'], 'min': PLAN_SEC}
        b.k['target'] = 'clan_event'
        b.session_end = max(b.session_end, now + 1800)
        b.__dict__.pop('carry', None)
        b.cp_run = dict(owner=int(r['owner']), map=int(r['map']), event=r['event'], since=float(r['since']), at=now, gone=None)
        DRAFTED[b.uid] = b
        b.event('clan_event_join', event=r['event'], owner=r.get('owner_name', ''))
        if not b.__dict__.get('_quiet_cp') and b.r.random() < 0.3 + 0.5 * b.o('talkativeness'):
            from . import speech as SPC
            CP = sys.modules.get('clan_portal')
            name = (getattr(CP, 'INSTANCE_NAME', {}) or {}).get(r['event'], r['event'])
            text = SPC.template(b, 'coming', map=name)
            if text:
                y.speak(b, 'clan', text, now=now + b.r.uniform(1, 6))
    BS.bots_do(y, b, go)


def watch(CP, y, now):
    """The bots inside: one that died, went offline, left the map or dropped the goal before the run ended is out (CP.leave, once) and
    goes home; a run that is over (the hook missed: a later server) sends it home without a reward."""
    for uid, b in list(DRAFTED.items()):
        info = b.__dict__.get('cp_run')
        if info is None:
            DRAFTED.pop(uid, None)
            continue
        if b.__dict__.get('_deferred'):
            continue                                       # the hook's release (or a death) waits in the queue: next time
        r = CP.run_of(uid)
        if r is None:
            if info.get('gone') is None:
                info['gone'] = now
                home(y, b, info, now)
            elif now - info['gone'] >= FORGET_SEC:
                b.__dict__.pop('cp_run', None)
                DRAFTED.pop(uid, None)
            continue
        t = b.target
        reason = None
        if not b.online:
            reason = 'offline'
        elif b.dead_until > now:
            reason = 'died'
        elif t is None or t.name != 'clan_event':
            reason = 'left'
        elif now - info['at'] >= GRACE_SEC and int(b.game_map) != info['map']:
            reason = 'left'
        if reason is None:
            continue
        try:
            CP.leave(info['owner'], uid, reason)
        except Exception:
            y.log_error('clan_event_leave')
        b.__dict__.pop('cp_run', None)
        DRAFTED.pop(uid, None)
        b.event('clan_event_out', event=info['event'], reason=reason)
        if reason == 'died':
            # the run goes on (lives, 19 Dec): after its repair the bot may come back, with its own delay (offer, same run key)
            b.cp_seen = (int(info['owner']), float(info.get('since') or 0))
            b.cp_when = max(now, b.dead_until) + b.r.uniform(*DELAY)
        home(y, b, info, now)


def home(y, b, info, now):
    """Bots thread: the bot's goal ends and it goes back to its company's X-1 if it is still on the instance map."""
    from . import abstract_sim as S
    t = b.target
    if t is not None and t.name == 'clan_event':
        b.plan['finished'] = True
        b.target = None
        b.k['target'] = None
    if int(b.game_map) == info['map'] or int(b.game_map) not in K.MAPS:
        if b.body is not None and b.body.alive:
            b.body.alive = False                           # the instance's world removes it (the roster no longer wants it)
        b.body = None
        b.__dict__.pop('carry', None)
        b.__dict__.pop('in_place_repair', None)           # died on the instance map: it respawns at its station, not with 10 % HP
        S.jump_to(b, K.ev(b.company), y, now)
    b.next_decision = max(now, b.dead_until)


def release(w, bots, event, ok, reward=None):
    """clan_portal.on_bots_end: the run ended (world thread under the world lock, or sweep with a stopped world). Their ships leave the
    instance, they return to their X-1 and decide again. No reward here (19 Dec): a completed run pays every bot of the clan once
    through reward_clan_bots, which the server calls with the editable reward rows; `reward` is accepted and ignored."""
    import bot.manager as MGR
    from . import ship as BS
    y = MGR.ACTIVE
    uids = {b.uid for b in bots}
    msgs = []
    if w is not None and not getattr(w, 'stopped', False):
        for n in [n for n in list(w.npcs.values()) if getattr(n, 'bot', None) is not None and n.bot.uid in uids]:
            msgs += BS.remove(w, n)
    if y is not None:
        for b in bots:                                    # at once if the bot lock is free, else queued: the world never waits
            BS.bots_do(y, b, lambda b=b: released(y, b, event, ok, time.time()))
    if msgs:
        w.send(msgs)


def released(y, b, event, ok, now):
    """Bots thread / bots_do: the way home (its record is popped once)."""
    info = b.__dict__.pop('cp_run', None)
    DRAFTED.pop(b.uid, None)
    if info is None:
        info = {'map': -1}                                # not drafted by us (or already out): only the way home
    t = b.target
    if t is not None and t.name == 'clan_event':
        b.plan['finished'] = True
        b.target = None
        b.k['target'] = None
    b.__dict__.pop('carry', None)
    if int(b.game_map) == info['map'] or int(b.game_map) not in K.MAPS:
        if b.body is not None and b.body.alive:
            b.body.alive = False
        b.body = None
        from . import abstract_sim as S
        S.jump_to(b, K.ev(b.company), y, now)
    b.next_decision = max(now, b.dead_until)
    b.cp_when = None                                      # no come-back into a run that is over
    b.event('clan_event_done', event=event, ok=bool(ok))


# ------------------------------------------------------------ the reward of a completed run (every bot of the clan, once)
def clan_bots(y, clan_record):
    """Every bot of the clan: its clan id is the clan's, or its name is on the clan's member list (online or not, inside or not)."""
    try:
        cid = int((clan_record or {}).get('id') or 0)
    except (TypeError, ValueError, AttributeError):
        return []
    if cid <= 0:
        return []
    members = (clan_record or {}).get('members') or {}
    out = []
    for b in list(y.bots):
        try:
            mine = int(b.k.get('clan') or 0) == cid or b.name.lower() in members
        except (TypeError, ValueError, AttributeError):
            continue
        if mine:
            out.append(b)
    return out


def reward_clan_bots(clan_record, rows, run=None, event=None):
    """The server (clan_portal, a completed run): the reward rows (clan_rewards.rows: {'id', 'amount', 'chance'}) to EVERY bot of the
    clan, each once: within this call by uid, and across calls by `run` (any string the server gives the run, e.g. 'pirate:<entered>';
    kept in the bot's record b.k['cp_paid'], so a repeated call or a restart pays nobody twice). Safe from the world thread: each bot is
    paid through ship.bots_do (at once if the bot lock is free, else queued; the world never waits). -> the number of bots paid or
    queued (0 without the bot pack)."""
    import bot.manager as MGR
    from . import ship as BS
    y = MGR.ACTIVE
    if y is None or not rows:
        return 0
    rows = [dict(r) for r in rows if isinstance(r, dict) and r.get('id')]
    key = str(run) if run is not None else None
    n = 0
    seen = set()
    for b in clan_bots(y, clan_record):
        if b.uid in seen:
            continue
        seen.add(b.uid)
        if key is not None and key in (b.k.get('cp_paid') or ()):
            continue
        if key is not None:                               # marked at once: a second call before the queued payment ran pays nobody
            b.k['cp_paid'] = (list(b.k.get('cp_paid') or ()) + [key])[-PAID_KEEP:]
        BS.bots_do(y, b, lambda b=b: pay_rows(b, rows, event))
        n += 1
    return n


def pay_rows(b, rows, event=None):
    """The rows to one bot (bots thread / bots_do) -> {id: amount} actually given. Currencies through the bot's own earning path
    (bot.reward: game settings, boosters, clan EP share); items through loot.give; 'ship_random' = one of clan_bonus.PIRATE_SHIPS the bot
    does not fly, taken only when it is stronger than its ship; currency_euro: bots have no euro (skipped). Each row by its chance."""
    from . import loot as LT
    got, money = {}, {}
    for r in rows:
        loot = str(r.get('id') or '')
        try:
            amount = int(r.get('amount') or 0)
            chance = float(r.get('chance', 1.0))
        except (TypeError, ValueError):
            continue
        if not loot or amount <= 0 or chance <= 0 or (chance < 1 and b.r.random() >= chance):
            continue
        if loot in LT.CURRENCY:
            a = LT.CURRENCY[loot]
            money[a] = money.get(a, 0) + amount
            got[loot] = got.get(loot, 0) + amount
        elif loot == 'currency_euro':
            continue
        elif loot == SHIP_RANDOM:
            s = ship_for(b)
            if s:
                LT.give(b, s, 1)
                got[s] = 1
        else:
            LT.give(b, loot, amount)
            got[loot] = got.get(loot, 0) + amount
    if money:
        # the reward is no member's play: it earns the clan no upgrade points / tax income (a human's 'clan_event' gain is no clan.taxed
        # reason; through earn() each bot's 62.5M EP of a Demaner run gave 62,500 points, more than the event costs)
        keep = (b.__dict__.get('_clan_ep', 0), b.__dict__.get('_clan_income', 0))
        b.reward(None, 1.0, **money)
        b._clan_ep, b._clan_income = keep
    b.ist('clan_events')
    b.mood.it(morale=0.15, confidence=0.05)
    b.event('clan_event_reward', event=event, items=len(got))
    return got


def ship_for(b):
    """'ship_random' for a bot: one of clan_bonus.PIRATE_SHIPS it does not fly that has more HP than its ship, or None."""
    KB = sys.modules.get('clan_bonus')
    if KB is None:
        try:
            import clan_bonus as KB
        except ImportError:
            return None
    ships = K.ITEMS.get('ships') or {}
    cur = (b.k.get('gear') or {}).get('ship')
    hp = (ships.get(cur) or {}).get('hp') or 0
    left = [s for s in (getattr(KB, 'PIRATE_SHIPS', None) or ()) if s != cur and ((ships.get(s) or {}).get('hp') or 0) > hp]
    return b.r.choice(left) if left else None


_register_at_import()
