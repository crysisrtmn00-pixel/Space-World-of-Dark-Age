"""The clan events in space (user request 2026-12-19; the original h5/clanev.py and h5/stronghold.py; the rules and prices: clan_bonus.py).
A session system (extra_events.ExtraEvents.add: attach on every map, tick once a second, under the world's lock).

Demaner Escort (25,000 clan upgrade points), the original interpretation: on 4-5 a DemaNeR convoy of 3 DemaNeR Freighters with 12 DemaNeR
escorts crosses the map on a route for 15 minutes from its first appearance. The escorts defend the convoy (they leave the route and attack
once a convoy ship is hit), the freighters keep their course and shoot back. All three freighters destroyed = the clan event is completed;
time up = the convoy leaves 4-5; the activation is used up either way. The progress (destroyed freighters, the time) is the clan's, so a
member who leaves the map and comes back (or another member) finds what is left of the convoy. Rewards = the aliens' own.

Pirate Raid (5,000,000 clan uridium + 100,000 clan upgrade points), the original Pirate Stronghold brought to an ordinary map: on 5-3
(the pirates' home) four waves of the Stronghold's pirates (a quarter of each wing's guards: 11 Spookfish, 7 Lanternfish, 8 Barbs, 14 Pikes),
each in another corner of the map, then the 3 Stingers. The wave reached is the clan's; leaving the map brings the current wave back whole
on the next visit. The Stingers destroyed = completed: every clan member who was on 5-3 during the raid gets the reward per player
(clan_bonus.PIRATE_REWARD: 250,000,000 EP, 1,000,000 honor, 250,000,000 credits, 500,000 uridium, 5,000 log disks, a 35 % chance of one
SG3N-B03 shield and one of the Vanquisher / Sovereign / Peacemaker the pilot does not own yet) at once or at their next login. The raid
stays active until it is completed.
Nothing spawns on a Galaxy Gate or other instanced map; on a shared map only the map's leader world runs the event.

(2026-12-19) A run a human member activates now is a portal run (clan_portal.py): its own map, started at once, at full strength (round 2),
clan bots may join, 5 tries, the reward for every member of the clan (pending_reward / grant: clan_rewards.py rows). The shared-map code here
runs only for the runs without 'portal' (activated before; the bots' clans).
"""
import math, random, time, weakref

import clan as KL
import clan_bonus as KB
import clan_portal as CP
import map_links as H
import texts as TX
from galaxy_gates import screen

FREIGHTER, ESCORT = 'event_demaner_freighter', 'event_demaner'
F_OFF = [(-500, 0), (0, 0), (500, 0)]
E_OFF = [(-900, -450), (-300, -500), (300, -500), (900, -450), (-900, 450), (-300, 500), (300, 500), (900, 450),
         (-1300, 0), (1300, 0), (0, -900), (0, 900)]
ROUTE = ((0.08, 0.5), (0.3, 0.25), (0.55, 0.3), (0.75, 0.7), (0.92, 0.5), (0.7, 0.2), (0.45, 0.75), (0.2, 0.7))
DM_PACE = 130                                   # the convoy's pace (the original game)
WINGS = ((0.25, 0.25), (0.75, 0.25), (0.25, 0.75), (0.75, 0.75))     # the raid's waves, one corner after the other
BOSS_AT = (0.5, 0.5)
RUNS = {}                                       # (clan id, event) -> the world running it (weak) and its aliens


def map_id(name):
    return next((i for i, n in H.NAMES.items() if n == name), None)


def tagged(w, tag):
    return [n for n in list(w.npcs.values()) if n.alive and getattr(n, 'clan_ev', None) == tag]


class ClanEvents:
    def __init__(self, profile, shop, log):
        self.p, self.shop, self.log = profile, shop, log
        self.world = None
        self.next_cbs = 0.0
        self.next_reward = 0.0

    def attach(self, world):
        self.world = world
        return CP.attach(self, world)                 # a live portal run left behind ends; on an event's own map its run starts

    def lang(self):
        return getattr(self.shop, 'lang', '') or ''

    def say(self, table, **kw):
        return screen(TX.say(table, self.lang(), **kw), big=True)

    # ------------------------------------------------------------ every second
    def tick(self, now):
        w = self.world
        k = KL.clan_of(self.p) if self.p.d['pilot'].get('clanId') else None
        # the stored HP / shield maximum (shop.apply_stats) follows the clan's hull and shield bonus however it changed: a bot leader's
        # purchase (clan_bonus.bot_tick), another member's, joining or leaving a clan
        sig = (KB.level(k, 'hp'), KB.level(k, 'shield'))
        if sig != getattr(self, 'bonus_sig', None):
            self.bonus_sig = sig
            out = (self.shop.apply_stats() or []) if self.shop is not None else []
        else:
            out = []
        if k is None:
            return out
        if now >= self.next_cbs:
            self.next_cbs = now + 60.0
            KB.cbs_accrue(k, self.p, now)
        msgs = out
        if now >= self.next_reward:
            self.next_reward = now + 5.0
            msgs += self.pending_reward(k)
        ev = k.get('clan_events') or {}
        CP.sweep(now)                               # portal runs whose pilot logged out inside (clan_portal.ORPHAN_SEC)
        if w is not None and not w.stopped:
            msgs += CP.portal_tick(self, w, k, now)   # the pilot's waiting portal next to him (clan_portal.py)
        legacy = lambda key: (ev.get(key) or {}).get('active') and not (ev.get(key) or {}).get('portal')     # shared-map runs only
        if w is not None and not w.stopped and not w.gate and legacy('pirate'):
            self.present(w, k, ev['pirate'])        # every member on 5-3 counts, also on a shared map whose leader is another world
        if w is None or w.stopped or w.gate or not w.leader():
            return msgs
        if legacy('demaner'):
            msgs += self.demaner(w, k, ev['demaner'], now)
        if legacy('pirate'):
            msgs += self.pirate(w, k, ev['pirate'], now)
        return msgs

    def run(self, k, key, w, tag):
        """The run of this clan's event in world w: the aliens it already has (a world restored from the cache, another member's world on
        a shared map) are taken over -> its record, or None when another running world holds it."""
        r = RUNS.get((k['id'], key))
        if r is not None and r['tag'] == tag:
            o = r['world']()
            if o is w:
                return r
            if o is not None and not o.stopped and str(o.map_id) == str(w.map_id) and o.shared is not None and o.shared is w.shared:
                return None                        # the map's other world runs it
        r = RUNS[(k['id'], key)] = {'world': weakref.ref(w), 'tag': tag, 'ids': set(), 'kind': {}, 'next_move': 0.0, 'new': True}
        for n in tagged(w, tag):
            r['ids'].add(n.id)
            r['kind'][n.id] = n.tip
        return r

    def spawn(self, w, r, tag, tip, x, y):
        x = min(max(int(x), 400), w.map_w - 400)
        y = min(max(int(y), 400), w.map_h - 400)
        n = w.spawn_npc_at(tip, x, y)
        n.clan_ev = tag
        n.summoned = True                          # no respawn when destroyed (world.kill)
        r['ids'].add(n.id)
        r['kind'][n.id] = tip
        return n

    def gone(self, w, r):
        """The run's aliens destroyed since the last look -> [tip] (removed ones are not counted: clan_left)."""
        out = []
        for i in list(r['ids']):
            n = w.npcs.get(i)
            if n is None or not n.alive:
                r['ids'].discard(i)
                tip = r['kind'].pop(i, None)
                if n is None or not getattr(n, 'clan_left', False):
                    out.append(tip)
        return out

    def withdraw(self, w, r):
        msgs = []
        for i in list(r['ids']):
            n = w.npcs.get(i)
            if n is not None and n.alive:
                n.clan_left = True
                msgs += w.remove_npc(n)
        r['ids'].clear()
        return msgs

    def news(self, k, text):
        """A line in the clan's news (as clan.Clan.add_news, without a Clan object: the pilot is the author)."""
        pl = self.p.d['pilot']
        with KL.LOCK:
            k['order'] = int(k.get('order', 1)) + 1
            k.setdefault('clan_news', []).insert(0, {'id': k['order'], 'type': 'news', 'name': pl.get('userName', ''),
                                                     'who': self.p.user_id, 'text': text[:500], 'date': KL.stamp()})
            del k['clan_news'][50:]

    def finish(self, k, key, st, ok):
        with KL.LOCK:
            st.update(active=False, done=time.time(), ok=bool(ok))
        KL.changed(k)
        self.log('   clan event: [%s] %s %s' % (k['tag'], key, 'completed' if ok else 'ended'))

    # ------------------------------------------------------------ Demaner Escort
    def lead(self, w, t):
        pts = [(w.map_w * x, w.map_h * y) for x, y in ROUTE]
        segs = [(pts[i], pts[(i + 1) % len(pts)]) for i in range(len(pts))]
        total = sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in segs)
        d = (t * DM_PACE) % max(total, 1)
        for a, b in segs:
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            if d <= L:
                f = d / max(L, 1)
                return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, math.atan2(b[1] - a[1], b[0] - a[0])
            d -= L
        return pts[0][0], pts[0][1], 0.0

    def demaner(self, w, k, st, now):
        if int(w.map_id) != map_id(KB.EVENTS['demaner']['map']):
            return []
        tag = st.get('run') or 'demaner'
        r = self.run(k, 'demaner', w, tag)
        if r is None:
            return []
        msgs = []
        if not st.get('start'):
            with KL.LOCK:
                st['start'] = now
            self.saved(k)
        if now - st['start'] >= KB.DM_TIME:                       # time up: the convoy leaves
            w.send(self.withdraw(w, r))
            RUNS.pop((k['id'], 'demaner'), None)
            self.finish(k, 'demaner', st, False)
            self.news(k, TX.say(TX.CLAN_DM_LEFT, self.lang(), map='4-5'))
            return [self.say(TX.CLAN_DM_LEFT, map='4-5')]
        for tip in self.gone(w, r):
            if tip == FREIGHTER:
                with KL.LOCK:
                    st['killed'] = int(st.get('killed') or 0) + 1
                self.saved(k)
                if st['killed'] < KB.DM_FREIGHTERS:
                    msgs.append(self.say(TX.CLAN_DM_KILLED, n=st['killed'], total=KB.DM_FREIGHTERS))
        if int(st.get('killed') or 0) >= KB.DM_FREIGHTERS:
            for i in list(r['ids']):                                # the escorts stay as ordinary DemaNeR (no respawn)
                n = w.npcs.get(i)
                if n is not None:
                    n.route, n.clan_ev = None, None
            RUNS.pop((k['id'], 'demaner'), None)
            self.finish(k, 'demaner', st, True)
            name = TX.say(TX.CLAN_EVENT_NAME['demaner'], self.lang())
            self.news(k, TX.say(TX.CLAN_EVENT_DONE, self.lang(), name=name))
            return msgs + [self.say(TX.CLAN_EVENT_DONE, name=name)]
        if r['new']:
            r['new'] = False
            if not r['ids']:                                        # what is left of the convoy appears
                lx, ly, _a = self.lead(w, now - st['start'])
                for i in range(KB.DM_FREIGHTERS - int(st.get('killed') or 0)):
                    self.spawn(w, r, tag, FREIGHTER, lx + F_OFF[i][0], ly + F_OFF[i][1])
                for off in E_OFF[:KB.DM_ESCORTS]:
                    self.spawn(w, r, tag, ESCORT, lx + off[0], ly + off[1])
            left = int(KB.DM_TIME - (now - st['start']))
            msgs.append(self.say(TX.CLAN_DM_START, f=sum(1 for t in r['kind'].values() if t == FREIGHTER), e=KB.DM_ESCORTS,
                                 map='4-5', min=left // 60, sec='%02d' % (left % 60)))
        if now >= r['next_move']:
            r['next_move'] = now + 2.0
            lx, ly, ang = self.lead(w, now + 3.0 - st['start'])
            ca, sa = math.cos(ang), math.sin(ang)
            ships = [w.npcs[i] for i in r['ids'] if i in w.npcs and w.npcs[i].alive]
            hit = any(n.last_hit > 0 or n.engaged for n in ships)
            for n in ships:
                if n.tip == ESCORT and hit:
                    n.route = None                                  # the escorts defend the convoy
                    if not n.engaged and not w.hero_dead:
                        n.engaged = True
                        n.next_think = now
                    continue
                off = getattr(n, 'dm_off', None)
                if off is None:
                    pool = F_OFF if n.tip == FREIGHTER else E_OFF
                    taken = {getattr(o, 'dm_off', None) for o in ships}
                    off = n.dm_off = next((o for o in pool if o not in taken), pool[0])
                ox, oy = off
                tx = min(max(lx + ox * ca - oy * sa, 400), w.map_w - 400)
                ty = min(max(ly + ox * sa + oy * ca, 400), w.map_h - 400)
                n.route = (tx, ty, now + 3.0)
                n.next_think = min(n.next_think, now)
        return msgs

    # ------------------------------------------------------------ Pirate Raid
    def pirate(self, w, k, st, now):
        if int(w.map_id) != map_id(KB.EVENTS['pirate']['map']):
            return []
        self.present(w, k, st)
        tag = '%s|%d' % (st.get('run') or 'pirate', int(st.get('wave') or 0))
        r = self.run(k, 'pirate', w, tag)
        if r is None:
            return []
        msgs = []
        wave = int(st.get('wave') or 0)
        if r['new']:
            r['new'] = False
            if not r['ids']:
                kinds = KB.PR_WAVES[wave] if wave < len(KB.PR_WAVES) else KB.PR_BOSS
                cx, cy = WINGS[wave] if wave < len(KB.PR_WAVES) else BOSS_AT
                for tip, cnt in kinds.items():
                    for _ in range(cnt):
                        a, d = random.uniform(0, 2 * math.pi), random.uniform(200, 1400)
                        self.spawn(w, r, tag, tip, w.map_w * cx + math.cos(a) * d, w.map_h * cy + math.sin(a) * d)
            if wave < len(KB.PR_WAVES):
                msgs.append(self.say(TX.CLAN_PR_WAVE, n=wave + 1, total=len(KB.PR_WAVES), count=len(r['ids'])))
            else:
                msgs.append(self.say(TX.CLAN_PR_BOSS, count=len(r['ids'])))
            return msgs
        self.gone(w, r)
        if r['ids']:
            return msgs
        RUNS.pop((k['id'], 'pirate'), None)                         # the wave is destroyed
        if wave < len(KB.PR_WAVES):
            with KL.LOCK:
                st['wave'] = wave + 1
            self.saved(k)
            return msgs                                             # the next wave at the next tick (a new tag)
        self.finish(k, 'pirate', st, True)
        name = TX.say(TX.CLAN_EVENT_NAME['pirate'], self.lang())
        self.news(k, TX.say(TX.CLAN_EVENT_DONE, self.lang(), name=name))
        return msgs + [self.say(TX.CLAN_EVENT_DONE, name=name)] + self.pending_reward(k)

    def present(self, w, k, st):
        """The pilot is on the Pirate Raid's map while it runs: one of those its reward goes to."""
        if int(w.map_id) != map_id(KB.EVENTS['pirate']['map']):
            return
        me = self.p.d['pilot'].get('userName', '')
        if me and me not in (st.get('present') or []):
            with KL.LOCK:
                st.setdefault('present', []).append(me)
            self.saved(k)

    def saved(self, k):
        """The run's progress written: the clan file, and the pilot's copy of the clan (without a clan file, single player with no bot
        pack, the copy is the record the next start reads: clan.bind)."""
        with KL.LOCK:
            KB._mirror(k, self.p)
        KL.save()

    def pending_reward(self, k):
        """A completed clan event's reward for this pilot, once per run (at once, or at the next login). Round 2 (2026-12-19, "награда
        всем участникам клана, не только тем кто участвовал"): a portal run's 'present' is every member of the clan when it was
        completed (clan_portal.members_of), for Demaner Escort too; a shared-map raid's is who was on 5-3."""
        me = self.p.d['pilot'].get('userName', '')
        if not me:
            return []
        msgs = []
        for key in ('pirate', 'demaner'):
            st = (k.get('clan_events') or {}).get(key) or {}
            run = st.get('run')
            if not run or st.get('active') or not st.get('ok') or me.lower() not in {str(x).lower() for x in (st.get('present') or [])}:
                continue
            paid = self.p.d.setdefault('clan_event_paid', [])
            if run in paid:
                continue
            paid.append(run)
            del paid[:-20]
            self.p.dirty = True
            msgs += self.grant(key)
        return msgs

    def grant(self, key='pirate'):
        """The event's reward rows (clan_bonus.reward_rows: clan_rewards.py, the World Editor), each by its chance: EP / honor / credits /
        uridium through the profile, euro as the jackpot, items through the shop's reward path, 'ship_random' = a Pirate Raid ship the
        pilot does not own yet."""
        cur = {'currency_experience': 'ep', 'currency_honour': 'honor', 'currency_credits': 'credits', 'currency_uridium': 'uridium'}
        gain = {'ep': 0, 'honor': 0, 'credits': 0, 'uridium': 0}
        msgs, got = [], []
        for r in KB.reward_rows(key):
            loot, n = str(r.get('id') or ''), int(r.get('amount') or 0)
            if not loot or n <= 0 or random.random() >= float(r.get('chance', 1.0)):
                continue
            if loot in cur:
                gain[cur[loot]] += n
                continue
            if loot == 'currency_euro':                  # whole euros -> the bonus-box euro (shop JACKPOT_LOOT counts cents)
                loot, n = 'currency_jackpot', n * 100
            elif loot == 'ship_random':
                loot, n = KB.pick_ship(self.p), 1
                if not loot:
                    continue
            msgs += self.shop.reward(loot, n) or []
            got.append((loot, n))
        tot = self.p.gain(reason='clan_event', **gain)
        w = self.world
        msgs = (w.reward_msgs(tot, **gain) if w is not None else []) + msgs
        msgs += self.shop.money_msgs() if hasattr(self.shop, 'money_msgs') else []
        self.log('   clan event reward (%s): %s + %s' % (KB.INSTANCE_NAME.get(key, key), gain, got))
        return msgs
