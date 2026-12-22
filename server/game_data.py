"""Game data and worlds (World Editor): data/<file> + the selected world's patches to that file.

World: the change layer created in the panel's World Editor (save/worlds/<id>.json). Servers take it from the OO_WORLD environment
variable (panel/processes.py); if missing, the standard world (data/ as it is). Format:
  {"name": …, "patches": {"npc.json": {"/types/84": {...}, "/maps/5/npc": [...]}, "shop": {"/products/<lootId>": {...}}}}
Patch: JSON Pointer (RFC 6901) -> full value (replacement at the entity level); {"$delete": true} deletes. A path without a parent is skipped.
Virtual files (SANAL): content with no counterpart in data/, defined only by the world (the price and sale of shop products).
Modules call load() on import: the world is chosen when the game starts. While the game is running only changes to LIVE files are applied
(refresh: re-read when the file changes; game.watch_world refreshes the shop and the auction); the others when the server restarts.
Standard library only (the panel uses it too).
"""
import copy, json, os

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, 'data')
DELETE = '$delete'
VIRTUAL = {'shop': {'products': {}}}      # shop.py: {lootId: {price, currency ('C' | 'U'), on_sale}}
LIVE = ('shop', 'social.json', 'tickets.json')   # applied while the game is running: shop prices and sales, auction lots, the VIP pack list
_WORLD = None
_MTIME = None                            # modification time of the world file that was read
_SKIPPED = []                            # patches that could not be applied (file, path): for the log


def world():
    """The selected world (OO_WORLD) or {} (standard). The standard one if it cannot be read."""
    global _WORLD, _MTIME
    if _WORLD is None:
        p, _WORLD = os.environ.get('OO_WORLD'), {}
        try:
            if p:
                _MTIME = os.path.getmtime(p)
                with open(p, encoding='utf8') as fh:
                    _WORLD = json.load(fh)
        except (OSError, ValueError):
            pass
        if not isinstance(_WORLD, dict):
            _WORLD = {}
    return _WORLD


def refresh():
    """Re-reads the world file if it changed after being read -> the LIVE files that changed (empty if none)."""
    global _WORLD
    p = os.environ.get('OO_WORLD')
    if not p or _WORLD is None:
        return []
    try:
        t = os.path.getmtime(p)
    except OSError:
        return []
    if t == _MTIME:
        return []
    old = (_WORLD.get('patches') or {})
    _WORLD = None
    new_ = (world().get('patches') or {})
    return [d for d in LIVE if old.get(d) != new_.get(d)]


def path_parts(route):
    """'/a/b~1c' -> ['a', 'b/c'] (JSON Pointer)."""
    return [p.replace('~1', '/').replace('~0', '~') for p in route.split('/')[1:]]


def build_path(*parts):
    return ''.join('/' + str(p).replace('~', '~0').replace('/', '~1') for p in parts)


def apply(data, patches, file=''):
    """Applies the patches over the data (in place); the number applied. In a list parent the part is the index."""
    n = 0
    for route, value in (patches or {}).items():
        part = path_parts(route)
        if not part:
            continue
        parent = data
        try:
            for p in part[:-1]:
                parent = parent[int(p)] if isinstance(parent, list) else parent[p]
            last = part[-1]
            remove = isinstance(value, dict) and value.get(DELETE)
            if isinstance(parent, list):
                i = int(last)
                if remove:
                    del parent[i]
                elif i == len(parent):
                    parent.append(copy.deepcopy(value))
                else:
                    parent[i] = copy.deepcopy(value)
            elif isinstance(parent, dict):
                if remove:
                    parent.pop(last, None)
                else:
                    parent[last] = copy.deepcopy(value)
            else:
                raise TypeError(type(parent).__name__)
            n += 1
        except (KeyError, IndexError, ValueError, TypeError):
            _SKIPPED.append((file, route))
    if file == 'recipes.json' and n:
        ammo_limits(data)
    if file == 'items.json' and n:
        gear_level4(data)
    return n


def raw(file):
    """Its state in the standard world (without patches). client_items.json, items.json and particle.json also hold the items the active
    game client has and the server did not know (client_catalog.py: a newer client's ammunition, equipment, ships, designs ...)."""
    if file in VIRTUAL:
        return copy.deepcopy(VIRTUAL[file])
    with open(os.path.join(DATA, file), encoding='utf8') as fh:
        d = json.load(fh)
    if file in ('client_items.json', 'items.json', 'particle.json'):
        import client_catalog as CC
        try:
            CC.merge(file, d, CC.additions())
        except Exception as e:                 # a client scan must never stop the game or the panel
            _SKIPPED.append((file, 'client items: %s' % e))
    if file == 'recipes.json':
        add_recipes(d)
    if file == 'items.json':
        gear_level4(d)
    return d


def gear_level4(d):
    """Every P.E.T. gear with shop levels has a 4th one, the shop's "3X" (user 2026-12-21: "не у всех механизмах пет 4 уровень", then
    "нету 4 уровня редактирование": also in the World Editor, and a world's own 3-level lists): its price is level 3's x 4/3 (to a thousand,
    as G-AL1 37,500 -> 50,000) and each value list goes one more step the way it went from level 2 to 3 (a cooldown at least half of level
    3's, a share at most 95%). Lists that already have 4 values stay."""
    gears = ((d.get('pet') or {}).get('gears') or {}) if isinstance(d, dict) else {}
    for g in gears.values():
        pr = g.get('price') if isinstance(g, dict) else None
        if not isinstance(pr, list) or len(pr) < 3 or not pr[2]:
            continue
        if len(pr) == 3:
            g['price'] = pr + [int(round(pr[2] * 4 / 3 / 1000.0)) * 1000]
        for k, v in list(g.items()):
            if k == 'price' or not isinstance(v, list) or len(v) != 3 or not all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in v):
                continue
            nxt = v[2] + (v[2] - v[1])
            if v[2] < v[1]:                                     # going down (cooldowns)
                nxt = max(v[2] * 0.5, nxt)
            elif all(0 < x < 1 for x in v):                     # shares
                nxt = min(0.95, nxt)
            g[k] = v + [round(nxt, 4) if isinstance(v[2], float) or not float(nxt).is_integer() else int(nxt)]
    return d


ADDED_RECIPES = 'recipes_added.json'


def add_recipes(d):
    """Our recipes on spare client recipe ids (data/recipes_added.json, tools/recipes_added.py; user request 2026-12-20 "добавь все
    боеприпасы"): each replaces its slot's own client recipe (a Flower Token or test recipe the game never shows); the slot's id, level and
    visibility stay the client's. Marked 'added' and 'shown' (always in the window); the plugin writes them into the client
    (panel/worlds.recipe_overrides -> AssemblyRecipes.cs)."""
    try:
        with open(os.path.join(DATA, ADDED_RECIPES), encoding='utf8') as fh:
            add = json.load(fh).get('recipes') or {}
    except (OSError, ValueError):
        return d
    rs = d.get('recipes') or {}
    for k, r in add.items():
        if k in rs and isinstance(r, dict):
            base = rs[k]
            rs[k] = dict({x: base[x] for x in ('visibility', 'level') if x in base}, **r, added=True, shown=True)
    ammo_limits(d)
    return d


def ammo_limits(d):
    """Every recipe builds up to AMMO_MAX at once (user 2026-12-21 "поставь на все боеприпасы в сборке" 999 in "Most in one build", then
    "макс на все 999" for all recipes): a recipe without its own limit that may be built any time; marked 'ammo_max' so the plugin gets it too.
    Also after a world's patches (apply; user screenshot 2026-12-21: ELS-B03, changed in the World Editor without a limit, showed 0/0 and the
    server let one be built at a time)."""
    rs = d.get('recipes') or {}
    own = _client_max()
    for k, r in rs.items():
        res = r.get('result') if isinstance(r, dict) else None
        # (2026-12-21, user screenshot of the Scrapium recipe: "макс на все 999") every recipe, not only ammunition, also one whose
        # limit is the client's own (1 ...); a limit the world set to another number stays
        if res and r.get('usage', 'ALWAYS_USABLE') == 'ALWAYS_USABLE' and (not r.get('max_count') or r.get('max_count') == own.get(k)):
            r['max_count'] = AMMO_MAX
            r['stackable'] = True
            r['ammo_max'] = True
    return d


AMMO_MAX = 999
_CLIENT_MAX = None


def _client_max():
    """{recipe: the client's own max_count} from data/recipes.json as it is (before our recipes and limits)."""
    global _CLIENT_MAX
    if _CLIENT_MAX is None:
        try:
            with open(os.path.join(DATA, 'recipes.json'), encoding='utf8') as fh:
                _CLIENT_MAX = {k: r.get('max_count') for k, r in (json.load(fh).get('recipes') or {}).items() if isinstance(r, dict)}
        except (OSError, ValueError):
            _CLIENT_MAX = {}
    return _CLIENT_MAX


def load(file, patches=None):
    """data/<file> + the world's (the selected world's if not given) patches to that file."""
    d = raw(file)
    apply(d, (world().get('patches') or {}).get(file) if patches is None else patches, file)
    return d


def summary():
    """Log line: the selected world's name, the patch count and the skipped ones; the active client's new items (client_catalog.py)."""
    w = world()
    out = 'world: standard' if not w else 'world: %s (%d changes%s)' % (
        w.get('name') or '?', sum(len(v or {}) for v in (w.get('patches') or {}).values()), ', skipped: %s' % _SKIPPED if _SKIPPED else '')
    try:
        import client_catalog as CC
        a = CC.additions()
        if a.get('error') or a.get('new'):
            out += '; client %s: %s' % (a.get('version') or '?', a['error'] if a.get('error') else '%d new items (%s)' % (
                len(a['new']), ', '.join(sorted(a['new'])[:8]) + (' ...' if len(a['new']) > 8 else '')))
    except Exception as e:                     # the log line never stops the start
        out += '; client items: %s' % e
    return out
