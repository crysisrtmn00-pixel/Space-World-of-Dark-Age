"""Old text protocol (left over from the Flash era; LegacyModule {message}): helpers for building and parsing.

Dispatch in the client: belgeler/istemci/eski_protokol.md (tools/il2cpp/client_map.py). Server to client "0|<key>|...":
  0|LM|ST|<type>|...   gain/loot log: EP|<gain>|<total>|<level>, HON, CRE, URI (<gain>|<total>), BAT/ROK (ammo), LOT
                    (item, count) - BoxCollectResponseAssemblyHelper
  0|A|STM|<key>|...  localized on-screen message (loadfull, jumplevelfalse|%!|<level>, config_change_failed_time, ...);
                    the client only shows flashres keys. For the others (resource_system_inc ...) 0|A|CSTM|<key>|-1
                    (searches all resources): legacy() turns a parameterless STM that is not in flashres into this (live test H24)
  0|A|ACG|<achievement>_<level>|<count>  achievement earned effect and window
  0|A|SLA|0|<user>  collecting beam; 0|A|C|<credits>|<uridium>  money
  0|n|t|<user>|<title id>|<title>  title over the ship; 0|n|LSH|<target>|<attacker>  laser line;
  0|n|e|... / 0|n|INV|... / 0|n|d|...  ship appearance, invisibility, drone string; 0|S|CFG|<n>  config; 0|v|<attacker>|<target>|H|...  rocket;
  0|l  exit (the connection closes)
Client to server (save and logs): S|CFG|<n>|<user>|<key> (config switch), i|<id> (ask about an unknown entity),
LF|c and JCPU|GET (at every login; the real server does not reply).
"""

import json, os

MODULE = 'LegacyModule'
_FLASHRES = []                    # data/flashres_keys.json (tools/stm_keys.py); if the file is missing no translation is done


def flashres():
    if _FLASHRES == []:
        p = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'data', 'flashres_keys.json')
        _FLASHRES[:] = [set(json.load(open(p, encoding='utf8'))['keys']) if os.path.exists(p) else None]
    return _FLASHRES[0]


def legacy(text):
    """Command from ready text: legacy('0|A|STM|loadfull'). A parameterless STM that is not in flashres -> 0|A|CSTM|<key>|-1.
    A gain line keeps its whole gain here (merge_reward_lines adds them up); split_gain cuts it for the client when it is sent."""
    if text.startswith('0|A|STM|') and text.count('|') == 3:
        keys = flashres()
        if keys is not None and text[8:] not in keys:
            text = '0|A|CSTM|%s|-1' % text[8:]
    return (MODULE, {'message': text})


GAIN_LINES = ('0|LM|ST|CRE|', '0|LM|ST|URI|', '0|LM|ST|EP|', '0|LM|ST|HON|')
# the client reads the gain of a credits / uridium line as SafeInt (32-bit; a bigger one parses as 0 and shows "0 ... deducted"), the total
# as SafeLong; an EP / honor line's gain goes into the text as it is (BoxCollectResponseAssemblyHelper, 1.1.119): only these two are cut
GAIN_SPLIT = ('0|LM|ST|CRE|', '0|LM|ST|URI|')
GAIN_MAX = 2 ** 31 - 1
GAIN_LINES_MOST = 5


def split_gain(text, whole=False):
    """A credits / uridium gain line (0|LM|ST|CRE / URI | gain | total) whose gain is over 2^31-1 -> up to GAIN_LINES_MOST lines whose
    gains add up to it and whose totals run up to the line's total (user request 2026-11-28 "везде убери макс лимит в 2.14 лярда": one
    line showed 2,147,483,647 for a bigger gain); a gain beyond 5 lines' worth: the last line carries the rest, cut at 2^31-1 (the total,
    which the HUD shows, stays exact). whole: the client's plugin prints a bigger gain itself (BigNumbers.cs told the server "BIG|1"): the
    line goes whole. Any other text -> [text]."""
    if whole or not text.startswith(GAIN_SPLIT):
        return [text]
    p = text.split('|')
    try:
        gain, total = int(p[4]), int(p[5])
    except (IndexError, ValueError):
        return [text]
    if gain <= GAIN_MAX:
        return [text]
    out, left = [], gain
    while left > 0 and len(out) < GAIN_LINES_MOST:
        n = min(left, GAIN_MAX)
        left -= n
        q = list(p)
        q[4], q[5] = str(n), str(total - max(0, left) if len(out) < GAIN_LINES_MOST - 1 else total)
        out.append('|'.join(q))
    return out


def msg(*parts):
    """A "0|..." command from parts: msg('A', 'STM', 'loadfull') -> 0|A|STM|loadfull."""
    return legacy('|'.join(['0'] + [str(p) for p in parts]))


def loot_kind(loot):
    """The item type of a 0|LM|ST line: BAT laser, RL rocket launcher (save: RL|ammunition_rocketlauncher_eco-10|7), ROK rocket ammo,
    the rest LOT; each has its own text in the client."""
    if loot.startswith('ammunition_laser_'):
        return 'BAT'
    if loot.startswith('ammunition_rocketlauncher_'):
        return 'RL'
    return 'ROK' if loot.startswith('ammunition_rocket_') else 'LOT'


# a LOT line takes its text from the item's client category (log_msg_gather_<category>_s/_p): the categories of these mines (acm, empm) have
# none and the log line was empty (user report 2026-11-07); the client's mine loot line is dead code (LM|ST|MIN is the mine explosion), so
# the mine text with its code (the client's items_<lootId>_code)
UNTEXTED_MINES = {'ammunition_mine_acm-01': 'ACM-1', 'ammunition_mine_empm-01': 'EMP-M01'}


def loot_line(loot, n):
    """The log line of n items received (LegacyModule)."""
    code = UNTEXTED_MINES.get(loot)
    if code:
        return msg('A', 'STM', 'log_msg_gather_mine_%s' % ('s' if n == 1 else 'p'), '%COUNT%', n, '%TYPE%', code)
    return legacy('0|LM|ST|%s|%s|%d' % (loot_kind(loot), loot, n))


# The log line of collected ores (LMCollectResourcesCommand: "Collected:" and one "<count> <ore>" row per ore; the command does nothing
# else in the client). The client names each ore from Ore's own list of ten names indexed by the type value (EventLmCollectResources.Run,
# client 1.1.120: ore_prometium, _endurium, _terbium, _xenomit, _prometid, _duranium, _promerium, _seprom, _palladium, _osmium), which
# matches OreType only for 0-8. Osmium (28) is past the list's end: the handler threw ArgumentOutOfRangeException, the whole line was lost
# (the other ores of the same box too) and Il2CppInterop logged the exception with its stack trace (2026-12-13; before the log window's
# hook the client wrote "Business handler failed for LMCollectResourcesCommand" to its own log). It came with every Osmium that went
# through these lines: auction lots won (settled at login and at every round's end), packages, Assembly and event rewards, the cargo box
# of a destroyed OSM-R01 reactor. Such an ore gets its item line instead (LOT: the client's log_msg_gather_* text with the item's name,
# as Palladium's extra loot already does); the cargo itself comes with AttributeOreCountUpdateCommand as before.
LM_ORE_TYPES = frozenset(range(9))


def ore_log(counts, loot_of):
    """{ore type: count} -> the log messages: one LMCollectResourcesCommand with the types the client can name (in type order), then a
    LOT line for each other type (Osmium). loot_of(type) -> the ore's loot id (a type without one gets no line)."""
    rows = sorted((int(t), int(c)) for t, c in counts.items() if c > 0)
    named = [{'_': 'OreCountModule', 'oreType': {'_': 'OreTypeModule', 'typeValue': t}, 'count': c} for t, c in rows if t in LM_ORE_TYPES]
    out = [('LMCollectResourcesCommand', {'priorityMode': {'_': 'LogMessengerPriorityModule', 'priorityModeValue': 0},
                                          'contentList': named})] if named else []
    for t, c in rows:
        loot = None if t in LM_ORE_TYPES else loot_of(t)
        if loot:
            out.append(loot_line(loot, c))
    return out


def stm(key, *args):
    """Localized on-screen message: stm('jumplevelfalse', '%!', 2) -> 0|A|STM|jumplevelfalse|%!|2."""
    return msg('A', 'STM', key, *args)


def parse(fields):
    """From the client's LegacyModule fields -> (key, parts): 'S|CFG|2|...' -> ('S|CFG', [..]), 'i|533' -> ('i', ['i', '533'])."""
    parts = (fields or {}).get('message', '').split('|')
    key = '|'.join(parts[:2]) if parts and parts[0] == 'S' and len(parts) > 1 else parts[0] if parts else ''
    return key, parts


def text(m):
    """The text of a LegacyModule command (None if it is not one) - for tests and the log."""
    return m[1].get('message') if m and m[0] == MODULE else None
