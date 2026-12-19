"""Kill rewards in the plugin's Target window (user request 2026-12-19, a screenshot of the window with "cred, uri, exp, hon" drawn under the
shield bar): when the hero selects an alien, a bot ship or another pilot, the plugin (TargetWindow.cs) is told what destroying it would pay
this pilot now. One LegacyModule line per selection (World.select, and World.laser_start when an attack picks another unit), never per frame
or per hit:
    0|OO|LOOT|<userId>|<credits>|<uridium>|<ep>|<honor>
an empty field: that currency is not shown; all four empty: nothing to show. The client itself knows no OO line (without the plugin it is
dropped); the plugin keeps the numbers by the unit's id and draws them under the bars (panel setting "target_rewards", read by the plugin).

What is counted, by the same code as the kill itself:
  alien     World.kill_reward(preview=True): the type's reward in the active world (npc data with the World Editor's changes, as the alien
            was made: n.d), a single alien's multiplier, the pilot's own EP / honor / credits bonuses (player_profile.mods: formation, drone
            designs, boosters, ship and design bonuses, pilot skills, P.E.T., status effects, mode boosters, event bonuses such as Fever,
            CBS boosters, the clan bonus, company winner bonuses), the Halloween bosses' doubled uridium, the X-1 reduction at a high level
            and the panel's reward multipliers (with their Aliens sub-setting) at their expected value; then the group's equal share as the
            group is on the map now (the hero, the group members alive on the map and the group's bot ships: World.tag_sharers).
            Not counted: N.O.V.A.'s chance of double uridium (a dice roll), the clan tax (taken after the gain; the client's gain line also
            shows the whole amount), a group alien's split by damage (known only at the kill) and someone else's tag (it lapses).
            Premium does not change alien rewards on this server.
  reactor   another pilot's: its reward per level with the panel's multipliers (reactor_world.killed); one's own: nothing.
  pilot     a bot ship or another player (player_combat.on_kill): EP and honor by the victim's ship points and today's pushing count (no
            boosters or panel multipliers there); one's own company without a clan war: the honor penalty and the credits fine (negative);
            nothing where the attack is never allowed (one's own clan, a group member, a team mode's team mate, one's own company or an
            allied clan on X-1 / X-2 or with company PvP off) or the kill pays nothing (Team Deathmatch's drafted bots).
  nothing   friendly ships, the uncounted fake boss, one's own P.E.T., station modules (no line is sent for them).
"""
import map_links as H
import ranks as RT
import settings as SET

TAG = '0|OO|LOOT|'
KEYS = ('credits', 'uridium', 'ep', 'honor')       # the line's order (the window's: credits, uridium / experience, honor)


def expected(key, n, source='npc'):
    """settings.amount without its dice: the panel's multiplier at its expected value (amount rounds the fraction up by chance)."""
    m = SET.multiplier(key, source)
    if m == 1.0 or not n or n < 0:
        return n
    return int(round(n * m))


def alien(w, n):
    """{credits, uridium, ep, honor} this alien pays the hero when they destroy it now, or None (nothing to show)."""
    if n.d.get('friendly') or n.d.get('uncounted'):
        return None
    info = getattr(n, 'reactor', None)
    if info is not None:
        return reactor(info)
    import bot.ship as BG
    o = w.kill_reward(n, preview=True)
    o = {k: int(o.get(k, 0) or 0) for k in KEYS}
    share = len(w.stakeholders()) + len(BG.group_bots(w))
    if share > 1:
        o = {k: -(-v // share) for k, v in o.items()}       # npc_reward: each sharer's part, rounded up
    return o


def reactor(info):
    if info.get('own'):
        return None                                        # one's own reactor: destroying it loses its store (reactor_world.killed)
    import reactor_world as RW
    k, lv = RW.B['reward_per_level'], info.get('level', 1)
    return {key: expected(key, k.get(key, 0) * lv) for key in KEYS}


def pilot(w, vp, ship, bot_company=None, bot_id=None, hid=None):
    """A pilot's kill reward to the hero (player_combat.on_kill) or None. vp: the victim's profile; ship: its ship's lootId; bot_company /
    bot_id: a bot ship's (bot.ship.attack_error's rules), None for a player (player_combat.attack_error's; hid: their hero id)."""
    import clan as KL
    import world as WD
    C = WD.ITEMS['player_kill']
    kp = w.p
    a, b = kp.d['pilot'], vp.d['pilot']
    clan = int(a.get('clanId') or 0)
    if clan and clan == int(b.get('clanId') or 0):
        return None                                        # one's own clan: never attacked
    gate = getattr(w, 'gate', None)
    kf = int(a.get('factionId') or 0)
    vf = int(b.get('factionId') or 0) if bot_company is None else int(bot_company)
    rels = (KL.relation(kp, vp), KL.relation(vp, kp))
    if bot_company is not None:
        if kf == vf and getattr(gate, 'team_mode', False):
            return None                                    # Team Deathmatch / Sector Control: no friendly fire
        if getattr(gate, 'key', None) == 'tdm' and bot_id in (getattr(gate, 'stats', None) or {}):
            return None                                    # a drafted bot in Team Deathmatch: its death gives no kill reward
        own = (kf == vf or rels[0] in (1, 2)) and rels[0] != 3
    else:
        if hid is not None and w.is_group_member(hid):
            return None
        own = ((kf and kf == vf) or any(r in (1, 2) for r in rels)) and 3 not in rels
    if own and (not SET.get('company_pvp') or H.starter_map(w.map_id)):
        return None                                        # one's own company / allies: not on X-1 and X-2, or never (panel)
    if vf == kf and 3 not in rels:                         # one's own company: a penalty (forum 127509), doubled with every such kill
        n = int(kp.d.get('friendly_kills', 0) or 0) + 1
        return {'honor': int(C['friend_honor'] * 2 ** (n - 1)), 'credits': -min(-C['friend_credits'], int(a.get('credits', 0) or 0))}
    g = kp.d.get('pvp_daily') or {}
    cnt = ((g.get('victim') or {}).get(str(getattr(vp, 'user_id', '')), 0) if g.get('day') == RT.today() else 0) + 1
    f = max(0.0, 1 - C['push_step'] * max(0, cnt - C['push_threshold']))     # pushing: less from the 6th kill of the same pilot a day
    pts = RT.R.get('ship_points', {}).get(ship, {}).get('points', 1)
    return {'ep': int(C['ep_points'] * pts * f), 'honor': int(C['honor_points'] * pts * f)}


def bot(w, n):
    """A bot ship's kill reward to the hero (bot.ship.was_killed -> player_combat.on_kill)."""
    from bot import society as T
    b = n.bot
    ship = ((b.k.get('gear') or {}).get('ship')) or T.known_profile(b).ship()['lootId']
    return pilot(w, T.known_profile(b), ship, bot_company=b.company, bot_id=n.id)


def rewards(w, uid):
    """The selected unit's kill reward to the hero: {currency: amount} (only those to show), {} nothing to show, None no ship (no line)."""
    n = w.npcs.get(uid)
    if n is not None:
        if not n.alive:
            return None
        r = bot(w, n) if n.bot is not None else alien(w, n)
    else:
        o = w.player(uid)
        if o is None:
            return None
        r = pilot(w, o.p, o.p.ship()['lootId'], hid=o.hid)
    return r or {}


def line(uid, r):
    return ('LegacyModule', {'message': TAG + '%d|%s' % (int(uid), '|'.join('' if r.get(k) is None else str(int(r[k])) for k in KEYS))})


def line_for(w, uid):
    """-> the line for the hero's selection of uid, or None (no ship; a failure is logged and never stops the selection)."""
    try:
        r = rewards(w, uid)
    except Exception as e:
        w.log('   target rewards: %s: %r' % (uid, e))
        return None
    return None if r is None else line(uid, r)
