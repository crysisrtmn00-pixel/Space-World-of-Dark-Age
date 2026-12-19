"""Clan bonus, clan upgrade points and clan events (user request 2026-12-19, screenshots of the original clan pages "БОНУС" and
"СОБЫТИЕ": "добавь в space world плюс добавь очки клана", "и вкладку бонус и бонусы").

The rules and numbers are the original (its server/clans.py, h5/clanev.py, h5/stronghold.py):
  bonus        four bonuses of the clan, 1 % per level up to 10 %: shield, experience, honor, hull (hitpoints). A level is bought with
               the clan's uridium (k['treasury_uri']) and clan upgrade points (BONUS_COST); every member gets it (player_profile.mods:
               shield / hp maximum, EP and honor of every reward; the bots' value and rewards: bot/state.py)
  points       clan upgrade points (k['upgrade_points']): 1 point per DONATE_U_PER_POINT uridium given to the clan (a member's donation
               from the clan window, and the uridium tax, which is the members' uridium going to the clan the same way), 1 point per
               minute per built Clan Battle Station of the clan, and (Space World, "clan points earned by members' play") 1 point per
               EP_PER_POINT EP a member earns from aliens, players, quests and gates (clan.taxed reasons). The bots' clans earn them the
               same way (bot/society.py: their EP, their donations)
  events       started by a member with the right (the leader, or a rank with the "pay out from the treasury" right, the clan's spending
               right): Demaner Escort (25,000 points) and Pirate Raid (5,000,000 clan uridium + 100,000 points); clan_events.py runs them
               in space
State in the clan's main record (clan.CLANS, clans.json, the members' copies): upgrade_points, uri_rest, ep_rest, bonus {kind: level},
clan_events {key: {active, at, by, start, killed, wave, done, ok, run, present}}, cbs_points_at, donors {name: uridium}.
Clan event portals (user request 2026-12-19, "зашел в порт и немедленный старт события"): a human member's activation gives him a portal
(clan_portal.py) to the event's own map; its run adds {portal, owner, entered, joined, portal_at, remaining, end}. Round 2 (the same day): full
strength for one or many, LIVES tries with the run's state kept between them (lives, resume), the portal on the company's X-1 (portal_map),
up to MAX_INSIDE members inside (inside), the rewards from clan_rewards.py (World Editor) for every member of the clan.
"""
import random, time

import clan as KL

BONUS_COST = [(50000, 25000), (150000, 75000), (250000, 125000), (425000, 212500), (725000, 362500),
              (1225000, 612500), (2075000, 1037500), (3500000, 1750000), (5925000, 2962500), (10000000, 5000000)]    # (uridium, points)
MAX_LEVEL = len(BONUS_COST)                    # 10 %
KINDS = ('shield', 'xp', 'honor', 'hp')        # the order of the original page
MOD_KEY = {'shield': 'shield', 'xp': 'ep', 'honor': 'honor', 'hp': 'hp'}      # -> player_profile.mods() keys (ratios)
EVENTS = {'demaner': {'uri': 0, 'points': 25000, 'map': '4-5'},
          'pirate': {'uri': 5000000, 'points': 100000, 'map': '5-3'}}
DONATE_U_PER_POINT = 10                        # the original game: 1 point per 10 U (1,000,000 U -> 100,000 points)
EP_PER_POINT = 1000                            # Space World: the members' play (1 point per 1,000 EP earned)
CBS_POINTS_PER_MIN = 1                         # the original game cbs.py: an active station gives its clan 1 point per minute
RIGHT = 'payout'                               # who may buy bonuses and start events (besides the leader)
PIRATE_REWARD = {'ep': 250000000, 'honor': 1000000, 'credits': 250000000, 'uridium': 500000}     # per player (the original game)
PIRATE_ITEMS = [('resource_logfile', 5000, 1.0), ('equipment_generator_shield_sg3n-b03', 1, 0.35)]
PIRATE_SHIPS = ['ship_g-vanquisher', 'ship_g-sovereign', 'ship_g-peacemaker']      # one of those not owned (all owned: none)
FIELDS = ('upgrade_points', 'uri_rest', 'ep_rest', 'bonus', 'clan_events', 'cbs_points_at', 'donors', 'treasury_uri')


def points(k):
    return int((k or {}).get('upgrade_points') or 0)


def level(k, kind):
    return max(0, min(MAX_LEVEL, int(((k or {}).get('bonus') or {}).get(kind, 0) or 0)))


def _mirror(k, p=None):
    """The fields to the profile copy of p (the main record is the one that counts; a single player without a clan file keeps the copy
    as the clan at the next login: clan.bind)."""
    if p is None:
        return
    s = p.d.get('clan')
    if s is not None and s is not k and s.get('id') == k.get('id'):
        for f in FIELDS:
            if f in k:
                s[f] = KL.copy.deepcopy(k[f]) if isinstance(k[f], (dict, list)) else k[f]


def add_points(k, n, p=None):
    """n clan upgrade points to the clan (under the lock; written with clans.json, no version change: no copy refresh per kill)."""
    n = int(n)
    if n <= 0 or not k:
        return 0
    with KL.LOCK:
        k['upgrade_points'] = points(k) + n
        _mirror(k, p)
    KL.save()
    return n


def from_uridium(k, uri, p=None, who=None):
    """Uridium given to the clan (donation or uridium tax): 1 point per DONATE_U_PER_POINT U, the rest kept -> points gained."""
    uri = int(uri)
    if uri <= 0 or not k:
        return 0
    with KL.LOCK:
        rest = int(k.get('uri_rest') or 0) + uri
        pts = rest // DONATE_U_PER_POINT
        k['uri_rest'] = rest % DONATE_U_PER_POINT
        k['upgrade_points'] = points(k) + pts
        if who:
            d = k.setdefault('donors', {})
            d[who] = int(d.get(who, 0)) + uri
        _mirror(k, p)
    KL.save()
    return pts


def from_payout(k, uri, p=None):
    """Uridium paid out of the clan treasury (clan.Clan.payout_uri) takes back the points it gave (1 per DONATE_U_PER_POINT U, never
    below 0; under KL.LOCK): otherwise donate + pay out to oneself bought points for the 20 % fee, 2 U a point instead of 10."""
    n = int(uri) // DONATE_U_PER_POINT
    if n > 0 and k:
        k['upgrade_points'] = max(0, points(k) - n)
        _mirror(k, p)
    return n


def from_ep(p, ep):
    """A member earned EP by playing (player_profile.gain with a clan.taxed reason): 1 point per EP_PER_POINT EP."""
    ep = int(ep or 0)
    if ep <= 0 or not p.d['pilot'].get('clanId'):
        return 0
    k = KL.clan_of(p)
    if k is None:
        return 0
    return _ep_points(k, ep, p)


def _ep_points(k, ep, p=None):
    with KL.LOCK:
        rest = int(k.get('ep_rest') or 0) + int(ep)
        pts = rest // EP_PER_POINT
        k['ep_rest'] = rest % EP_PER_POINT
        if pts:
            k['upgrade_points'] = points(k) + pts
        _mirror(k, p)
    if pts:
        KL.save()
    return pts


def cbs_accrue(k, p, now=None):
    """1 point per minute per built Clan Battle Station of the clan since the last accrual (clan.stations) -> points gained."""
    now = now or time.time()
    if not k:
        return 0
    with KL.LOCK:
        last = float(k.get('cbs_points_at') or 0)
        if not last:
            k['cbs_points_at'] = now
            return 0
        mins = int((now - last) // 60)
        if mins <= 0:
            return 0
        k['cbs_points_at'] = last + mins * 60
    try:
        n = len(KL.stations(k, p))
    except Exception:
        n = 0
    return add_points(k, min(mins, 72 * 60) * n * CBS_POINTS_PER_MIN, p) if n else 0


# ------------------------------------------------------------ effects
def mods(p):
    """The clan bonus as player_profile.mods() keys {shield, hp, ep, honor: ratio} (1 % per level)."""
    if not p.d['pilot'].get('clanId'):
        return {}
    k = KL.clan_of(p)
    b = (k or {}).get('bonus') or {}
    return {MOD_KEY[x]: level(k, x) / 100.0 for x in KINDS if b.get(x)}


def bot_share(bot, kind):
    """The clan bonus of a bot (bot/state.py: its value and rewards): ratio of 'shield', 'hp', 'xp' or 'honor'."""
    cid = int((bot.k or {}).get('clan') or 0)
    if not cid:
        return 0.0
    k = KL.CLANS.get(cid)
    if not k or not (k.get('bonus') or {}).get(kind):
        return 0.0
    return level(k, kind) / 100.0 if bot.name.lower() in k['members'] else 0.0


def apply_members(k):
    """A bonus level changed: the connected members' ship maximums again (shop.apply_stats: HP / shield) -> how many were refreshed."""
    n = 0
    for a, s in KL.human_people().items():
        if a not in k['members'] or s.session is None:
            continue
        shop = getattr(s.session, 'shop', None)
        if shop is None:
            continue
        try:
            msgs = shop.apply_stats()
        except Exception:
            continue
        if msgs:
            s.send(msgs, 'clan bonus')
        n += 1
    return n


# ------------------------------------------------------------ actions (the clan window: panel_channel /clan/action)
def can(c, k):
    """May this member buy bonuses and start events: the leader or a rank with the RIGHT."""
    return bool(k) and c.right(RIGHT, k)


def _log(k, c, amount, kind, reason):
    k.setdefault('treasury_log_uri', []).insert(0, {'balanceUserId': int(c.p.user_id or 0), 'credits': int(amount), 'insertDate': KL.stamp(),
                                                    'toName': '', 'fromName': c.p.d['pilot'].get('userName', ''), 'moneyType': kind,
                                                    'reason': reason})
    del k['treasury_log_uri'][200:]


def upgrade(c, kind):
    """One level more of a clan bonus -> (ok, message key, {placeholder: value})."""
    k = c.k
    if not k:
        return False, 'err_clan_no_access', {}
    if kind not in KINDS:
        return False, 'oo_clan_bonus_unknown', {}
    if not can(c, k):
        return False, 'err_clan_noRights', {}
    with KL.LOCK:
        lv = level(k, kind)
        if lv >= MAX_LEVEL:
            return False, 'oo_clan_bonus_max', {}
        uri, pts = BONUS_COST[lv]
        if int(k.get('treasury_uri') or 0) < uri or points(k) < pts:
            return False, 'oo_clan_bonus_cost', {'%LEVEL%': str(lv + 1), '%URI%': '{:,}'.format(uri), '%POINTS%': '{:,}'.format(pts)}
        k['treasury_uri'] = int(k.get('treasury_uri') or 0) - uri
        k['upgrade_points'] = points(k) - pts
        k.setdefault('bonus', {})[kind] = lv + 1
        _log(k, c, uri, 'bonus', '%s %d%%' % (kind, lv + 1))
    c.changed(k)
    apply_members(k)
    c.log('   clan bonus: [%s] %s %d%% (%d U., %d points)' % (k['tag'], kind, lv + 1, uri, pts))
    return True, 'oo_clan_bonus_up', {'%NAME%': ':res:oo_clan_bonus_' + kind, '%AMOUNT%': str(lv + 1)}


def activate(c, key):
    """Start a clan event -> (ok, message key, {placeholder: value})."""
    k = c.k
    if not k:
        return False, 'err_clan_no_access', {}
    ev = EVENTS.get(key)
    if ev is None:
        return False, 'oo_clan_event_unknown', {}
    if not can(c, k):
        return False, 'err_clan_noRights', {}
    name = {'%NAME%': ':res:oo_clan_event_' + key, '%MAP%': ev['map']}
    with KL.LOCK:
        st = (k.get('clan_events') or {}).get(key) or {}
        if st.get('active') and not expired(key, st):
            return False, 'oo_clan_event_active', name
        if int(k.get('treasury_uri') or 0) < ev['uri'] or points(k) < ev['points']:
            return False, 'oo_clan_event_cost', dict(name, **{'%URI%': '{:,}'.format(ev['uri']), '%POINTS%': '{:,}'.format(ev['points'])})
        k['treasury_uri'] = int(k.get('treasury_uri') or 0) - ev['uri']
        k['upgrade_points'] = points(k) - ev['points']
        # (2026-12-19) a portal run: the pilot's own instance map (clan_portal.py); the portal opens next to the home base of his company's
        # X-1 (round 2: LIVES tries, the run goes on after a death)
        pmap = x1_label(c.p.d['pilot'].get('factionId'))
        name['%MAP%'] = pmap
        k.setdefault('clan_events', {})[key] = {'active': True, 'at': time.time(), 'by': c.p.d['pilot'].get('userName', ''),
                                                'run': '%d|%s|%d' % (k['id'], key, int(time.time() * 1000)), 'start': 0, 'killed': 0,
                                                'wave': 0, 'present': [], 'portal': True, 'owner': int(c.p.user_id or 0), 'entered': 0,
                                                'joined': [], 'portal_at': '', 'remaining': 0, 'end': None, 'lives': LIVES,
                                                'portal_map': pmap, 'inside': 0}
        if ev['uri']:
            _log(k, c, ev['uri'], 'event', key)
    c.changed(k)
    c.log('   clan event: [%s] %s started by %s' % (k['tag'], key, c.p.d['pilot'].get('userName', '')))
    return True, 'oo_clan_event_portal', name


def recall(c, key):
    """The owner's waiting portal next to him again (the clan window's PORTAL HERE: clan_portal.portal_tick moves it at its next second)
    -> (ok, message key, {placeholder: value})."""
    k = c.k
    if not k:
        return False, 'err_clan_no_access', {}
    if key not in EVENTS:
        return False, 'oo_clan_event_unknown', {}
    name = {'%NAME%': ':res:oo_clan_event_' + key}
    with KL.LOCK:
        st = (k.get('clan_events') or {}).get(key) or {}
        if not (st.get('active') and st.get('portal') and not st.get('entered') and int(st.get('owner') or 0) == int(c.p.user_id or 0)):
            return False, 'oo_clan_event_no_portal', name
        st['recall'] = True
    c.log('   clan portal: [%s] %s portal recalled' % (k['tag'], key))
    return True, 'oo_clan_event_recalled', name


def donate(c, amount):
    """A member's uridium to the clan's uridium treasury: 1 upgrade point per DONATE_U_PER_POINT U -> (ok, key, args, messages)."""
    k = c.k
    if not k:
        return False, 'err_clan_no_access', {}, []
    amount = int(amount or 0)
    if amount <= 0:
        return False, 'oo_clan_donate_none', {}, []
    with c.p.lock:
        have = int(c.p.d['pilot'].get('uridium', 0))
    if have < amount:
        return False, 'oo_clan_donate_short', {'%AMOUNT%': '{:,}'.format(have)}, []
    c.p.gain(uridium=-amount, reason='clan_donation', detail=k['name'])
    with KL.LOCK:
        k['treasury_uri'] = int(k.get('treasury_uri') or 0) + amount
        log = {'balanceUserId': int(c.p.user_id or 0), 'credits': amount, 'insertDate': KL.stamp(), 'toName': k['name'],
               'fromName': c.p.d['pilot'].get('userName', ''), 'moneyType': 'donation', 'reason': ''}
        k.setdefault('treasury_log_uri', []).insert(0, log)
        del k['treasury_log_uri'][200:]
    pts = from_uridium(k, amount, c.p, who=c.me)
    c.changed(k)
    c.log('   clan donation: [%s] %d U. -> +%d points' % (k['tag'], amount, pts))
    return True, 'oo_clan_donated', {'%AMOUNT%': '{:,}'.format(amount), '%POINTS%': '{:,}'.format(pts)}, (c.m.money_msgs() if c.m else [])


# ------------------------------------------------------------ the bots' clans (bot/society.clan_actions, every clan round of a member)
DAY = 86400


def bot_tick(b, k, now):
    """A bot member: its EP earned since the last round as points (bot/state.earn keeps _clan_ep); once a day it may donate a little of
    its uridium; the leader buys the cheapest bonus level the clan can pay (every 6 hours) and counts the stations' points."""
    ep = b.__dict__.pop('_clan_ep', 0)
    if ep > 0:
        _ep_points(k, ep)
    me = b.name.lower()
    u = k['members'].get(me)
    if u is None:
        return
    if now - float(u.get('donated_at') or 0) >= DAY and b.r.random() < 0.5:
        u['donated_at'] = now
        give = int(int(b.k.get('uridium') or 0) * b.r.uniform(0.01, 0.05))
        if give >= 1000:
            b.k['uridium'] = int(b.k['uridium']) - give
            with KL.LOCK:
                k['treasury_uri'] = int(k.get('treasury_uri') or 0) + give
            from_uridium(k, give, who=me)
    if k.get('leader') == me and now - float(k.get('bonus_check_at') or 0) >= 6 * 3600:
        k['bonus_check_at'] = now
        options = sorted((BONUS_COST[level(k, x)], x) for x in KINDS if level(k, x) < MAX_LEVEL)
        for (uri, pts), kind in options:
            if int(k.get('treasury_uri') or 0) >= uri and points(k) >= pts:
                with KL.LOCK:
                    k['treasury_uri'] = int(k.get('treasury_uri') or 0) - uri
                    k['upgrade_points'] = points(k) - pts
                    k.setdefault('bonus', {})[kind] = level(k, kind) + 1
                KL.changed(k)
                break
    if k.get('leader') == me:
        cbs_accrue(k, None, now)              # the clan's built stations (cbs.shared: the bots' stations are in the shared record)


# ------------------------------------------------------------ the clan window's data (clan_view.summarize)
def summary(k, now=None, me=None, lang=None):
    """The window's Bonus and Event tabs: points, the clan's uridium, each bonus with its level and the next level's price, each event
    with its price, state, tries left, the members inside, the portal's map and its rewards (clan_rewards). me: the viewing pilot's
    lower-case name (a portal run's 'mine' and, with no run, the X-1 of his company); lang: the reward names' language."""
    now = now or time.time()
    me = str(me or '').strip().lower()
    ev = (k or {}).get('clan_events') or {}
    mine_company = ((k or {}).get('members') or {}).get(me, {}).get('company') if me else None
    out_ev = {}
    for key, e in EVENTS.items():
        st = ev.get(key) or {}
        portal, active = bool(st.get('portal')), bool(st.get('active')) and not expired(key, st, now)
        running = portal and active and bool(st.get('entered'))
        joined = [{'name': str(j.get('name') or ''), 'level': int(j.get('level') or 0), 'state': str(j.get('state') or 'in')}
                  for j in (st.get('joined') or []) if isinstance(j, dict)]
        n_in = sum(1 for j in joined if j['state'] == 'in') if running else 0
        try:
            rewards = reward_names(reward_rows(key), lang)
        except Exception:
            rewards = []
        out_ev[key] = {'uri': e['uri'], 'points': e['points'], 'map': e['map'], 'active': active,
                       'started': bool(st.get('entered') if portal else st.get('start')), 'killed': int(st.get('killed') or 0),
                       'wave': int(st.get('wave') or 0),
                       'left': max(0, int(st['start'] + DM_TIME - now)) if key == 'demaner' and active and st.get('start') else None,
                       'by': st.get('by', ''), 'done': st.get('done'), 'ok': st.get('ok'),
                       # (2026-12-19) portal runs (clan_portal.py)
                       'portal': portal, 'phase': ('running' if st.get('entered') else 'ready') if portal and active else None,
                       'mine': bool(me) and str(st.get('by') or '').lower() == me, 'owner': st.get('by', ''),
                       'portal_at': str(st.get('portal_at') or ''), 'remaining': int(st.get('remaining') or 0) if portal and active else 0,
                       'joined': joined, 'difficulty': 100, 'end': st.get('end'), 'instance': INSTANCE_NAME[key],
                       # (2026-12-19, round 2) full strength, LIVES tries, up to MAX_INSIDE members inside, the portal on X-1
                       'lives': max(0, int(st.get('lives', LIVES) if portal and (active or st.get('done')) else LIVES)),
                       'lives_max': LIVES, 'inside': (1 + n_in) if running else 0, 'max_inside': MAX_INSIDE,
                       'portal_map': str(st.get('portal_map') or '') if portal and active else x1_label(mine_company),
                       'progress': bool(portal and active and not st.get('entered') and (st.get('start') or st.get('wave') or st.get('killed'))),
                       'rewards': rewards}
    return {'upgrade_points': points(k), 'bonus': [{'kind': x, 'level': level(k, x), 'max': MAX_LEVEL,
                                                    'uri': BONUS_COST[level(k, x)][0] if level(k, x) < MAX_LEVEL else 0,
                                                    'points': BONUS_COST[level(k, x)][1] if level(k, x) < MAX_LEVEL else 0} for x in KINDS],
            'events': out_ev, 'pirate_reward': dict(PIRATE_REWARD, logfiles=PIRATE_ITEMS[0][1], bo3_chance=int(PIRATE_ITEMS[1][2] * 100)),
            'donate_rate': DONATE_U_PER_POINT, 'ep_rate': EP_PER_POINT, 'cbs_rate': CBS_POINTS_PER_MIN,
            'freighters': DM_FREIGHTERS, 'waves': len(PR_WAVES), 'event_minutes': DM_TIME // 60,
            # the events' shapes at full strength (the key 'solo' is kept for the window's older code: the same numbers for one or many)
            'solo': {'demaner': {'freighters': DM_FREIGHTERS, 'escorts': DM_ESCORTS, 'minutes': DM_TIME // 60, 'hp_pct': 100},
                     'pirate': {'waves': len(PR_WAVES), 'wave_size': sum(PR_WAVES[0].values()), 'stingers': sum(PR_BOSS.values()),
                                'boss_hp_pct': 100}},
            'max_bots': MAX_BOTS, 'bot_step_pct': 0, 'lives_max': LIVES, 'max_inside': MAX_INSIDE}


# the events' shapes (clan_events.py and clan_portal.py run them; here for the window's text)
DM_TIME = 15 * 60
DM_FREIGHTERS, DM_ESCORTS = 3, 12
# Pirate Raid: the original Pirate Stronghold, four waves of 40 pirates (a quarter of each wing's guards: its GUARDS), then the 3 Stingers
PR_WAVES = [{'334': 11, '333': 7, '332': 8, '331': 14}, {'334': 11, '333': 7, '332': 8, '331': 14},
            {'334': 11, '333': 7, '332': 8, '331': 14}, {'334': 11, '333': 7, '332': 8, '331': 14}]
PR_BOSS = {'330': 3}
# (2026-12-19, round 2: "4 волны по 40 и босс сильные как задумывались без неуязвимого щита и не важно для одиночки или для группового
# прохождения") the portal runs use these shapes at the aliens' own strength (Demaner: 3 freighters 20M HP + 180M shield, 12 escorts,
# 15 minutes; Pirate Raid: 4 waves of 40, then 3 Stingers), the same for one pilot or a full clan; no invulnerability on any of them.
# "если погибает лидер клана то есть еще 4 шанса ... и продолжается": LIVES tries per activation, the run keeps its state between them.
# "в событие могут попадать все 50 участников": the pilot and up to MAX_BOTS clan bots inside. "порт открывается на х-1 карте": X1.
LIVES = 5
MAX_INSIDE = 50
MAX_BOTS = MAX_INSIDE - 1                      # the pilot + 49 clan bots
BOT_STEP = 0.0                                 # (round 2) no difficulty per bot any more (kept for the bots package's imports)
INSTANCE_NAME = {'demaner': 'Demaner Escort', 'pirate': 'Pirate Raid'}
X1 = {1: 1, 2: 5, 3: 9}                        # company -> its X-1 map (galaxy_gates.HOME_MAP)
X1_LABEL = {1: '1-1', 2: '2-1', 3: '3-1'}


def x1_label(company):
    try:
        return X1_LABEL.get(int(company or 0), '')
    except (TypeError, ValueError):
        return ''


PAUSE_MAX = 24 * 3600        # (user 2026-12-19 "Да, сутки") a portal run nobody enters for a day is over (activated or paused)


def expired(key, st, now=None):
    """A Demaner portal run whose 15 minutes ran out while nobody was inside (the pilot died or left and did not come back in time), or
    any portal run nobody entered for PAUSE_MAX since its activation or its last pause."""
    if not (st.get('active') and st.get('portal') and not st.get('entered')):
        return False
    now = now or time.time()
    if key == 'demaner' and st.get('start') and now - float(st['start']) >= DM_TIME:
        return True
    return now - max(float(st.get('paused_at') or 0), float(st.get('at') or 0)) >= PAUSE_MAX


def expired_why(key, st, now=None):
    """'time' (Demaner's 15 minutes) or 'expired' (a day without anyone inside)."""
    now = now or time.time()
    return 'time' if key == 'demaner' and st.get('start') and now - float(st['start']) >= DM_TIME else 'expired'


# ------------------------------------------------------------ the rewards (clan_rewards.py: editable in the World Editor)
def default_rows(key):
    """The built-in rewards (clan_rewards.py's own defaults are the ones that count; this is the fallback without that module)."""
    pirate = ([{'id': 'currency_experience', 'amount': PIRATE_REWARD['ep'], 'chance': 1.0},
               {'id': 'currency_honour', 'amount': PIRATE_REWARD['honor'], 'chance': 1.0},
               {'id': 'currency_credits', 'amount': PIRATE_REWARD['credits'], 'chance': 1.0},
               {'id': 'currency_uridium', 'amount': PIRATE_REWARD['uridium'], 'chance': 1.0}]
              + [{'id': loot, 'amount': n, 'chance': ch} for loot, n, ch in PIRATE_ITEMS]
              + [{'id': 'ship_random', 'amount': 1, 'chance': 1.0}])
    if key == 'pirate':
        return pirate
    return [dict(r, amount=max(1, r['amount'] // 4)) for r in pirate if r['id'] != 'ship_random']


def reward_rows(key, world=None):
    """[{'id', 'amount', 'chance'}] of an event (clan_rewards.rows: the World Editor's rows of the active world)."""
    try:
        import clan_rewards as CR
    except ImportError:
        return default_rows(key)
    return CR.rows(key, world)


def reward_names(rows, lang=None):
    try:
        import clan_rewards as CR
    except ImportError:
        return [{'name': r['id'], 'amount': int(r['amount']), 'chance': float(r['chance']), 'icon': ''} for r in rows]
    return CR.names(rows, lang)


def pick_ship(p):
    """The Pirate Raid's ship: one of PIRATE_SHIPS the pilot does not own (None when all are owned)."""
    owned = {str(s.get('lootId')) for s in (p.d.get('ships') or {}).values() if isinstance(s, dict)}
    left = [x for x in PIRATE_SHIPS if x not in owned]
    return random.choice(left) if left else None
