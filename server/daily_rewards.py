"""Daily reward windows: Mini Client reward, Monthly Deluxe, Unity client reward quests (roadmap Stage 7; data
data/tickets.json <- tools/tickets.py, the windows in the recording).

Mini Client reward (recording: MiniClientRewardInfoCommand {rewardList 15 days, isClaimable, timeToEndEvent sec, daysClaimed};
  MiniClientRewardClaimRequest -> reward + MiniClientRewardDayInfoCommand {isClaimable, daysClaimed}): once a day while the event runs (event_calendar.py:
  events with the 'MiniClientReward' type: Trial of Terrors, Prosperous from E8, Protegit, Gauntlet of Plutus, Mimesis, Treacherous
  Domain, Fiesta, Thanksgiving and the winter calendar); the list is the Halloween list in the recording, and for Thanksgiving and Prosperous the wiki's
  8-day list (tickets.json mini_client_event; fandom, 2021-2022 runs: the real 2026 list cannot be verified), the others'
  list is not in the source (Halloween's is used).
Monthly Deluxe (MonthlyDeluxeInfoCommand {rewardList 28, dayInfoCommand {today, daysClaimed, isClaimable}, timeInfoCommand
  {timeToPassEnd}}; MonthlyDeluxeClaimRequest -> MonthlyDeluxeDayInfoCommand): a package sold for real money
  (package_event-deal-month-deluxe -> resource_monthly-deluxe), here for the bonus-box euro jackpot at the Game Setting's price
  (settings monthly_deluxe_price, shop.DELUXE_PACKAGE; user request 2026-12-18); DELUXE_DAYS (30) days from the day it is bought, each day
  that day's reward, claimed on its day only. One bought while another runs adds its 30 days to it (the window's end time moves at once).
Unity client reward (EventUnityClientRewardQuestCommand {nowQuests, afterQuests, beforeQuests}; ClaimUnityClientRewardRequest
  {questId}; when finished EventQuestCompletedCommand {eventType UnityClientReward, repeatableType DAILY}): a 7-day schedule, 3 quests each day
  (login, a goal, and in the real game a payment: the single-player adaptation uses a purchase from the Uridium Bank). Once per profile, starting from the first login;
  the reward of finished quests from earlier days can be claimed later too.
In the profile: mini_client {period, day, n}, monthly_deluxe {start, months, claimed (days counted from start)}, unity_reward {start, value,
done, claimed}.
"""
import datetime, json, os, time

import quest_tracker as GT
import event_calendar as CAL
import reward_renewal as RR
import game_data as GD

HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, 'data', 'tickets.json'), encoding='utf8'))
MINI, DELUXE, UNITY = D['mini_client'], D['monthly_deluxe'], D['unity_reward']
MINI_EVENT = D.get('mini_client_event', {})       # event -> its own day list (MINI if none)
UNITY_Q = {q['id']: q for day in UNITY for q in day}
DELUXE_ITEM = 'resource_monthly-deluxe'
# one Monthly Deluxe lasts 30 days (user request 2026-12-18; the recorded window had 28). The client's window indexes its reward list with
# the day (MonthlyDeluxeComponentSystem.UpdateDayInfo: Rewards[i] for i up to today), so the list it gets always has this many rows
# (deluxe_days) and a longer subscription is shown one 30-day period at a time
DELUXE_DAYS = RR.DELUXE_DAYS
# the World Editor's own list (Rewards and Economy > VIP pack of the month; user request 2026-12-19): the world's patch of tickets.json
# at this path, DELUXE_DAYS rows [lootId, count] used for every month instead of the monthly renewed list. Read from the world on every
# use (game_data.world(), refreshed by game.watch_world: tickets.json is a LIVE file), so a change reaches the running game
DELUXE_WORLD = '/monthly_deluxe_days'
DELUXE_AMOUNT_MAX = 2 ** 31 - 1          # MonthlyDeluxeRewardModule.amount is a 32-bit int
# the most months one subscription holds (100 years, its end a date the computer can still count: Windows' local time stops at the year
# 3000, datetime at 9999). At price 0 the shop's "max" bought 1,000,000 packages: the date overflowed in the purchase and in every later
# login's window info (review 2026-12-19). The shop sells no more than fits (shop.Shop.deluxe_cap), a reward above it is cut there
DELUXE_MAX_MONTHS = 1200


deluxe_days = RR.deluxe_days


def deluxe_world_list():
    """The World Editor's VIP list of the selected world (DELUXE_WORLD) as [[lootId, count]] x DELUXE_DAYS, or None (none set, or one that
    does not fit: the standard monthly list then)."""
    v = ((GD.world().get('patches') or {}).get('tickets.json') or {}).get(DELUXE_WORLD)
    if not isinstance(v, list) or len(v) != DELUXE_DAYS:
        return None
    out = []
    for x in v:
        if not (isinstance(x, (list, tuple)) and len(x) == 2 and isinstance(x[0], str) and x[0]):
            return None
        try:
            n = int(x[1])
        except (TypeError, ValueError, OverflowError):
            return None
        out.append([x[0], max(1, min(DELUXE_AMOUNT_MAX, n))])
    return out


def mod(name, **f):
    f['_'] = name
    return f


def today(now=None):
    return datetime.date.fromtimestamp(time.time() if now is None else now)


def mini_list(now=None):
    """The day list of the running Mini Client event [[lootId, count, special]]: the event's own (or Trial of Terrors') real list,
    renewed every year with the event's currency (reward_renewal.mini_list)."""
    event, key = mini_event(now)
    if event is None:
        return MINI
    own = MINI_EVENT.get(event)
    return RR.mini_list(event, int(key.rsplit('-', 1)[1]) if key and key[-4:].isdigit() else RR.BASE_YEAR,
                        own=(own, RR.BASE_YEAR) if own else None, currency=CAL.EVENTS[event].get('currency', []))


def mini_event(now=None):
    for k in sorted(CAL.active(now)):
        if 'MiniClientReward' in CAL.EVENTS[k].get('kinds', []):
            p = CAL.period(k, now)
            return k, ('%s-%d' % (k, time.localtime(p[0]).tm_year) if p else k)
    return None, None


class DailyReward:
    def __init__(self, profile, log=print):
        self.p, self.log = profile, log
        self.m = None
        self.send = None
        self.map_id = None
        self.shown_day = None          # the date of the Monthly Deluxe info the client got last (day_tick: a new one after midnight)

    def reward(self, loot, n):
        return self.m.reward(loot, n) if self.m else []

    # ------------------------------------------------------------ Mini Client
    def mini_state(self, now=None):
        k, pid = mini_event(now)
        if not k:
            return None
        st = self.p.d.setdefault('mini_client', {})
        if st.get('period') != pid:
            with self.p.lock:
                st.clear()
                st.update(period=pid, day=None, n=0)
                self.p.dirty = True
        return st

    def mini_claimable(self, st, now=None):
        return st['n'] < len(mini_list(now)) and st['day'] != today(now).isoformat()

    def mini_info(self, now=None):
        st = self.mini_state(now)
        if st is None:
            return None
        k, _ = mini_event(now)
        rows = [mod('MiniClientItemRewardModule', amount=n, special=s, lootId=l) for l, n, s in mini_list(now)]
        return ('MiniClientRewardInfoCommand', dict(rewardList=rows, isClaimable=self.mini_claimable(st, now),
                                                    timeToEndEvent=CAL.time_left(k, now), daysClaimed=st['n']))

    def mini_claim(self, f=None):
        st = self.mini_state()
        if st is None or not self.mini_claimable(st):
            return [('MiniClientRewardDayInfoCommand', dict(isClaimable=False, daysClaimed=st['n'] if st else 0))]
        l, n, s = mini_list()[st['n']]
        with self.p.lock:
            st['n'] += 1
            st['day'] = today().isoformat()
            self.p.dirty = True
        self.log('   Mini Client reward: day %d %s x%d' % (st['n'], l, n))
        return self.reward(l, n) + [('MiniClientRewardDayInfoCommand', dict(isClaimable=False, daysClaimed=st['n']))]

    # ------------------------------------------------------------ Monthly Deluxe
    def deluxe_state(self):
        """The subscription record {start, months, claimed} or None. A record from before 2026-12-18 has no 'months' (one month) and its
        claimed days counted from its start too."""
        st = self.p.d.get('monthly_deluxe')
        return st if isinstance(st, dict) and st.get('start') else None

    @staticmethod
    def deluxe_total(st):
        """The subscription's length in days (30 per month bought, at most DELUXE_MAX_MONTHS months)."""
        return DELUXE_DAYS * min(DELUXE_MAX_MONTHS, max(1, int(st.get('months') or 1)))

    def deluxe_room(self):
        """How many months can still be added to the subscription (DELUXE_MAX_MONTHS less the running one's months)."""
        st = self.deluxe_state()
        have = min(DELUXE_MAX_MONTHS, max(1, int(st.get('months') or 1))) if st and self.deluxe_abs() >= 0 else 0
        return DELUXE_MAX_MONTHS - have

    def deluxe_abs(self, now=None):
        """Today's day of the running subscription counted from its start (0 ...); -1 when none runs."""
        st = self.deluxe_state()
        if not st:
            return -1
        d = (today(now) - datetime.date.fromisoformat(st['start'])).days
        return d if 0 <= d < self.deluxe_total(st) else -1

    def deluxe_day(self, now=None):
        """Today in the running 30-day period (the client's 'today'), -1 when none runs."""
        d = self.deluxe_abs(now)
        return d % DELUXE_DAYS if d >= 0 else -1

    def deluxe_list(self, now=None):
        """The 30 days of the running period: the list of the month that period began in (reward_renewal.deluxe_list renews it every month;
        deluxe_days stretches its 28 days to 30); with none running, this month's (what one bought now gives)."""
        st, d = self.deluxe_state(), self.deluxe_abs(now)
        begin = datetime.date.fromisoformat(st['start']) + datetime.timedelta(days=d - d % DELUXE_DAYS) if st and d >= 0 else today(now)
        own = deluxe_world_list()                       # the World Editor's list: the same every month
        return own if own is not None else deluxe_days(RR.deluxe_list(begin.strftime('%Y-%m')))

    def deluxe_day_cmd(self, now=None):
        st, a = self.deluxe_state() or {}, self.deluxe_abs(now)
        if a < 0:
            return mod('MonthlyDeluxeDayInfoCommand', today=-1, daysClaimed=[], isClaimable=False)
        base = a - a % DELUXE_DAYS                      # the first day of the period the window shows
        claimed = [int(c) - base for c in st.get('claimed', []) if base <= int(c) < base + DELUXE_DAYS]
        return mod('MonthlyDeluxeDayInfoCommand', today=a - base, daysClaimed=claimed, isClaimable=a not in st.get('claimed', []))

    def deluxe_day_msg(self, now=None):
        d = dict(self.deluxe_day_cmd(now))
        d.pop('_')
        return ('MonthlyDeluxeDayInfoCommand', d)

    def deluxe_end(self, st):
        """The moment the subscription ends (local midnight after its last day), a timestamp."""
        return datetime.datetime.combine(datetime.date.fromisoformat(st['start']) + datetime.timedelta(days=self.deluxe_total(st)),
                                         datetime.time()).timestamp()

    def deluxe_info(self, now=None):
        now = time.time() if now is None else now
        st = self.deluxe_state()
        if st and self.deluxe_abs(now) >= 0:
            left = int(self.deluxe_end(st) - now)              # to the end of every month bought: the window's "Calendar ends in"
        else:
            left = -int(now)                                          # recording: negative when unclaimed (the window shows Buy)
        rows = [mod('MonthlyDeluxeRewardModule', lootId=l, amount=n) for l, n in self.deluxe_list(now)]
        return ('MonthlyDeluxeInfoCommand', dict(rewardList=rows, dayInfoCommand=self.deluxe_day_cmd(now),
                                                 timeInfoCommand=mod('MonthlyDeluxeTimeInfoCommand', timeToPassEnd=left)))

    def grant_deluxe(self, n=1):
        """Monthly Deluxe from the shop (the package) or a reward: n x 30 days. One bought while another runs adds its days to that one (it
        used to wait in the store until the running one ended); otherwise it starts today. -> the window's new info."""
        n = max(1, int(n or 1))
        running = self.deluxe_abs() >= 0
        with self.p.lock:
            st = self.deluxe_state()
            if running and st:
                had = min(DELUXE_MAX_MONTHS, max(1, int(st.get('months') or 1)))
                st['months'] = min(DELUXE_MAX_MONTHS, had + n)
            else:
                had = 0
                self.p.d['monthly_deluxe'] = st = {'start': today().isoformat(), 'months': min(DELUXE_MAX_MONTHS, n), 'claimed': []}
            self.p.dirty = True
        end = datetime.date.fromisoformat(st['start']) + datetime.timedelta(days=self.deluxe_total(st) - 1)
        self.log('   Monthly Deluxe %s: +%d days, last day %s%s' % ('extended' if running else 'started', DELUXE_DAYS * (st['months'] - had),
                                                               end.isoformat(), '' if had + n <= DELUXE_MAX_MONTHS else
                                                               ' (%d months at most: %d not added)' % (DELUXE_MAX_MONTHS, had + n - st['months'])))
        self.shown_day = today()
        return [self.deluxe_info()]

    def deluxe_claim(self, f=None):
        """Today's reward, once (the client's note: a day's reward can be claimed on that day only)."""
        st, a = self.deluxe_state(), self.deluxe_abs()
        if not st or a < 0 or a in st.get('claimed', []):
            return [self.deluxe_day_msg()]
        l, n = self.deluxe_list()[a % DELUXE_DAYS]
        base = a - a % DELUXE_DAYS
        with self.p.lock:
            st['claimed'] = [int(c) for c in st.get('claimed', []) if int(c) >= base] + [a]      # the earlier periods' days are not needed
            self.p.dirty = True
        self.log('   Monthly Deluxe day %d: %s x%d' % (a + 1, l, n))
        return self.reward(l, n) + [self.deluxe_day_msg()]

    def deluxe_roll(self):
        """Months bought before 2026-12-18 waited in the resource store for the running one to end (and a pack the server gave without a
        session lands there): they become days of the subscription, added to the running one or a new one from today."""
        k = min(int(self.p.resource(DELUXE_ITEM) or 0), self.deluxe_room())        # what does not fit stays in the store
        if k > 0:
            self.p.add_resource(DELUXE_ITEM, -k)
            self.grant_deluxe(k)

    def day_tick(self, now=None):
        """The date changed while the pilot is online (the session's calendar tick): the client shows the days it was sent, so after midnight
        the window gets its info again (the new day's reward can be claimed, a finished subscription shows Buy) -> messages."""
        d = today(now)
        if self.shown_day is None:
            self.shown_day = d
            return []
        if d == self.shown_day:
            return []
        self.shown_day = d
        if not self.deluxe_state():
            return []
        self.log('   Monthly Deluxe: new day %s' % d.isoformat())
        return [self.deluxe_info(now)]

    # ------------------------------------------------------------ Unity client reward
    @property
    def parent(self):
        st = self.p.d.setdefault('unity_reward', {})
        if not st:
            st.update(start=today().isoformat(), value={}, done=[], claimed=[])
            self.p.dirty = True
        return st

    def unity_day(self, now=None):
        return (today(now) - datetime.date.fromisoformat(self.parent['start'])).days

    def unity_list(self, quests):
        st = self.parent
        return mod('EventQuestListCommand', quests=[
            mod('EventQuestDefinitionModule', module=GT.with_state(q, st['value'].get(str(q['id']), {}), q['id'] in st['done']),
                completed=q['id'] in st['done'], claimed=q['id'] in st['claimed']) for q in quests])

    def unity_cmd(self, now=None):
        d = self.unity_day(now)
        now_q = UNITY[d] if 0 <= d < len(UNITY) else []
        return ('EventUnityClientRewardQuestCommand', dict(nowQuests=self.unity_list(now_q),
                                                           afterQuests=[self.unity_list(x) for x in UNITY[max(0, d + 1):]],
                                                           beforeQuests=[self.unity_list(x) for x in UNITY[:max(0, min(d, len(UNITY)))]]))

    def unity_event(self, kind, kw):
        d = self.unity_day()
        if not 0 <= d < len(UNITY):
            return []
        st, msgs, done = self.parent, [], []
        for q in UNITY[d]:
            if q['id'] in st['done']:
                continue
            m, fin = GT.advance(self.p, q['rootCase'], st['value'].setdefault(str(q['id']), {}), kind, kw, self.map_id)
            msgs += m
            if fin:
                done.append(q['id'])
        for q in done:
            with self.p.lock:
                st['done'].append(q)
                self.p.dirty = True
            msgs.append(('EventQuestCompletedCommand', dict(eventType='UnityClientReward', repeatableType='DAILY')))
            self.log('   Unity client reward quest finished: %d' % q)
        if done:
            msgs.append(self.unity_cmd())
        return msgs

    def unity_claim(self, f):
        qid = int(f.get('questId') or 0)
        st = self.parent
        if qid not in UNITY_Q or qid not in st['done'] or qid in st['claimed']:
            return [self.unity_cmd()]
        with self.p.lock:
            st['claimed'].append(qid)
            self.p.dirty = True
        msgs = []
        for r in UNITY_Q[qid]['rewards']:
            msgs += self.reward(r['lootId'], r['amount'])
        self.log('   Unity client reward claimed: %d' % qid)
        return msgs + [self.unity_cmd()]

    # ------------------------------------------------------------ session
    def login_msgs(self):
        self.deluxe_roll()
        self.shown_day = today()
        msgs = [self.deluxe_info(), self.unity_cmd()]
        mi = self.mini_info()
        return msgs + ([mi] if mi else [])

    def event(self, kind, **kw):
        msgs = self.unity_event(kind, kw)
        if msgs and self.send:
            self.send(msgs)
        return msgs

    def grant(self, loot, n):
        if loot == DELUXE_ITEM:
            return self.grant_deluxe(n)
        return None

    def handle(self, name, f):
        fn = {'MiniClientRewardClaimRequest': self.mini_claim, 'MonthlyDeluxeClaimRequest': self.deluxe_claim,
              'ClaimUnityClientRewardRequest': self.unity_claim}.get(name)
        return fn(f) if fn else None
