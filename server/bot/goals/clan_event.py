"""Clan event (2026-12-19): the bot joined a clan mate's private Demaner Escort / Pirate Raid map (bot/clan_event.py drafts it; never chosen
by the brain). On the instance it fires at the event's enemies (the nearest one, kept until it dies) and otherwise flies beside the hero.
It ends when the run is over or the bot is out of it; manager.bot_tick then sends it home like a finished match."""
import math
import sys

from ..brain import Goal, target


def _portal():
    return sys.modules.get('clan_portal')


@target
class ClanEvent(Goal):
    name = 'clan_event'
    permission = 'clan'
    min_sec = 3600

    def eligible(self, bot, b):
        return False                       # only bot/clan_event.py drafts a bot

    def concrete(self, bot, g, w, now):
        CP = _portal()
        if CP is None or not CP.is_instance(w):
            return False
        from .. import ship as BS
        enemies = [n for n in CP.targets(w, now) if n.alive]
        if enemies:
            keep = next((n for n in enemies if n.id == g.target), None)
            if keep is None:
                gx, gy = g.mover.pos(now)
                keep = min(enemies, key=lambda n: math.hypot(n.mover.pos(now)[0] - gx, n.mover.pos(now)[1] - gy))
                g.target = keep.id
            BS.approach(w, g, keep.mover.pos(now), now)
            return True
        if g.target is not None and g.target not in w.npcs:
            g.target = None
        if w.hero_dead:
            return True                    # waits where it is: the run has lives, the pilot comes back through the portal
        hx, hy = w.hero_pos(now)
        nx, ny = g.mover.pos(now)
        if math.hypot(hx - nx, hy - ny) > 500:
            BS._go_to(w, g, hx + bot.r.uniform(-250, 250), hy + bot.r.uniform(-250, 250), now)
        return True

    def finished(self, bot, b):
        # the run is over or the bot is out of it, off the instance map, or past the draft's longest hold: manager.bot_tick sends it home
        CP = _portal()
        m = bot.plan.get('map')
        if (CP is None or CP.run_of(bot.uid) is None or (m is not None and int(bot.game_map) != int(m))
                or b.now - bot.goal_start > bot.plan.get('min', self.min_sec)):
            bot.plan['finished'] = True
        return bot.plan.get('finished', False)
