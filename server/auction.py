"""Local auction (roadmap stage 10; the client's Auction* messages and UIAuction window).

Lots come from the list in the save (data/social.json, tools/social.py): hourly, daily and weekly; bids in credits, instant buy
in uridium. Period end: the panel's Game Settings > Auction (settings.py auction_hour_end / auction_day_end / auction_week_end, minutes
after the start of the UTC hour, day and week; user request 2026-12-15); their defaults are the game's values, minute 30 of every hour,
22:30 UTC and Sunday 22:30 UTC (data/social.json end_time is only their reference and is no longer read). A change applies at once:
every running bid moves to the end of its period under the new times (move_bids, reschedule) and nothing is refunded or lost.
  AuctionListRequest          -> AuctionListCommand {hour/day/weekSubSec, auctionList, myBidList, historyList}
  AuctionBidRequest {lootId, type, price}  -> AuctionBidCommand {success, myBid, curBid, stack} + list + currency
      at least 10,000 credits, higher than the top bid and at least 10,000 more than the previous bid ("auction_bid_minBid_not_reached");
      credits are deducted when bidding (the difference from the previous bid), if credits are short "auction_bid_credits_to_little" (save: enumBaseKey 93)
  AuctionQuickBuyRequest {lootId, type}    -> immediately with uridium (a lot with no instant buy: "auction_buy_instant_invalid")
  Get/UpdateNamFIagRequest                 -> whether confirmation mails are on (client: "Enable confirmation messages")
When a period ends and the top bid is the player's, the item is given (the shop's reward path), written to history and, if confirmation
mail is on, mailed (auction message, msgType 2 "Item purchased").
Virtual rivals are optional (the panel's Auction setting, settings.py auction_rivals; off by default: only the player places bids).
The levels are in data/social.json rivals. In every period of every lot there is a rival with some probability: its budget, its bid steps
within the period and its name are seeded by lot, period and level (recomputed, not stored).
  Timid, Moderate ('outbids' false): place a few small bids; they freeze once the player bids and never outbid the player -> the lot goes to the player.
  Competitive, Aggressive: when the player outbids them they answer after a reaction time (the player's bid + increase, up to the budget; not
  later than the last 5 seconds of the period). A bid over the budget wins. Half the credits of the outbid player come back at once (outbid_back;
  the other half is lost, user request 2026-11-14), the bid record is dropped
  (they bid again with the full amount; official forum 127234) and, if confirmation mail is on, an "outbid" mail.
When bot players arrive (stage 11), rival() will return their bids.
The panel's Auction page (panel_channel.py; user request 2026-10-28): the rules are in the profile and work in the session's tick even when the panel
is closed (Social.tick -> settle + auto):
  auto {"type|lot": {maximum, reported}}  when outbid (or when there is no bid at all) places the lowest valid bid (top + increase,
      at least min_bid); if it would exceed the maximum, an "auto_limit" event once; the rule stays after the period ends (applies again every period).
  alarms {"type|lot": {when_outbid, min, last}}  when the bid is outbid, and min minutes before the period ends: an on-screen message in the game.
  events [{no, time, tip, type, loot, ...}]  outbid, ending, won, lost, auto_bid, auto_limit (last EVENT_LIMIT; the panel
      shows new events as notifications).
On a multiplayer server the lots are the same for everyone: the other players' bids compete too (highest bid; on a tie, whoever bid first), and the
winner of the period is decided once, in the session that computes it first (RESULT): before, every player could win the same lot with their own bid.
"""
import calendar, os, random, threading, time
import game_data as DATA
from bot import glyphs as GL                    # names as the client draws them (2026-12-13)

import settings as SET

HERE = os.path.dirname(os.path.abspath(__file__))
D = DATA.load('social.json')['auction']


def outbid_back(bid):
    """The credits that come back from an outbid bid (social.json outbid_refund: half; the rest is lost, user request 2026-11-14)."""
    return int(int(bid) * float(D.get('outbid_refund', 0.5)))
LOTS = {(l[2], l[0]): {'loot': l[0], 'group': l[1], 'type': l[2], 'count': l[3], 'instant': l[4], 'price': l[5]} for l in D['lots']}


def refresh():
    """The world's auction changed (game.watch_world): lots are renewed in place. A bid on a removed lot is refunded
    at the end of the period (settle: if there is no lot, the credits go back)."""
    new_ = DATA.load('social.json')['auction']['lots']
    with LOCK:
        LOTS.clear()
        LOTS.update({(l[2], l[0]): {'loot': l[0], 'group': l[1], 'type': l[2], 'count': l[3], 'instant': l[4], 'price': l[5]} for l in new_})
REQUESTS = {'AuctionListRequest', 'AuctionBidRequest', 'AuctionQuickBuyRequest', 'GetNamFIagRequest', 'UpdateNamFIagRequest',
            'AuctionTestRequest'}
END_KEY = {'hour': 'auction_hour_end', 'day': 'auction_day_end', 'week': 'auction_week_end'}   # settings.py, minutes
WEEK_START = 4 * 86400            # 1970-01-05 00:00 UTC, a Monday: the weekly end counts from Monday 00:00 UTC


def mod(_cls, **f):
    f['_'] = _cls
    return f


# the groups the client knows (its auction_filter_<group> texts: the window's "Type" column; user report 2026-12-15: the column was empty
# for the Dark Age world's 'other', 'equipment' and 'drone' lots)
CLIENT_GROUPS = ('battery', 'booster', 'extra', 'generator', 'module', 'rocket', 'ship', 'shipdesign', 'special', 'weapon')
_GROUP_PREFIX = (('ammunition_laser_', 'battery'), ('ammunition_rocket', 'rocket'), ('ammunition_mine_', 'rocket'),
                 ('equipment_extra_', 'extra'), ('equipment_generator_', 'generator'), ('equipment_weapon_', 'weapon'),
                 ('module_', 'module'), ('equipment_shipupgrade_', 'module'), ('booster_', 'booster'))


def client_group(loot, group):
    """The lot's group as the client shows it: its own if the client knows it (CLIENT_GROUPS), else by the item's id ('special' for
    anything else). Only for what is sent (Auction.data, list_cmd's history): the lots, records and bots keep their groups. The World
    Editor stores new lots with the same mapping (world_editor.js weAuction groupOf)."""
    if group in CLIENT_GROUPS:
        return group
    loot = str(loot or '')
    for prefix, g in _GROUP_PREFIX:
        if loot.startswith(prefix):
            return g
    if loot.startswith('ship_'):
        return 'shipdesign' if '_design_' in loot else 'ship'
    return 'special'


def schedule():
    """The panel's end times (settings.py auction_hour_end / auction_day_end / auction_week_end, minutes) -> (hour, day, week)."""
    return tuple(int(SET.get(END_KEY[k])) for k in ('hour', 'day', 'week'))


def period_end(kind, now):
    """End moment of the period (UTC seconds): the first moment after now that is the panel's end time (minutes after the start of the
    UTC hour, day or week; game values minute 30, 22:30 UTC, Sunday 22:30 UTC)."""
    t = int(now)
    span = SPAN[kind]
    off = int(SET.get(END_KEY[kind])) * 60 % span
    return t - (t - (WEEK_START if kind == 'week' else 0) - off) % span + span


def move_bids(bids, now, ends=None):
    """Running bids (end_time after now) whose end is not their period's end under the current end times: the end times were changed
    in the panel while they ran (or while the game was closed) -> moved to the end of the running period; 'from' keeps the period's first
    end (the virtual rival's plan, rival()). A record is replaced whole, never a key added (other threads iterate and dump these dicts),
    and only while it is still the one read (a bid placed meanwhile stays). -> how many moved."""
    ends = ends or {k: period_end(k, now) for k in SPAN}
    n = 0
    for key, b in list(bids.items()):
        kind = key.split('|', 1)[0]
        e = ends.get(kind)
        if e is None or not b or b.get('end_time') is None or b['end_time'] <= now or b['end_time'] == e:
            continue
        if period_end(kind, b['end_time'] - 1) == b['end_time']:
            continue        # an end of the current times (a later period's bid, placed after this caller's 'now'): it stays
        moved = dict(b, end_time=e, **{'from': b.get('from', b['end_time'])})
        if bids.get(key) is not b:
            continue
        bids[key] = moved
        n += 1
    return n


_MOVED = {'sig': None}            # the end times every running bid on the server was last moved to (reschedule)


def reschedule(now):
    """Once after each change of the end times (and at the first call after the start): every running bid on the server, the players'
    and the bots', moves to the new end at the same moment (move_bids), so the bidders of a period stay in one period -> how many
    records moved. Never called while LOCK is held; no profile locks (move_bids replaces records whole)."""
    sig = schedule()
    if _MOVED['sig'] == sig:
        return 0
    import community as TP
    ends = {k: period_end(k, now) for k in SPAN}
    n = 0
    with LOCK:
        if _MOVED['sig'] == sig:
            return 0
        for uid, name, prof, rec in TP.auction_records():
            bs = (rec or {}).get('bids')
            if bs and move_bids(bs, now, ends):
                n += 1
                if prof is not None:
                    prof.dirty = True
        _MOVED['sig'] = sig
        _INDEX['t'] = -1e9
    return n


R = D['rivals']
SPAN = {'hour': 3600, 'day': 86400, 'week': 7 * 86400}
LAST_SEC = 5                      # the rival gives its answer at the latest this long before the period ends
LOCK = threading.Lock()
RESULT = {}                      # (type, lot, end) -> the highest player bid of the period (bid, time, name, id)
EVENT_LIMIT = 60
# the panel's Chronicle tab (user request 2026-12-19): every finished round the save saw, kept in the profile ('chronicle', newest
# first, at most CHRON_LIMIT). A round is written SWEEP_DELAY after its end, when the bots have settled theirs (bot/society.settle_bot: 120 s)
CHRON_LIMIT = int(D.get('chronicle_limit', 1000))
SWEEP_DELAY = 180
# on-screen message in the game (alarm and auto-bid limit): by the client's language (Turkish, other languages English)
SCREEN = {'outbid': ('Açık artırma: %s teklifin geçildi.', 'Auction: you were outbid on %s.'),
         'ending': ('Açık artırma: %s için %d dakika kaldı.', 'Auction: %d minutes left for %s.'),
         'auto_limit': ('Açık artırma: %s otomatik teklif sınırına ulaştı.', 'Auction: %s reached the auto-bid limit.')}


INDEX_SEC = 1.0          # how old the other players' bids may be for the list, the lead and the outbid checks (fresh: a winner, a bid's check)
_INDEX = {'t': -1e9, 'd': {}}


def bids(lot, end, skip=None, fresh=False):
    """Bids of the players on the server for this period of this lot -> [(bid, time, name, id)] (skip: except this profile). From an
    index of every running bid rebuilt at most every INDEX_SEC: each call built and scanned the whole directory, and the auction list
    asks it for every lot; with 3000 bots at level 16-18 (they bid once they are rich) the player's auto bids and list held the world loop
    for 3-5 s (live check 2026-11-23). fresh: a scan now, for what decides money (a period's winner, the check of a new bid)."""
    key = '%s|%s' % (lot['type'], lot['loot'])
    if fresh:
        return [r[:4] for r in lot_bids(key, end) if r[4] is not skip]      # (2026-12-13) this lot only, not the whole index
    now = time.monotonic()
    idx = _INDEX['d']
    if now - _INDEX['t'] >= INDEX_SEC:
        idx = bid_index()
        _INDEX.update(t=now, d=idx)
    return [r[:4] for r in idx.get((key, end), ()) if r[4] is not skip]


def lot_bids(key, end):
    """bid_index()[(key, end)] read for one lot: the same rows in the same order, without building the index of every bid on the server
    (2026-12-13: bid() built it for every auto bid of a burst; a fresh check of the lot it bids on is all it needs)."""
    import community as TP
    out = []
    if end is None:
        return out
    for uid, name, prof, rec in TP.auction_records():
        if rec:
            bs = rec.get('bids')
            if bs:
                b = bs.get(key)
                if b and b.get('end_time') == end:
                    out.append((int(b['bid']), int(b.get('time', 0)), name, uid, prof))
    return out


def bid_index():
    """Every running bid on the server in one pass -> {(lot key, end_time): [(bid, time, name, id, profile)]}: bids() for many lots
    at once (society.burn_outbid; bids() builds and scans the whole directory on every call). The same rows in the same order as
    through community.all_(), read from the records as they stand (community.auction_records, 2026-12-13): all_() rebuilt every bot
    profile (people()) in the world loop at each 5-s auction tick."""
    import community as TP
    out = {}
    for uid, name, prof, rec in TP.auction_records():
        for key, b in list(((rec or {}).get('bids') or {}).items()):
            if b and b.get('end_time') is not None:
                out.setdefault((key, b.get('end_time')), []).append((int(b['bid']), int(b.get('time', 0)), name, uid, prof))
    return out


def best(lst):
    return max(lst, key=lambda x: (x[0], -x[1]), default=None)


def rival_level():
    """Level of the virtual rivals; 0 while bots in the world take part in the auction: the bots place the bids, so the virtual rival does not clash
    with them (user request 2026-10-30)."""
    from bot import manager as MGR
    y = MGR.ACTIVE
    if y is not None and y.bots and y.permission('auction'):
        return 0
    return SET.get('auction_rivals')


def plan(lot, end, level):
    """The rival's plan for this period {'budget', 'steps' [(moment, bid)], 'name', 'id', 'seed', 'cfg'} or None (no rival)."""
    cfg = R['levels'].get(str(level))
    if not cfg:
        return None
    seed = '%s|%s|%d|%d' % (lot['type'], lot['loot'], end, level)
    r = random.Random(seed)
    if r.random() >= cfg['interest']:
        return None
    if lot['instant'] and lot['price']:
        budget = lot['price'] * r.uniform(*cfg['multiplier'])
    else:
        budget = r.uniform(*cfg['unpriced'])
    least, step = D['min_bid'], D['increase']
    budget = max(least + step, int(round(budget, -4)))
    final = max(least, min(int(round(budget * r.uniform(*cfg['last']), -4)), budget - step))   # its latest bid that has no answer
    span = SPAN[lot['type']]
    times = sorted(end - span + span * r.uniform(0, 0.95) for _ in range(r.randint(1, cfg['step'])))
    fracs = sorted(r.uniform(0.2, 1.0) for _ in times[:-1]) + [1.0]
    steps, last = [], 0
    for t, fr in zip(times, fracs):
        a = max(least, int(round(final * fr, -4)))
        if a > last:
            steps.append((t, a))
            last = a
    name = '%s%s' % (r.choice(R['names']), r.choice(R['attachments']))
    return {'budget': budget, 'steps': steps, 'name': name, 'id': 900000 + r.randrange(100000), 'seed': seed, 'cfg': cfg}


def rival(lot, end, now, bid=None, level=None):
    """The rival's bid at moment `now` -> (bid, name, id); (0, '', 0) if there is no rival. bid: the player's bid in this period
    {'bid', 'time'}: a Timid/Moderate rival freezes at that moment, a Competitive/Aggressive one answers after a reaction time."""
    level = rival_level() if level is None else level
    # a bid moved to a new end (move_bids): the rival keeps the plan it had for the period ('from', the period's first end)
    pl = plan(lot, (bid or {}).get('from', (bid or {}).get('end_time', end)), level) if level else None
    if not pl:
        return 0, '', 0
    at = lambda t: max([a for s, a in pl['steps'] if s <= t], default=0)
    v = at(now)
    if bid and bid.get('bid'):
        price, t0 = bid['bid'], bid.get('time', end - SPAN[lot['type']])
        if not pl['cfg'].get('outbids'):
            v = min(v, at(t0))                  # does not outbid the player: stays where it is under the player's bid
        elif price < pl['budget']:
            delay = SPAN[lot['type']] * random.Random('%s|%d' % (pl['seed'], int(t0))).uniform(*pl['cfg']['reaction'])
            if now >= min(t0 + delay, end - LAST_SEC):
                v = max(v, min(pl['budget'], price + D['increase']))
    return (v, pl['name'], pl['id']) if v else (0, '', 0)


def is_drone(loot):
    import shop as SHP
    return loot in SHP.DRONES


def stamp(t):
    return time.strftime('%Y-%m-%d %H:%M:%S', time.gmtime(t))


def round_end(h):
    """The end moment of a history/chronicle record (UTC seconds): its 'end', else its 'date' (the period's start) + the period."""
    if h.get('end'):
        return int(h['end'])
    try:
        return calendar.timegm(time.strptime(h['date'], '%Y-%m-%d %H:%M:%S')) + SPAN.get(h.get('type'), 0)
    except (KeyError, TypeError, ValueError):
        return 0


class Auction:
    def __init__(self, profile, log=print):
        self.p, self.log = profile, log
        self.m = None
        self.mailer = None
        self.sig = None                  # the end times (schedule()) at this session's last auto(): a change sends the client a new list
        with self.p.lock:
            d = self.p.d.setdefault('auction', {})
            d.setdefault('bids', {})
            d.setdefault('history', [])
            d.setdefault('confirm_mail', False)
            d.setdefault('auto', {})
            d.setdefault('alarms', {})
            d.setdefault('events', [])
            d.setdefault('chronicle', [])        # finished rounds for the panel's Chronicle tab (sweep)
            d.setdefault('outbid', {})           # "type|lot" -> the player's last bid outbid in a period (outbid), until its round is written
            d.setdefault('swept', {})            # period kind -> the end of the last period written into the chronicle

    @property
    def d(self):
        return self.p.d['auction']

    def bid_rec(self, lot, now):
        """The player's bid record in this period {'bid', 'end_time', 'time'(, 'from')} or None."""
        b = self.d['bids'].get('%s|%s' % (lot['type'], lot['loot']))
        # running = this period's: also a bid not yet moved to the panel's new end time (move_bids), so a bid placed in that moment
        # raises it instead of replacing it (end_time == period_end until 2026-12-15: the same under unchanged end times)
        return b if b and b['end_time'] > now else None

    def bid_of(self, lot, now):
        b = self.bid_rec(lot, now)
        return b['bid'] if b else 0

    def owned(self, lot):
        """A unique lot the player already owns (ship, ship design) or a drone with no room left: not listed in the auction
        (player report 2026-10-27: won ships and designs stayed in the list, and at max Iris, Iris too)."""
        m = self.m
        if not m:
            return False
        loot = lot['loot']
        return m.owned_unique(loot) or (is_drone(loot) and not m.drone_room(loot))

    def unit_price(self, lot):
        """Instant-buy price (uridium): for a drone, the shop price by which drone it would be (Iris rises from 15,000); for the rest, the lot's constant."""
        m = self.m
        if m and is_drone(lot['loot']):
            cur, price = m.drone_price(lot['loot'])
            if cur == 'uridium':
                return price
        return lot['price']

    def data(self, lot, now):
        b = self.bid_rec(lot, now)
        mine = b['bid'] if b else 0
        end = period_end(lot['type'], now)
        riv, rname, rid = rival(lot, end, now, b)
        o = best(bids(lot, end, self.p))                       # the highest bid of the other players
        if o and o[0] > riv and (o[0] > mine or (o[0] == mine and b and o[1] < b.get('time', 0))):
            riv, rname, rid = o[0], o[2], o[3]
        lead = mine and mine > riv
        pl = self.p.d['pilot']
        return mod('AuctionDataCommand', instantBuy=lot['instant'], price=self.unit_price(lot), highestBid=max(mine, riv),
                   highestBidderName=pl.get('userName', '') if lead else GL.shown(rname), id=lot['loot'], myBid=mine, type=lot['type'],
                   highestBidderId=self.p.user_id if lead else rid, group=client_group(lot['loot'], lot['group']), amount=lot['count'])

    def list_cmd(self, now=None):
        now = now or time.time()
        hist = [mod('AuctionHistoryCommand', group=client_group(h['loot'], h['group']), winnerId=h['who'], currendBid=h['bid'], auctionStartTime=h['date'],
                    lootId=h['loot'], type=h['type'], winnerName=GL.shown(h['name'])) for h in self.history(now)]
        return ('AuctionListCommand', {
            'weekSubSec': period_end('week', now) - int(now), 'hourSubSec': period_end('hour', now) - int(now),
            'daySubSec': period_end('day', now) - int(now), 'historyList': hist,
            'myBidList': [self.data(l, now) for l in LOTS.values() if self.bid_of(l, now)],
            'auctionList': [self.data(l, now) for l in LOTS.values() if not self.owned(l)]})

    def history(self, now):
        """What the player won and lost + what the other players and bots on the server won + (if rivals are on) the rival winners of the
        most recently ended periods (player report 2026-10-31: in history only the player's own bids showed)."""
        import community as TP
        out = list(self.d['history'])
        seen = {(h['type'], h['loot'], h['date']) for h in out}
        for uid, name, prof, rec in TP.auction_records():           # (2026-12-13) as bid_index: no people() rebuild per auto bid
            if prof is self.p:
                continue
            for h in (rec or {}).get('history') or ():
                if h.get('who') == uid and (h['type'], h['loot'], h['date']) not in seen:
                    seen.add((h['type'], h['loot'], h['date']))
                    out.append(h)
        level = rival_level()
        if level:
            for kind, span in SPAN.items():
                end = period_end(kind, now) - span
                for lot in LOTS.values():
                    if lot['type'] != kind or (kind, lot['loot'], stamp(end - span)) in seen:
                        continue
                    v, name, rid = rival(lot, end, end, None, level)
                    if v:
                        out.append({'group': lot['group'], 'who': rid, 'bid': v, 'date': stamp(end - span), 'loot': lot['loot'],
                                    'type': kind, 'name': name})
        out.sort(key=lambda h: h['date'], reverse=True)
        return out[:D['history_limit']]

    # -------------------------------------------------------- requests
    def handle(self, name, f, now=None):
        """Request -> replies. If the end of a period is caught by this request (the client asks for the list when its counter runs out; the session's tick runs every 5 s)
        the messages for the won item, currency and mail go before the reply (H176: they were dropped, the item only showed after logging in again)."""
        now = now or time.time()
        return self.settle(now) + self.answer(name, f, now)

    def answer(self, name, f, now):
        if name == 'AuctionListRequest':
            return [self.list_cmd(now), self.flag_cmd()]
        if name == 'GetNamFIagRequest':
            return [self.flag_cmd()]
        if name == 'UpdateNamFIagRequest':
            with self.p.lock:
                self.d['confirm_mail'] = bool(f.get('open'))
                self.p.dirty = True
            return [('UpdateNamFIagCommand', {'open': self.d['confirm_mail'], 'success': True})]
        if name == 'AuctionBidRequest':
            return self.bid(f, now)
        if name == 'AuctionQuickBuyRequest':
            return self.quick(f, now)
        if name == 'AuctionTestRequest':
            return [('AuctionTestCommand', {'args': []})]
        return []

    def flag_cmd(self):
        return ('GetNamFlagCommand', {'open': self.d['confirm_mail']})

    def bid(self, f, now, batch=None):
        """A bid (the client's AuctionBidRequest) -> replies. batch: a dict of auto()'s pass (2026-12-13): only this lot's standing bid
        is settled first (the tick's settle() just went over all of them), and the list, flag and money messages wait for the pass's
        end (auto() sends them once): an auto bid built the whole auction list each time, 130 times at a week's end."""
        from shop import stack_msg
        lot = LOTS.get((f.get('type'), f.get('lootId')))
        price = int(f.get('price') or 0)
        empty = mod('AuctionDataCommand', instantBuy=False, price=0, highestBid=0, highestBidderName='', id='', myBid=0, type='',
                    highestBidderId=0, group='', amount=0)
        # a standing bid that was outbid in the meantime is settled first (half back, outbid_back): bidding again does not reuse its full amount
        pre, back = self.outbid(now, only=('%s|%s' % (lot['type'], lot['loot'])) if lot and batch is not None else None)
        if batch is not None:
            batch['back'] = batch.get('back') or back
        elif back and self.m:
            pre += self.m.money_msgs()
        tail = (lambda: []) if batch is not None else (lambda: [self.list_cmd(now), self.flag_cmd()])
        fail = lambda key, **a: pre + [('AuctionBidCommand', {'success': False, 'myBid': empty, 'curBid': empty, 'stack': stack_msg(key, **a)})] + \
            tail()
        if not lot:
            return fail('auction_error_generic')
        if self.owned(lot) and not self.bid_rec(lot, now):
            return fail('drone_have_max' if is_drone(lot['loot']) else 'items_shop_error_ship_contains_ship')
        end = period_end(lot['type'], now)
        rec = self.bid_rec(lot, now)
        mine = rec['bid'] if rec else 0
        top = max([mine, rival(lot, end, now, rec)[0]] + [x[0] for x in bids(lot, end, self.p, fresh=True)])
        if price < D['min_bid'] or price <= top or (mine and price < mine + D['increase']):
            return fail('auction_bid_minBid_not_reached', _MINIMUM_BID_='{:,}'.format(D['increase']))
        import inventory as INV
        if INV.spend(self.p, {'currency_credits': price - mine}, 'buy_SPECIAL', lot['loot']) is None:
            return fail('auction_bid_credits_to_little')
        first = rec.get('from', rec['end_time']) if rec else None
        with self.p.lock:
            new_ = {'bid': price, 'end_time': end, 'time': int(now)}
            if first is not None and first != end:
                new_['from'] = first                     # a period moved to the panel's new end time: the virtual rival keeps its plan
            self.d['bids']['%s|%s' % (lot['type'], lot['loot'])] = new_
            if batch is None:
                _INDEX['t'] = -1e9                       # the bots see the new bid at once
            else:
                batch['placed'] = True                   # auto(): once at the pass's end
            self.p.dirty = True
        self.log('   auction bid: %s %s %d credits' % (lot['type'], lot['loot'], price))
        if batch is not None:
            return pre + [('AuctionBidCommand', {'success': True})]
        cur = self.data(lot, now)
        return pre + [('AuctionBidCommand', {'success': True, 'myBid': cur, 'curBid': cur, 'stack': stack_msg('auction_bid_saved')}),
                      self.list_cmd(now), self.flag_cmd()] + (self.m.money_msgs() if self.m else [])

    def quick(self, f, now):
        from shop import stack_msg
        lot = LOTS.get((f.get('type'), f.get('lootId')))
        if not lot or not lot['instant'] or not lot['price']:
            return [('AuctionQuickBuyCommand', {'success': False, 'stack': stack_msg('auction_buy_instant_invalid')})]
        if self.owned(lot):
            return [('AuctionQuickBuyCommand', {'success': False, 'stack': stack_msg(
                'drone_have_max' if is_drone(lot['loot']) else 'items_shop_error_ship_contains_ship')})]
        price = self.unit_price(lot)
        import inventory as INV
        if INV.spend(self.p, {'currency_uridium': price}, 'buy_SPECIAL', lot['loot']) is None:
            return [('AuctionQuickBuyCommand', {'success': False, 'stack': stack_msg('not_enough_uridium')})]
        self.log('   auction instant buy: %s x%d (%d U)' % (lot['loot'], lot['count'], price))
        old = self.bid_rec(lot, now)
        if old:                                                      # the player's own standing bid on this lot: dropped and refunded
            with self.p.lock:
                self.d['bids'].pop('%s|%s' % (lot['type'], lot['loot']), None)
                self.p.dirty = True
            self.p.gain(credits=old['bid'], reason='auction_bookMoneyBack', detail=lot['loot'])
        msgs = self.m.reward(lot['loot'], lot['count']) if self.m else []
        return [('AuctionQuickBuyCommand', {'success': True, 'stack': stack_msg('empty')}), self.list_cmd(now)] + \
            (self.m.money_msgs() if self.m else []) + msgs

    # -------------------------------------------------------- end of period
    # -------------------------------------------------------- panel: auto bid, alarm, events
    def top(self, lot, now):
        """The lot's highest bid in this period (the player's, the rival's, the other players') and whether the player is ahead."""
        rec = self.bid_rec(lot, now)
        mine = rec['bid'] if rec else 0
        others = [rival(lot, period_end(lot['type'], now), now, rec)[0]] + [x[0] for x in bids(lot, period_end(lot['type'], now), self.p)]
        return max([mine] + others), bool(mine) and mine > max(others)

    def next_bid(self, lot, now, top=None):
        """The lowest valid bid (the rules of bid()); top: the lot's top() already read."""
        rec = self.bid_rec(lot, now)
        mine = rec['bid'] if rec else 0
        top = self.top(lot, now)[0] if top is None else top
        return max(D['min_bid'], top + D['increase'], mine + D['increase'] if mine else 0)

    def event(self, tip, lot, screen=False, **extra):
        """Event record (panel notification) -> on-screen message in the game (screen: alarm or limit)."""
        with self.p.lock:
            no = (self.d['events'][0]['no'] if self.d['events'] else 0) + 1
            self.d['events'].insert(0, dict(extra, no=no, time=int(time.time()), tip=tip, type=lot['type'], loot=lot['loot']))
            del self.d['events'][EVENT_LIMIT:]
            self.p.dirty = True
        if not (screen and tip in SCREEN):
            return []
        import galaxy_gates as GALAXY
        tr = (getattr(self.m, 'lang', None) or '').startswith('tr')
        text, name = SCREEN[tip][0 if tr else 1], lot['loot'].rsplit('_', 1)[-1].upper()      # the server has no item name: MCB-25
        text = text % (((name, extra['min']) if tr else (extra['min'], name)) if tip == 'ending' else name)
        return [GALAXY.screen(text)]

    def auto(self, now=None):
        """Auto bids and end alarms (tick) -> messages."""
        now = now or time.time()
        msgs = []
        for key, a in list(self.d['alarms'].items()):
            lot = LOTS.get(tuple(key.split('|', 1)))
            end = lot and period_end(lot['type'], now)
            if lot and a.get('min') and end - now <= a['min'] * 60 and a.get('last') != end:
                with self.p.lock:
                    a['last'] = end
                    self.p.dirty = True
                msgs += self.event('ending', lot, screen=True, min=max(1, int((end - now) // 60)))
        batch = {}                                       # (2026-12-13) one pass: see bid()
        if any(k.split('|', 1)[0] in SPAN and LAST_SEC < period_end(k.split('|', 1)[0], now) - now <= LAST_SEC + 10
               for k in self.d['auto']):
            # the last tick that can still answer (review 2026-12-13): the bids as they stand, as each bid's rebuild did before the one
            # pass - a bot bid within the index's second is answered, and a lot outbid meanwhile is refunded before the rebids spend
            _INDEX['t'] = -1e9
            pre, back = self.outbid(now)
            msgs += pre
            batch['back'] = back
        for key, r in list(self.d['auto'].items()):
            lot = LOTS.get(tuple(key.split('|', 1)))
            if not lot or self.owned(lot) and not self.bid_rec(lot, now):
                continue
            end = period_end(lot['type'], now)
            if end - now <= LAST_SEC:
                continue
            top, lead = self.top(lot, now)
            if lead:
                continue
            price = self.next_bid(lot, now, top=top)
            if price > r['maximum']:
                if r.get('reported') != end:
                    with self.p.lock:
                        r['reported'] = end
                        self.p.dirty = True
                    msgs += self.event('auto_limit', lot, screen=True, maximum=r['maximum'], required=price)
                continue
            out = self.bid({'type': lot['type'], 'lootId': lot['loot'], 'price': price}, now, batch=batch)
            res = next((m for m in out if m[0] == 'AuctionBidCommand'), None)
            if res and res[1].get('success'):
                self.log('   auction auto bid: %s %d (maximum %d)' % (lot['loot'], price, r['maximum']))
                msgs += self.event('auto_bid', lot, price=price) + [m for m in out if m is not res]
        sig, last = schedule(), self.sig
        self.sig = sig
        if batch.get('placed'):
            _INDEX['t'] = -1e9                           # the bots see the new bids at once
        if batch.get('placed') or (last is not None and sig != last):
            # also when the panel changed the end times: the open auction window's counters (the plugin's Auction patch sets them up
            # again from every list) and the moved bids show at once, not at the old end
            msgs += [self.list_cmd(now), self.flag_cmd()]
        if (batch.get('placed') or batch.get('back')) and self.m:
            msgs += self.m.money_msgs()
        return msgs

    def outbid(self, now, only=None):
        """Lots outbid during the running period: credits refunded at once, record dropped (forum 127234) -> (mails, whether there was a refund).
        only: this lot's key alone (bid() in auto()'s pass)."""
        msgs, back = [], False
        for key, b in list(self.d['bids'].items()):
            if only is not None and key != only:
                continue
            kind, loot = key.split('|', 1)
            lot = LOTS.get((kind, loot))
            if b['end_time'] <= now or not lot:
                continue
            riv = rival(lot, b['end_time'], now, b)[0]
            o = best(bids(lot, b['end_time'], self.p))
            if riv <= b['bid'] and not (o and (o[0] > b['bid'] or (o[0] == b['bid'] and o[1] < b.get('time', 0)))):
                continue
            with self.p.lock:
                self.d['bids'].pop(key, None)
                self.d['outbid'][key] = dict(b)         # its round goes into the chronicle with this bid (sweep)
                self.p.dirty = True
            back_cr = outbid_back(b['bid'])
            if back_cr:
                self.p.gain(credits=back_cr, reason='auction_bookMoneyBack', detail=loot)
            self.log('   auction bid outbid: %s (%d of %d credits back)' % (loot, back_cr, b['bid']))
            msgs += self.mail(lot, b, 1) + self.event('outbid', lot, screen=bool(self.d['alarms'].get(key, {}).get('when_outbid')),
                                                       price=b['bid'], auto=key in self.d['auto'])
            back = True
        return msgs, back

    def settle(self, now=None):
        """Bids in ended periods: the won item is given; the credits of a bid outbid in a running period come back -> messages."""
        now = now or time.time()
        reschedule(now)                       # the panel changed the end times: every running bid on the server moves to the new end
        with self.p.lock:
            if move_bids(self.d['bids'], now):         # this save's own, if the server-wide pass did not see it (loaded later)
                self.p.dirty = True
            if move_bids(self.d['outbid'], now):       # an outbid bid's round ends with its period's new end too
                self.p.dirty = True
        msgs, back = self.outbid(now)
        idx = []                     # (2026-12-13) one index of every bid for the ended periods (no bid joins an ended period), not one
                                     # scan per lot: 130 lots ended together on Sunday 22:30 UTC
        for key, b in list(self.d['bids'].items()):
            if b['end_time'] > now:
                continue
            kind, loot = key.split('|', 1)
            lot = LOTS.get((kind, loot))
            with self.p.lock:
                self.d['bids'].pop(key, None)
                self.p.dirty = True
            if not lot:
                self.p.gain(credits=b['bid'], reason='auction_bookMoneyBack', detail=loot)
                continue
            span = SPAN[kind]
            riv, rname, rid = rival(lot, b['end_time'], b['end_time'], b)
            with LOCK:                                                   # the winner among the players, once per period
                win = RESULT.get((kind, loot, b['end_time']))
                if win is None:
                    me = (int(b['bid']), int(b.get('time', 0)), self.p.d['pilot'].get('userName', ''), self.p.user_id)
                    if not idx:
                        idx.append(bid_index())
                    others = [r[:4] for r in idx[0].get((key, b['end_time']), ()) if r[4] is not self.p]
                    win = RESULT[(kind, loot, b['end_time'])] = best(others + [me])
            if win[3] != self.p.user_id and win[0] > riv:                # another player won
                riv, rname, rid = win[0], win[2], win[3]
            if b['bid'] <= riv or win[3] != self.p.user_id:         # a rival or the player won: half the credits back, its name in history
                back_cr = outbid_back(b['bid'])
                if back_cr:
                    self.p.gain(credits=back_cr, reason='auction_bookMoneyBack', detail=loot)
                with self.p.lock:
                    rec = {'group': lot['group'], 'who': rid, 'bid': riv, 'date': stamp(b['end_time'] - span), 'loot': loot, 'type': kind,
                           'name': rname, 'mine': int(b['bid']), 'end': int(b['end_time']), 'count': lot['count']}
                    self.d['history'].insert(0, rec)
                    del self.d['history'][D['history_limit']:]
                    self.chronicle_add([dict(rec)], key)
                self.log('   auction lost: %s (%s %d credits; %d of the bid %d back)' % (loot, rname, riv, back_cr, b['bid']))
                msgs += self.mail(lot, b, 1) + self.event('lost', lot, price=riv, name=rname)
                continue
            if self.owned(lot):                                      # already owned by now (bought, won elsewhere): the bid is not burned
                self.p.gain(credits=b['bid'], reason='auction_bookMoneyBack', detail=loot)
                self.log('   auction won but already owned: %s (%d credits back)' % (loot, b['bid']))
                msgs += self.mail(lot, b, 1)
                continue
            pl = self.p.d['pilot']
            with self.p.lock:
                rec = {'group': lot['group'], 'who': self.p.user_id, 'bid': b['bid'], 'date': stamp(b['end_time'] - span), 'loot': loot,
                       'type': kind, 'name': pl.get('userName', ''), 'mine': int(b['bid']), 'end': int(b['end_time']), 'count': lot['count']}
                self.d['history'].insert(0, rec)
                del self.d['history'][D['history_limit']:]
                self.chronicle_add([dict(rec)], key)
                self.p.dirty = True
            self.log('   auction won: %s x%d (%d credits)' % (loot, lot['count'], b['bid']))
            msgs += (self.m.reward(loot, lot['count']) if self.m else []) + self.mail(lot, b, 2) + self.event('won', lot, price=b['bid'])
        try:
            self.sweep(now)
        except Exception as e:                       # the chronicle must never stop the auction's tick
            self.log('   auction chronicle error: %r' % (e,))
        if (msgs or back) and self.m:
            msgs += self.m.money_msgs()
        return msgs

    # -------------------------------------------------------- chronicle (the panel's Chronicle tab, user request 2026-12-19)
    def chronicle_add(self, rows, outbid_key=None):
        """Finished rounds -> the profile's chronicle (newest first, at most CHRON_LIMIT). Called with self.p.lock held."""
        c = self.d['chronicle']
        if outbid_key is not None:
            self.d['outbid'].pop(outbid_key, None)      # the round is written with the player's final bid
        c.extend(rows)
        c.sort(key=round_end, reverse=True)
        del c[CHRON_LIMIT:]
        self.p.dirty = True

    def sweep(self, now):
        """Every period that ended at least SWEEP_DELAY ago and is not in the chronicle yet: its rounds without a running bid of the player's
        (settle wrote those) -> the chronicle: the winner among the other players and bots (their own history records), or the virtual
        rival's final bid; the player's bid if it was outbid during the period ('outbid'). A lot nobody bid on leaves no row. If the game
        was closed over several periods, the last one is written (the rivals' and bots' older rounds are not known any more), plus every
        outbid bid of the player's."""
        t = now - SWEEP_DELAY
        swept, targets = self.d['swept'], {}
        for kind, span in SPAN.items():
            e = period_end(kind, t) - span
            if swept.get(kind, 0) < e:
                targets[kind] = e
        ob = {k: r for k, r in list(self.d['outbid'].items()) if r and r.get('end_time', 0) <= t}
        if not targets and not ob:
            return 0
        import community as TP
        level = rival_level()
        with self.p.lock:
            have = {(h.get('type'), h.get('loot'), h.get('date')) for h in list(self.d['chronicle']) + list(self.d['history'])}
        # rounds to write: (kind, loot, end) -> the player's outbid record or None
        want = {}
        for kind, e in targets.items():
            for lot in LOTS.values():
                if lot['type'] == kind:
                    want[(kind, lot['loot'], e)] = None
        for key, r in ob.items():
            kind, loot = key.split('|', 1)
            if kind in SPAN:
                want[(kind, loot, int(r['end_time']))] = r
        dates = {(kind, stamp(e - SPAN[kind])) for kind, _, e in want}
        others = {}                                          # (kind, loot, date) -> the highest winner record of another player or bot
        for uid, name, prof, rec in TP.auction_records():
            if prof is self.p:
                continue
            for h in (rec or {}).get('history') or ():
                if h.get('who') == uid and (h.get('type'), h.get('date')) in dates:
                    k = (h['type'], h['loot'], h['date'])
                    if k not in others or h['bid'] > others[k]['bid']:
                        others[k] = h
        rows = []
        for (kind, loot, e), r in want.items():
            date = stamp(e - SPAN[kind])
            if (kind, loot, date) in have:
                continue
            lot = LOTS.get((kind, loot))
            o = others.get((kind, loot, date))
            v, name, rid = rival(lot, e, e, r, level) if lot and level else (0, '', 0)
            if o and o['bid'] >= v:
                v, name, rid = int(o['bid']), o.get('name', ''), o['who']
            mine = int(r['bid']) if r else 0
            if not v and not mine:
                continue
            rows.append({'group': (lot or {}).get('group') or (o or {}).get('group') or '', 'who': rid, 'bid': v, 'date': date, 'loot': loot,
                         'type': kind, 'name': name, 'mine': mine, 'end': int(e), 'count': (lot or {}).get('count', 1)})
        with self.p.lock:
            for key in ob:
                if self.d['outbid'].get(key) is ob[key]:
                    self.d['outbid'].pop(key, None)
            for kind, e in targets.items():
                swept[kind] = e
            self.chronicle_add(rows)
        return len(rows)

    def chronicle(self, now=None):
        """The panel's Chronicle tab: the stored rounds + the player's older history (before 2026-12-19) + what history() knows now (the
        other players' and bots' wins, the rival winners of the last periods), one row per round, newest first."""
        now = now or time.time()
        uid, out, seen = self.p.user_id, [], set()
        with self.p.lock:
            stored = list(self.d['chronicle']) + list(self.d['history'])
        for h in stored + self.history(now):
            k = (h.get('type'), h.get('loot'), h.get('date'))
            if k in seen or h.get('type') not in SPAN:
                continue
            seen.add(k)
            lot = LOTS.get((h['type'], h['loot'])) or {}
            mine = h.get('mine')
            if mine is None and h.get('who') == uid:
                mine = h.get('bid')                  # an older record of a win: the winning bid was the player's
            out.append({'type': h['type'], 'loot': h['loot'], 'group': h.get('group') or lot.get('group') or '',
                         'count': h.get('count') or lot.get('count') or 1, 'who': h.get('who') or 0, 'name': h.get('name') or '',
                         'bid': int(h.get('bid') or 0), 'mine': mine if mine is None else int(mine), 'end': round_end(h),
                         'won': bool(uid) and h.get('who') == uid})
        out.sort(key=lambda h: h['end'], reverse=True)
        return out[:CHRON_LIMIT]

    def mail(self, lot, b, msg_type):
        if not (self.mailer and self.d['confirm_mail']):
            return []
        import mail as PS
        rec = self.mailer.add(PS.AUCTION, '', '', sender='', extra={'lootId': lot['loot'], 'auctionType': lot['type'],
                                                                  'amount': b['bid'], 'msgType': msg_type, 'auctionId': 0})
        return [self.mailer.notify(rec)]
