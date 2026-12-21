"""Dispatch (roadmap stage 5): retriever dispatch (Retriever) and gate dispatch (Gate). Data in data/dispatch.json: retrievers from the
client's code (tools/il2cpp/client_data.py), reward lists, slot prices and rules from the wiki; the amounts are an adaptation.

Flow (the recording has the list request and the "not enough resources" reply; the rest from the client's commands and enums):
  on login                         DispatchSlotInfoCommand {currentMaxSlotCount, availableSlotCount}
  DispatchGetRetrieverListRequest  {statusType}: 0 sendable (retriever definitions), 1 in progress (seconds left; 0 = collectable)
                                   -> DispatchGetRetrieverListCommand + DispatchActiveEventCommand (1 Dispatch Day: Monday, Friday;
                                   2 Galaxy Gate Day: Sunday GG Double Rewards, recording 2026-10-25)
  DispatchSendRetrieverRequest     {dispatchId}: free slot and fee -> DispatchMessageCommand SUCCESS_SEND_RETRIEVER; if there is no money
                                   DispatchLootMessageCommand NO_RESOURCE {loots: the missing items} (the recorded reply); if there is no slot ERROR_NO_SLOT
  DispatchCollectRetrieverRequest  {slotId}: if time is up, random rewards -> DispatchLootMessageCommand COLLECTED
  DispatchInstantCompleteRequest   {slotId}: Prime Coupon (the retriever's instant-finish fee) -> collectable at once
  DispatchBuySlotRequest           next slot (3rd 50,000 U, 4th-5th 100,000 U) -> SUCCESS_ADD_SLOT
  DispatchGetRewardPackageRequest  {dispatchId}: possible rewards (DispatchRewardModule lootId/amount/probability)
  DispatchGetGateListRequest       gates: a gate that is built and at wave 1 can be sent (1 GGEU), in progress, collectable
  DispatchSendGateRequest / DispatchCollectGateRewardRequest: gate dispatch, the gate's completion rewards when done
In the profile: dispatch {slot, sent: {slot: {id, end_time}}, kapilar: {gate: end_time}}.
"""
import json, os, random, time

import inventory as INV
import settings as SET
import galaxy_gates as GALAXY

HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, 'data', 'dispatch.json'), encoding='utf8'))
R = D['collectors']
# Dispatch's own gate ids (the client's DispatchGateDefinition table, keys of _defaultList: same as its machine code). They differ from
# the Galaxy Gate ids from Delta on (Delta 5, Epsilon 8, Zeta 9, Kappa 10, Lambda 11); with GALAXY's uid the client threw KeyNotFound
# on the Dispatch gate tab (4 is not in its table; deep UI scan 2026-11-05).
DISPATCH_ID = {'alpha': 1, 'beta': 2, 'gamma': 3, 'delta': 5, 'epsilon': 8, 'zeta': 9, 'kappa': 10, 'lambda': 11, 'kronos': 12, 'streuner': 19}
BY_DISPATCH_ID = {v: k for k, v in DISPATCH_ID.items()}
AVAILABLE, IN_PROGRESS, READY = 0, 1, 2                    # StatusType (client)
NO_RESOURCE, COLLECTED = 0, 1                             # DispatchLootMessageCommand.MessageType
(SUCCESS_SEND_RETRIEVER, SUCCESS_SEND_GATE, SUCCESS_ADD_SLOT, ERROR_NO_GATE, ERROR_NO_SLOT, ERROR_NO_RESOURCE, ERROR_NOT_READY,
 ERROR_COLLECT, ERROR_SEND_RETRIEVER, ERROR_SEND_GATE, ERROR_INCOMPLETE_GATE, ERROR_MAX_SLOT) = range(12)   # DispatchMessageCommand
EVENT_NONE, DISPATCH_DAY, GALAXY_GATE_DAY = 0, 1, 2          # DispatchActiveEventCommand.activeEvent (istemci enum'u)


def mod(name, **f):
    f['_'] = name
    return f


def loot(l, n):
    return mod('LootModule', lootId=l, amount=int(n), modifier='')


def dispatch_day(now=None):
    import event_calendar as CAL                       # event_calendar.py: dispatch_day (Monday and Friday)
    return CAL.is_active('dispatch_day', now)


def gate_day(now=None):
    import event_calendar as CAL                       # event_calendar.py: gg_double_reward (Sunday GG Double Rewards)
    return CAL.is_active('gg_double_reward', now)


def event_ranges(code, now=None):
    """Items that ongoing events add to this retriever (or to the 'gate' dispatch): {lootId: [min, max]} (event_rewards)."""
    import event_calendar as CAL
    return {l: rngs[code] for ev, items in D['event_rewards'].items() if CAL.is_active(ev, now)
            for l, rngs in items.items() if code in rngs}


def chance_class(p):
    """A chance 0..1 -> the client's class 1..5 (dispatch_tooltip_description_dropChance-N: very low ... very high); web.chance_class."""
    return 5 if p >= 1 else 4 if p >= 0.5 else 3 if p >= 0.2 else 2 if p >= 0.05 else 1


def range_amount(lo, hi):
    """The chance popup's amount of an item with a range (the plugin's DispatchChances.cs writes "lo - hi"): -(lo << 16 | hi); one number
    when lo == hi or a bound does not fit 15 bits (then the minimum)."""
    if lo == hi or not (0 < lo < 32768 and 0 < hi < 32768):
        return lo
    return -((lo << 16) | hi)


def event_loot(code, now=None):
    return {l: random.randint(*lohi) for l, lohi in event_ranges(code, now).items()}


class Dispatch:
    def __init__(self, profile, gates=None, log=print):
        self.p, self.k, self.log = profile, gates, log
        self.m = None                    # shop (reward and inventory update; binds the session)

    @property
    def st(self):
        d = self.p.d.setdefault('dispatch', {})
        d.setdefault('slot', D['slots']['start'])
        d.setdefault('sent', {})
        d.setdefault('gates', {})
        return d

    def free_slot(self):
        return next((s for s in range(1, self.st['slot'] + 1) if str(s) not in self.st['sent']), None)

    def slot_info(self):
        busy = len(self.st['sent'])
        return ('DispatchSlotInfoCommand', dict(currentMaxSlotCount=self.st['slot'], availableSlotCount=self.st['slot'] - busy))

    def event(self, now=None):
        return ('DispatchActiveEventCommand', {'activeEvent': DISPATCH_DAY if dispatch_day(now) else GALAXY_GATE_DAY if gate_day(now) else EVENT_NONE})

    def login_msgs(self):
        return [self.slot_info()]

    # ------------------------------------------------------------ retrievers
    def retriever_list(self, status, now=None):
        now = now or time.time()
        if status == AVAILABLE:
            lst = [mod('DispatchModule', duration=SET.duration(r['duration_sec'], 'dispatch'), id=int(i), slotId=0) for i, r in sorted(R.items(), key=lambda x: int(x[0]))]
        else:
            lst = [mod('DispatchModule', duration=max(0, int(g['end_time'] - now)), id=g['id'], slotId=int(s))
                   for s, g in sorted(self.st['sent'].items())]
        return [('DispatchGetRetrieverListCommand', dict(statusType=status, retrieverList=lst)), self.event(now)]

    def send(self, f):
        rid = str(f.get('dispatchId'))
        r = R.get(rid)
        if not r:
            return [('DispatchMessageCommand', {'messageType': ERROR_SEND_RETRIEVER})]
        slot = self.free_slot()
        if not slot:
            return [('DispatchMessageCommand', {'messageType': ERROR_NO_SLOT})]
        miss = INV.missing(self.p, r['fee'])
        if miss:
            self.log('   Dispatch: not enough for %s %s' % (r['code'], miss))
            return [('DispatchLootMessageCommand', dict(messageType=NO_RESOURCE, loots=[loot(l, n) for l, n in miss.items()]))]
        removed = INV.spend(self.p, r['fee'], reason='buy_SPECIAL', detail=r['code'])
        with self.p.lock:
            self.st['sent'][str(slot)] = dict(id=int(rid), end_time=time.time() + SET.duration(r['duration_sec'], 'dispatch'))
            self.p.dirty = True
        self.p.ach('dispatch_send', code=r['code'])
        self.log('   Dispatch: %s sent (slot %d, %d s)' % (r['code'], slot, r['duration_sec']))
        # the list is not sent: on every DispatchGetRetrieverListCommand (whatever its state) the client draws the ongoing dispatches from its own
        # cache onto the open tab (DispatchGetRetrieverListUpdateEvent -> CreateUIDispatchProgressItem; only statusType 1 refreshes the
        # cache). The in-progress list was drawn into Available (H34), and the Available list drew the old cache: the latest dispatch was not
        # visible, the tab was not selected (user 2026-10-18). When the IN PROGRESS tab opens the client asks for the list.
        return (INV.update_msgs(self.m, self.p, list(r['fee']), removed)
                + [('DispatchMessageCommand', {'messageType': SUCCESS_SEND_RETRIEVER}), self.slot_info()])

    @staticmethod
    def fixed(r):
        """The series' items on each run: the tier table (fixed_tier; forum 160334) or the old fixed x linear tier."""
        tab = D.get('fixed_tier', {}).get(r['series'])
        if tab:
            return {l: v[r['tier'] - 1] for l, v in tab.items() if v[r['tier'] - 1]}
        f_ = 1 + D['tier_increase'] * (r['tier'] - 1)
        return {l: max(1, int(round(n * f_))) for l, n in D['fixed'][r['series']].items()}

    @staticmethod
    def amount(x, r):
        """A random item's amount at the tier: item x tier table (tier_count), otherwise a single 1 or base x linear tier."""
        tab = D.get('tier_count', {}).get(x)
        if tab and r['tier'] > 1:                  # tier 1 is the base amounts in the real recording (R-01: Mucosum 8, fuel 1,000)
            return tab[r['tier'] - 1]
        return 1 if x in D['single'] else max(1, int(round(D['base_count'][x] * (1 + D['tier_increase'] * (r['tier'] - 1)))))

    def rewards(self, rid, now=None):
        """The rewards of one run (recording: fixed items + 4 different random items): the series' fixed items (Solidus, EXP), reward_count different
        items from the list (rare ones with low weight); the amount grows with the tier, Dispatch Day x1.5; the ongoing event's item is added."""
        r = R[str(rid)]
        f = D['dispatch_day_multiplier'] if dispatch_day(now) else 1
        out = {l: max(1, int(round(n * f))) for l, n in Dispatch.fixed(r).items()}
        pool = [x for x in D['rewards'][r['code']] if x not in out]
        extra = sum(1 for l in out if l not in ('currency_experience', 'resource_collectable_solidus'))   # A-01/02 LCB-10, PLT-2026 …
        for _ in range(min(D['reward_count'] - extra, len(pool))):
            weights = [D['sparse'].get(x, 1.0) for x in pool]
            pick = random.choices(pool, weights)[0]
            pool.remove(pick)
            out[pick] = max(1, int(round(Dispatch.amount(pick, r) * f)))
        out.update(event_loot(r['code'], now))
        return out

    def grant(self, items):
        msgs = []
        for l, n in items.items():
            if self.m:
                msgs += self.m.prize(l, n)               # the panel's reward multipliers
            else:
                self.p.add_resource(l, n)
        return msgs

    def collect(self, f, now=None):
        slot = str(f.get('slotId'))
        g = self.st['sent'].get(slot)
        now = now or time.time()
        if not g:
            return [('DispatchMessageCommand', {'messageType': ERROR_COLLECT})]
        if now < g['end_time']:
            return [('DispatchMessageCommand', {'messageType': ERROR_NOT_READY})]
        items = self.rewards(g['id'], now)
        with self.p.lock:
            del self.st['sent'][slot]
            self.p.dirty = True
        self.p.ach('dispatch_collect', code=R[str(g['id'])]['code'])
        self.p.ach('dispatch', incident='DISPATCH_RETRIEVER')            # achievement: "N Retriever Dispatch"
        self.log('   Dispatch: %s collected %s' % (R[str(g['id'])]['code'], items))
        return (self.grant(items) + [('DispatchLootMessageCommand', dict(messageType=COLLECTED, loots=[loot(l, n) for l, n in items.items()])),
                                     self.slot_info()] + self.retriever_list(IN_PROGRESS)[:1])

    def instant(self, f):
        slot = str(f.get('slotId'))
        g = self.st['sent'].get(slot)
        if not g:
            return [('DispatchMessageCommand', {'messageType': ERROR_COLLECT})]
        if time.time() >= g['end_time']:                 # already finished: nothing to pay for (the coupon used to be taken again)
            return self.retriever_list(IN_PROGRESS)[:1]
        cost = R[str(g['id'])]['instant']
        miss = INV.missing(self.p, cost)
        if miss:
            return [('DispatchLootMessageCommand', dict(messageType=NO_RESOURCE, loots=[loot(l, n) for l, n in miss.items()]))]
        INV.spend(self.p, cost)
        with self.p.lock:
            g['end_time'] = time.time()
            self.p.dirty = True
        return INV.update_msgs(self.m, self.p, list(cost)) + self.retriever_list(IN_PROGRESS)[:1]

    def buy_slot(self, f=None):
        nxt = self.st['slot'] + 1
        if nxt > D['slots']['maximum']:
            return [('DispatchMessageCommand', {'messageType': ERROR_MAX_SLOT})]
        cost = D['slots']['prices'].get(str(nxt), {})
        miss = INV.missing(self.p, cost)
        if miss:
            return [('DispatchLootMessageCommand', dict(messageType=NO_RESOURCE, loots=[loot(l, n) for l, n in miss.items()]))]
        INV.spend(self.p, cost, reason='buy_SPECIAL', detail='dispatch_slot')
        with self.p.lock:
            self.st['slot'] = nxt
            self.p.dirty = True
        self.log('   Dispatch: slot %d opened' % nxt)
        return INV.update_msgs(self.m, self.p, list(cost)) + [('DispatchMessageCommand', {'messageType': SUCCESS_ADD_SLOT}), self.slot_info()]

    # The "Chance" popup of a retriever (2026-12-20, player screenshot 52: the title was the raw key "dispatch_retriever_r06", the Amount
    # column white squares and gold coins, the Chance column empty but for one "Большая"). How the 1.1.121 client fills a row
    # (UIChanceItemSystem.Initialization, disassembled): the AMOUNT is a picture number, sprite "dispatch_amount_{amount}_30x30" of the
    # Dispatch atlas (only a few exist: 1 = the gold coin, anything else = a white square), the CHANCE is a class 1..5, its word the client's
    # text "dispatch_tooltip_description_dropChance-{chance}" (Very low / Low / Moderate / High / Very high; ru "Очень небольшая" ...
    # "Очень большая"); we sent percents, so only a row that happened to get 1..5 had a word. The title is the command's name as it is
    # (UIDispatchChanceSystem.CreateChanceItem sets the text, no lookup; the client has no name text for retrievers at all).
    # Now: chance = the class of the real chance that the item comes with one run (the same thresholds as the Gate window's guide,
    # web.chance_class), the amount = the real amount one run gives (tier table, Dispatch Day x1.5, the panel's reward multiplier) which the
    # plugin (DispatchChances.cs) writes as a number over the picture; an event item's range min..max is sent as -(min << 16 | max)
    # (the plugin writes "min - max"); the name in the player's language ("Добытчик R-06").
    def reward_package(self, f, now=None):
        r = R.get(str(f.get('dispatchId')))
        if not r:
            return []
        import texts as TX
        mult = D['dispatch_day_multiplier'] if dispatch_day(now) else 1
        fixed = Dispatch.fixed(r)
        chance = Dispatch.chances(str(f.get('dispatchId')))
        lst = [mod('DispatchRewardModule', lootId=l, amount=self.shown(l, n * mult), chance=5) for l, n in fixed.items()]
        lst += [mod('DispatchRewardModule', lootId=x, amount=self.shown(x, Dispatch.amount(x, r) * mult), chance=chance_class(p))
                for x, p in sorted(chance.items(), key=lambda kv: -kv[1])]
        lst += [mod('DispatchRewardModule', lootId=l, amount=range_amount(self.shown(l, lohi[0]), self.shown(l, lohi[1])), chance=5)
                for l, lohi in event_ranges(r['code'], now).items()]
        name = TX.say(TX.DISPATCH_RETRIEVER, getattr(self.m, 'lang', None), code=r['code'])
        return [('DispatchGetRewardPackageCommand', dict(name=name, rewards=lst))]

    def shown(self, loot, n):
        """The amount the player gets of n (shop.prize's panel multipliers, without its random rounding of the fraction)."""
        import shop as SHOP
        n = max(1, int(round(n)))
        key = SHOP.PRIZE_CURRENCY.get(loot)
        if not key and loot.startswith(('ammunition_', 'resource_', 'tech_')) and loot not in SHOP.PASS_ITEMS:
            key = 'mode_reward'
        return max(1, int(round(n * SET.multiplier(key, 'mod')))) if key else n

    _chances = {}

    @staticmethod
    def chances(rid):
        """{lootId: the chance that one run brings it} for the retriever's random items: rewards() draws (reward_count - its extra fixed
        items) different items by weight (sparse) without putting them back; worked out exactly over every draw order (cached)."""
        got = Dispatch._chances.get(rid)
        if got is not None:
            return got
        r = R[rid]
        out = Dispatch.fixed(r)
        pool = [x for x in D['rewards'][r['code']] if x not in out]
        extra = sum(1 for l in out if l not in ('currency_experience', 'resource_collectable_solidus'))
        picks = min(D['reward_count'] - extra, len(pool))
        w = [D['sparse'].get(x, 1.0) for x in pool]
        p = [0.0] * len(pool)

        def walk(left, rest, total, prob):
            if not left:
                return
            for i in rest:
                q = prob * w[i] / total
                p[i] += q
                walk(left - 1, [j for j in rest if j != i], total - w[i], q)
        walk(picks, list(range(len(pool))), sum(w), 1.0)
        got = Dispatch._chances[rid] = {x: p[i] for i, x in enumerate(pool)}
        return got

    # ------------------------------------------------------------ gates
    def gate_keys(self):
        return [k for k in GALAXY.GATES if k in DISPATCH_ID]        # a group gate (Hades) is not sent (wiki); Dispatch has no row for it

    def gate_list(self, now=None):
        now = now or time.time()
        out = []
        for key in self.gate_keys():
            if key in self.st['gates']:
                left = self.st['gates'][key] - now
                out.append(mod('DispatchGateModule', gateId=DISPATCH_ID[key], status=IN_PROGRESS if left > 0 else READY, timeLeft=max(0, int(left))))
            else:
                # Every gate is in the list; dispatching rejects a gate that is not built or has never been completed (the client's texts
                # dispatch_error-no-gate "Please prepare a Gate manually ...", dispatch_error-incomplete-gate "... complete the Gate manually
                # at least once ..."). Listing only suitable gates left the tab empty (player report 2026-10-28, img3)
                out.append(mod('DispatchGateModule', gateId=DISPATCH_ID[key], status=AVAILABLE,
                               timeLeft=SET.duration(D['gate']['duration_sec'], 'dispatch')))      # the "Time required" column while sendable (live test H35)
        return [('DispatchGetGateListCommand', {'gateList': out})]

    def send_gate(self, f):
        key = BY_DISPATCH_ID.get(f.get('gateId'))
        if not key or key not in self.gate_keys() or key in self.st['gates']:
            return [('DispatchMessageCommand', {'messageType': ERROR_NO_GATE})]
        if not self.k.built(key) or self.k.gate(key)['wave'] != 0:          # built and at wave 1 (forum 160334)
            return [('DispatchMessageCommand', {'messageType': ERROR_NO_GATE})]
        if not self.k.gate(key).get('done', 0):                                 # completed manually at least once
            return [('DispatchMessageCommand', {'messageType': ERROR_INCOMPLETE_GATE})]
        cost = {D['gate']['ggeu']: 1}
        miss = INV.missing(self.p, cost)
        if miss:
            return [('DispatchLootMessageCommand', dict(messageType=NO_RESOURCE, loots=[loot(l, n) for l, n in miss.items()]))]
        INV.spend(self.p, cost)
        g = GALAXY.GATES[key]
        with self.p.lock:
            self.st['gates'][key] = time.time() + SET.duration(D['gate']['duration_sec'], 'dispatch')
            # the gate goes with the dispatch: its parts are used up now, the parts gathered meanwhile build the next one. The built gate used to
            # stay (ready to be prepared and played by hand while out) and every part spun during the dispatch was a duplicate, then wiped at the
            # collection (player report 2026-11-02, "fix Galaxy Gates Dispatch")
            self.k.d['gates'][key] = dict(GALAXY.fresh(g, self.k.gate(key)), dispatched=True)
            self.p.dirty = True
        w = self.k.world()
        if w:
            w.remove_gate(GALAXY.PORTAL_BASE + g['uid'])        # a prepared gate's X-1 portal led into an empty gate
        self.log('   Dispatch: gate %s sent' % g['name'])
        return INV.update_msgs(self.m, self.p, list(cost)) + [('DispatchMessageCommand', {'messageType': SUCCESS_SEND_GATE})] + self.gate_list()

    def collect_gate(self, f, now=None):
        key = BY_DISPATCH_ID.get(f.get('gateId'))
        now = now or time.time()
        if not key or key not in self.st['gates']:
            return [('DispatchMessageCommand', {'messageType': ERROR_COLLECT})]
        if now < self.st['gates'][key]:
            return [('DispatchMessageCommand', {'messageType': ERROR_NOT_READY})]
        with self.p.lock:
            del self.st['gates'][key]
            self.p.dirty = True
        self.p.ach('dispatch', incident='DISPATCH_GATE')                 # achievement: "N Gate Dispatch"
        msgs = self.k.dispatch_complete(key, D['dispatch_day_multiplier'] if dispatch_day(now) else 1)     # Dispatch Day applies to the gate too
        extra = event_loot('gate', now)                              # Chaos Omen / Protegit: Chaos Fragment from gate dispatch
        if extra:
            msgs[-1][1]['loots'] += [loot(l, n) for l, n in extra.items()]       # last message DispatchLootMessageCommand
            msgs = self.grant(extra) + msgs
        return msgs + self.gate_list()

    def handle(self, name, f):
        fn = {'DispatchGetRetrieverListRequest': lambda f: self.retriever_list(f.get('statusType', 0)),
              'DispatchSendRetrieverRequest': self.send, 'DispatchCollectRetrieverRequest': self.collect,
              'DispatchInstantCompleteRequest': self.instant, 'DispatchBuySlotRequest': self.buy_slot,
              'DispatchGetRewardPackageRequest': self.reward_package, 'DispatchGetGateListRequest': lambda f: self.gate_list(),
              'DispatchSendGateRequest': self.send_gate, 'DispatchCollectGateRewardRequest': self.collect_gate}.get(name)
        return fn(f) if fn else None
