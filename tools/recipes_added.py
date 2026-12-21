"""Writes server/data/recipes_added.json: an Assembly recipe for every ammunition of the game that has none in the window (user request
2026-12-20, World Editor Assembly screenshot: "добавь все боеприпасы и возможность добавить все что захочу в список").

The client knows only its own recipe ids (the server sends ids, the window draws materials / result / time from the client's item data),
so an added recipe sits on a SPARE client recipe id ("slot"): one the game never shows (the 51 Flower Token recipes, whose material has no
source, and the 31 test recipes). The plugin (AssemblyRecipes.cs) writes our materials, result, time and limits into that id, and the
window draws the result's icon and name (RecipesListItem.SetItemData uses AssemblyRecipeModel.FirstOutPutItem). game_data.raw puts these
recipes over the slots' own client data, so the server, the panel and the plugin all see them as standard recipes.

Which ammunition: every item of client_items.json with class AmmunitionType (laser ammo, rockets, rocket-launcher ammo, mines, special
ammo, slugs, spools, fireworks) except the aliens' own (NPC_*, HITAC_BLAST, MINE_PIRATE_MAPS) that has no recipe in the window yet
(a recipe only during an event, only while a draft is owned, or hidden counts as none).

Materials (a simple rule, no official recipe exists): the result's value V = client selling price x amount per build; the materials are
the four Assembly ores worth 4 x V at their own selling prices (the existing UCB-100 recipe is close to that: 50 Scrapium, 50 Boltrum,
10 Prismatium per 1,000), split by kind:
  laser ammo, slugs, spools    1,000 per build  Scrapium 50 %, Mucosum 30 %, Boltrum 20 %
  rockets, launcher rockets      100 per build  Boltrum 50 %, Scrapium 30 %, Prismatium 20 %
  mines, special ammo, fireworks  10 per build  Prismatium 40 %, Mucosum 30 %, Boltrum 30 %
each at least 1; no selling price -> laser 5, rocket 50, others 250 credits. 5 s per build (like every ammunition recipe of the
client), unlimited, several at once.

Slots: first a slot whose client recipe already makes that ammunition (Flower Token ACM-01 ...), then the other Flower Token slots, then
test recipes; never one the client shows only while owned (ONLY_WHEN_OWNED). The rest stay free for the World Editor's "New recipe".
Run:  python tools/recipes_added.py           (rewrites server/data/recipes_added.json; running it again changes nothing)
      python tools/recipes_added.py --check   (prints the plan only)
"""
import json, os, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'server')
DATA = os.path.join(ROOT, 'data')
OUT = os.path.join(DATA, 'recipes_added.json')
FLOWER = 'resource_collectable_flower-token'
TEST = 'recipe_recipe-test'
NPC_TYPES = ('NPC_', 'HITAC', 'MINE_PIRATE_MAPS')
ORES = {'scrapium': 'resource_collectable_scrapium', 'mucosum': 'resource_collectable_mucosum', 'boltrum': 'resource_collectable_boltrum',
        'prismatium': 'resource_collectable_prismatium'}
KINDS = {  # kind: (amount per build, fallback selling price, ore shares)
    'laser': (1000, 5, (('scrapium', .5), ('mucosum', .3), ('boltrum', .2))),
    'rocket': (100, 50, (('boltrum', .5), ('scrapium', .3), ('prismatium', .2))),
    'other': (10, 250, (('prismatium', .4), ('mucosum', .3), ('boltrum', .3))),
}
VALUE = 4


def kind(loot):
    k = loot.split('_')[1]
    return 'laser' if k in ('laser', 'slug', 'spool') else 'rocket' if k in ('rocket', 'rocketlauncher') else 'other'


def recipe_for(loot, items):
    n, fallback, shares = KINDS[kind(loot)]
    v = (items[loot].get('selling') or fallback) * n * VALUE
    parts = {ORES[o]: max(1, int(round(v * s / items[ORES[o]]['selling']))) for o, s in shares}
    return {'usage': 'ALWAYS_USABLE', 'max_count': None, 'scale': 1.0, 'stackable': True, 'duration_sec': 5, 'parts': parts,
            'result': {loot: n}}


def in_window():
    """Ammunition that has a recipe in the window of the standard world now (without the recipes this tool adds)."""
    sys.path.insert(0, ROOT)
    sys.path.insert(0, os.path.join(ROOT, 'panel'))
    import worlds as W
    return {l for x in W.assembly(W.STANDARD)['recipes'] if x['where'] == 'list' and not x.get('added') for l in x['result']}


def plan():
    items = json.load(open(os.path.join(DATA, 'client_items.json'), encoding='utf8'))['items']
    client = json.load(open(os.path.join(DATA, 'recipes.json'), encoding='utf8'))['recipes']
    covered = in_window()
    ammo = sorted(l for l, v in items.items() if l.startswith('ammunition_') and v.get('class_name') == 'AmmunitionType'
                  and not str(v.get('type', '')).startswith(NPC_TYPES) and l not in covered)
    spare = [k for k, r in client.items() if (k.startswith(TEST) or FLOWER in r['parts']) and 'recorded' not in r
             and r['visibility'] != 'ONLY_WHEN_OWNED']
    order = lambda k: (not k.startswith('recipe_blueprint-flower'), k)
    free = sorted(spare, key=order)
    out = {}
    for loot in ammo:                                   # a slot that already makes it: same icon in the client before the plugin writes
        same = next((k for k in free if loot in client[k]['result']), None)
        if same:
            out[same] = recipe_for(loot, items)
            free.remove(same)
    for loot in ammo:
        if any(loot in r['result'] for r in out.values()):
            continue
        if not free:
            raise SystemExit('no spare client recipe left for ' + loot)
        out[free.pop(0)] = recipe_for(loot, items)
    return out, free, ammo


def main():
    out, free, ammo = plan()
    doc = {'_description': 'Recipes this server adds on spare client recipe ids (tools/recipes_added.py; user request 2026-12-20: every '
                           'ammunition craftable in the Assembly window). game_data.raw puts each over its slot in recipes.json; the plugin '
                           'writes it into the client (AssemblyRecipes.cs). %d ammunition, %d spare ids left for the World Editor.'
                           % (len(out), len(free)),
           'recipes': dict(sorted(out.items()))}
    text = json.dumps(doc, ensure_ascii=False, indent=1) + '\n'
    if '--check' in sys.argv:
        for k, r in sorted(out.items()):
            print(k, r['result'], r['parts'])
        print('%d ammunition without a recipe in the window, %d slots used, %d left' % (len(ammo), len(out), len(free)))
        return
    with open(OUT, 'w', encoding='utf8', newline='\n') as fh:
        fh.write(text)
    print('%s: %d recipes, %d spare ids left' % (OUT, len(out), len(free)))


if __name__ == '__main__':
    main()
