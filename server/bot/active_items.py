"""A concrete bot's active items and visuals: the same messages the player sends, under the bot's identity (technology.py, combat_items.py).

  Backup Shields   0|n|A|S|SBU|bot                shield +75,000
  Battle Repair    VisualModifierCommand 60 on/off, HP per second for the duration
  Energy Leech     VisualModifierCommand 59, 10% of laser damage goes to HP (15 min)
  Chain Impulse    0|n|ECI|1|bot|targets          damages the shield only (client: "chain reaction of shield damage")
  Insta-Shield     0|n|ISH|bot                    3 s invulnerable; 10 ACM-01 mines and 100 Xenomit (the player's cost)
  Smart Bomb       0|n|SMB|bot                    enemy ships within 600 units lose HP and 20% of shield; 10 ACM-01 and 100 Xenomit
  EMP-01           0|n|EMP|bot                    the selection of the player locked on it drops (aliens' target is reset); 1 EMP-01
  cloak CPU        0|n|INV|bot|1 / 0              invisible and cannot be hit; becomes visible when it fires
  AIM CPU          10 Xenomit per shot: miss rate 25% / 50% lower
All of them depend on the bot's permissions (technology, extra, mine) and its stock (what it bought or earned: weapons.resupply buys EMP-01,
mines, slowing rockets; nothing is used that is not in stock and every use is taken from it); cooldowns are the player's values.
"""
import math, random

from legacy_protocol import legacy
from . import catalog as K

CIT = K.ITEMS['combat_items']
TECH_DATA = K.ITEMS['technology']['items']
EMP = 'ammunition_specialammo_emp-01'
DCR, RIC = 'ammunition_specialammo_dcr-250', 'ammunition_specialammo_r-ic3'      # slow, freeze (effects of combat_items.py rocket hits)
SLOWERS = (DCR, RIC)
XENOMIT = '3'
_BG = []                     # bot.ship, imported once (_ship)


def _ship():
    """bot.ship (it imports this module): fetched once rather than by a function-level "from . import" at every think (combat), whose
    importlib Python code was a few percent of the world loop with 500 bot ships (2026-12-09)."""
    if not _BG:
        from . import ship
        _BG.append(ship)
    return _BG[0]


def _broadcast(w, msgs, *uids):
    from . import ship as BG
    BG._broadcast(w, msgs, *uids)


def visual(w, n, mod, is_open):
    _broadcast(w, [('VisualModifierCommand', dict(userId=n.id, modifier=mod, attribute=0, additionalAttribute='', count=0,
                                              activated=is_open))], n.id)


def ready(n, name, now):
    return now >= n.__dict__.get('cd_' + name, 0)


def wait(n, name, now, sec):
    n.__dict__['cd_' + name] = now + sec


def xenomit(b):
    return b.k.get('cargo', {}).get(XENOMIT, 0)


def spend_xenomit(b, n):
    k = b.k.setdefault('cargo', {})
    if k.get(XENOMIT, 0) < n:
        return False
    k[XENOMIT] -= n
    if not k[XENOMIT]:
        del k[XENOMIT]
    return True


def can_pay(b, c):
    """Is one Insta-Shield / Smart Bomb in stock: 10 ACM-01 mines and 100 Xenomit (combat_items.mine_uses)."""
    from . import weapons as WP
    return WP.stock(b).get(c['mine'], 0) >= c['mine_count'] and xenomit(b) >= c['xenomit']


def cost(b, c):
    """Cost of Insta-Shield and Smart Bomb, the player's (combat_items.pay_mines): 10 ACM-01 mines AND 100 Xenomit -> was it paid (nothing
    is taken if either is short). It used to be mines OR Xenomit (player report 2026-12-19: bots use things they do not have)."""
    from . import weapons as WP
    if not can_pay(b, c):
        return False
    WP.spend(b, c['mine'], c['mine_count'])            # not taken with the infinite ammo game setting, like the player's mines
    return spend_xenomit(b, c['xenomit'])


# ------------------------------------------------------------------------------------------------------------ technology
def backup_shields(w, n, now):
    from . import technology as TECH
    v = TECH_DATA['tech_backup-shields']
    if not ready(n, 'sbu', now) or not TECH.use(n.bot, 'tech_backup-shields'):
        return False
    n.shield += v['shield']
    wait(n, 'sbu', now, v['cooldown_sec'])
    _broadcast(w, [legacy('0|n|A|S|%s|%d' % (v['old'], n.id))], n.id)
    return True


def battle_repair(w, n, now, hp):
    from . import technology as TECH
    v = TECH_DATA['tech_battle-repair-bot']
    if not ready(n, 'brb', now) or not TECH.use(n.bot, 'tech_battle-repair-bot'):
        return False
    wait(n, 'brb', now, v['cooldown_sec'])
    visual(w, n, v['visual'], True)
    for i in range(int(v['duration_sec'])):
        def repair():
            if n.alive:
                n.hp = min(hp, n.hp + v['hp_sec'])
        w.later(i + 1, repair)
    w.later(v['duration_sec'], lambda: visual(w, n, v['visual'], False) if n.alive else None)
    return True


def energy_leech(w, n, now):
    """Activated in a hard fight (tough alien or PvP); for the duration 10% of laser damage goes to HP (leech_payi)."""
    from . import technology as TECH
    v = TECH_DATA['tech_energy-leech']
    if now < n.__dict__.get('leech_end', 0) or not ready(n, 'ela', now) or not TECH.use(n.bot, 'tech_energy-leech'):
        return
    n.leech_end = now + v['duration_sec']
    wait(n, 'ela', now, v['cooldown_sec'] + v['duration_sec'])
    visual(w, n, v['visual'], True)
    w.later(v['duration_sec'], lambda: visual(w, n, v['visual'], False) if n.alive else None)


def leech(n, dmg, hp, now):
    if now < n.__dict__.get('leech_end', 0):
        n.hp = min(hp, n.hp + dmg * TECH_DATA['tech_energy-leech']['laser_hp'])


def chain_impulse(w, n, now):
    """3+ aliens within 700 units: 10,000 to the shield of the nearest 7 (cooldown 60 s)."""
    from . import technology as TECH
    v = TECH_DATA['tech_chain-impulse']
    if not ready(n, 'eci', now) or TECH._stock(n.bot).get('tech_chain-impulse', 0) <= 0:
        return
    nx, ny = n.mover.pos(now)
    nearby = sorted(((math.hypot(m.mover.pos(now)[0] - nx, m.mover.pos(now)[1] - ny), m) for m in list(w.npcs.values())
                    if m.bot is None and m.alive and not m.d.get('friendly')), key=lambda x: x[0])
    nearby = [m for dd, m in nearby if dd <= v['radius']][:v['target']]
    if len(nearby) < 3 or not TECH.use(n.bot, 'tech_chain-impulse'):
        return
    wait(n, 'eci', now, v['cooldown_sec'])
    _broadcast(w, [legacy('0|n|ECI|1|%d|%s' % (n.id, '|'.join(str(m.id) for m in nearby)))], n.id)
    from . import ship as BG
    for m in nearby:
        BG.hit_npc(w, n, m, min(v['damage'], int(m.shield)), now, 5, shield=True)


# ------------------------------------------------------------------------------------------------------------ active CPUs
def insta_shield(w, n, now):
    from . import extras as EX
    c = CIT['insta_shield']
    b = n.bot
    if not EX.var(b, EX.ISH) or not b.permission.get('extras', True) or not ready(n, 'ish', now) or not cost(b, c):
        return False
    n.immune_until = now + c['duration_sec']
    wait(n, 'ish', now, c['cooldown_sec'])
    _broadcast(w, [legacy('0|n|ISH|%d' % n.id)], n.id)
    return True


def smart_bomb(w, n, now, enemies):
    """enemies: [(hero world or None, bot ship or None)] within the radius."""
    from . import extras as EX
    c = CIT['smart_bomb']
    b = n.bot
    if not enemies or not EX.var(b, EX.SMB) or not b.permission.get('extras', True) or not ready(n, 'smb', now) or not cost(b, c):
        return False
    wait(n, 'smb', now, c['cooldown_sec'])
    _broadcast(w, [legacy('0|n|SMB|%d' % n.id)], n.id)
    from . import ship as BG
    for o, t in enemies:
        if o is not None:
            g = o.p.d['ship']
            o.send(o.hurt_hero(int(g.get('hitPoints', 0) * c['hp'] + g.get('shield', 0) * c['shield']), killer=n, cause=0,
                               source_asset=True, now=now))
        elif t is not None:
            BG.bot_damage(w, t, int(t.hp * c['hp'] + t.shield * c['shield']), n.id, now, killer_bot=b)
    b.ist('smart_bomb')
    return True


def emp(w, n, now):
    """The selection of the player locked on it drops; aliens targeting the bot get confused."""
    from . import weapons as WP
    c = CIT['emp']
    b = n.bot
    x, y = n.mover.pos(now)
    if WP.stock(b).get(EMP, 0) <= 0 or not b.permission.get('extras', True) or not ready(n, 'emp', now) or w.in_pvp_peace(x, y, b.company) \
            or w.target != n.id:
        return False
    WP.spend(b, EMP, 1)                    # one EMP-01 from its stock (bought by weapons.resupply or earned: Season Pass, boxes, quests)
    wait(n, 'emp', now, c['cooldown_sec'])
    _broadcast(w, [legacy('0|n|EMP|%d' % n.id)], n.id)
    if w.attacking:
        w.laser_stop()                     # the client's laser and red target highlight go away too
    w.target, w.attacking = None, False
    w.send([('ShipDeselectionCommand', {})])
    n.emp_lock = now + c['daze_sec']      # cannot be reselected for that time (world.select; player report 2026-10-31: it was selected immediately)
    for m in w.npcs.values():
        if m.bot is None and m.bot_target == n.id:
            m.bot_target = None
            m.next_think = now + c['daze_sec']
    b.ist('emp')
    return True


def cloak(w, n, now):
    from . import extras as EX
    if n.__dict__.get('hidden') or not EX.cloak(n.bot):
        return False
    n.hidden = True
    _broadcast(w, [legacy('0|n|INV|%d|1' % n.id)], n.id)
    # a player who has it selected keeps the selection and the attack, hits land (wiki: "Cloaked ships can still be attacked (if targeted)";
    # player report 2026-10-31: a cloaked bot could not be attacked)
    n.bot.ist('hidden')
    return True


def decloak(w, n):
    if n.__dict__.get('hidden'):
        n.hidden = False
        _broadcast(w, [legacy('0|n|INV|%d|0' % n.id)], n.id)


def is_protected(n, now):
    """Cannot be hit: during Insta-Shield or while cloaked."""
    return now < n.__dict__.get('immune_until', 0) or n.__dict__.get('hidden', False)


def aim(n, hit, is_hard):
    """AIM CPU: against a hard target (PvP or tough alien) 10 Xenomit per shot, the miss rate drops -> new hit probability."""
    b = n.bot
    cpu = next((c for c in (EX.AIM2, EX.AIM1) if EX.var(b, c)), None)
    if not cpu or not is_hard or not b.permission.get('extras', True) or not spend_xenomit(b, CIT['aim_cpu']['xenomit']):
        return hit
    return 1 - (1 - hit) * (1 - K.ITEMS['extras'][cpu]['aim'])


# ------------------------------------------------------------------------------------------------------------ decision
def combat(w, n, now, d, ratio, attackers):
    """think's combat moment: defense when in danger (Insta-Shield, Backup Shields, Battle Repair), Smart Bomb on a nearby enemy, Energy Leech
    in a hard fight -> True if HP/shield changed."""
    BG = _ship()
    player_or_bot = [u for u in attackers if BG._player(w, u) is not None or (u in w.npcs and w.npcs[u].bot is not None)]
    changed = False
    if attackers and ratio < 0.35 and player_or_bot:
        changed |= insta_shield(w, n, now)
    if attackers and ratio < 0.4:
        changed |= backup_shields(w, n, now) or battle_repair(w, n, now, d['hp'])
    # PvP: someone is attacking it or it is attacking a player / bot (also when attacking a player who does not fight back: it used to start
    # only when hit, so slowing rockets were never fired; live 2026-11-01)
    pvp_target = n.target is not None and ((n.target in w.npcs and w.npcs[n.target].bot is not None) or BG._player(w, n.target) is not None)
    if player_or_bot or pvp_target:
        energy_leech(w, n, now)
        b = n.bot
        # the bomb's victims are looked for only when it could drop one: its CPU, the cooldown and 10 ACM-01 + 100 Xenomit in stock
        if b.o('aggression') > 0.5 and EX.var(b, EX.SMB) and ready(n, 'smb', now) and can_pay(b, CIT['smart_bomb']):
            x, y = n.mover.pos(now)
            r = CIT['smart_bomb']['radius']
            victims = []
            o = BG._player(w, w.hid)
            if o is not None and not o.hero_dead and BG.can_attack_player(w, n, o, now) and math.hypot(*(a - c for a, c in zip(o.hero_pos(now), (x, y)))) <= r:
                victims.append((o, None))
            # the ships within the bomb's radius (the step's grid), the distance before the attack rules: every enemy bot of the map went
            # through can_attack_bot first, a third of the world loop with 500 bot ships (2026-12-09)
            for t, tx, ty in BG.near(w, x, y, r, now):
                if t.bot is not None and t is not n and t.bot.company != n.bot.company and math.hypot(tx - x, ty - y) <= r \
                        and BG.can_attack_bot(w, n, t, now):
                    victims.append((None, t))                 # not against bots in a safe zone or under protection
            if len(victims) >= 1 and random.random() < 0.5:
                smart_bomb(w, n, now, victims)
        o = BG._player(w, n.target) if n.target is not None else None
        if o is not None:
            slow_down(w, n, o, ratio, now)
    return changed


def slow_down(w, n, o, ratio, now):
    """DCR-250 (speed -30%, 5 s) on the player it is attacking, or R-IC3 (2 s freeze) if its HP dropped: the player's rocket effect
    (items.json 'effect', world.hero_effect) and visual exactly; cooldowns are the rocket's."""
    from . import weapons as WP, ship as BG
    b = n.bot
    if not b.permission.get('custom_ammunition', True) or not BG.can_attack_player(w, n, o, now):
        return False
    x, y = n.mover.pos(now)
    hx, hy = o.hero_pos(now)
    if math.hypot(hx - x, hy - y) > BG.LASER_RANGE or o.hero_effects.d.keys() & {'slow', 'frozen'}:
        return False
    for loot in ((RIC,) if ratio < 0.35 else ()) + ((DCR,) if ratio < 0.6 or b.o('aggression') > 0.5 else ()):
        r = K.ITEMS['rockets'][loot]
        if WP.stock(b).get(loot, 0) > 0 and ready(n, loot, now):
            (kind, (val, sec)), = r['effect'].items()
            WP.spend(b, loot, 1)
            wait(n, loot, now, r['cooldown_sec'])
            o.hero_effect(kind, sec, val, source=loot)
            o.send([legacy('0|n|fx|start|%s|%d' % (r['fx'], o.hid))])
            o.later(sec, lambda fx=r['fx']: o.send([legacy('0|n|fx|end|%s|%d' % (fx, o.hid))]))
            b.ist('slow_down')
            return True
    return False


from . import extras as EX  # noqa: E402  (aim at every shot; extras imports only catalog)
