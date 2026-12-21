"""Item upgrades and Disassembly (roadmap stage 6; data data/client_items.json <- tools/il2cpp/client_data.py).

The client's own data: 18 upgrade classes (upgrade_upgrade-class0 ... class10, drone, cbs; class2-erebus since 1.1.120) and 8 Disassembly classes; each class's
items and the time and cost of each level (ABR, credits/uridium, at some levels Diametrion, Indoctrine Oil/Accelerator). The item's
"upgradable" property gives the bonus per level (LF-3 damage 0.5%, SG3N-B02 shield 1%, Iris's shield 1% and damage 0.4% ...).
The level starts at 0 in the protocol (the client shows 1; all items in the save have upgradeLevel 0); at most the class's level count (16 or
20 are shown). Bonus = level x percent (LINEAR_CALCULATION).

Assembly window (the AssemblyRecipeContentModule in the save has 17 upgrade_ and 8 disassemble_ recipes; requests come from the client's code):
  AssemblyBuildRequest {recipeLootId upgrade_..., targetItemId (item or drone id), amount (target level, from 0)}: costs are
      spent, the timer runs -> AssemblyRecipeStatusUpdateCommand {targetItemId, Build (buildAmount is also the target level)}
  AssemblyCollectRequest / CollectAll / Skip {recipeLootId, targetItemId}: when the time is up the level rises (InventoryItemModule.upgradeLevel;
      for a drone SingleDroneEquipmentMsg damage/shieldUpgradeLevel); if equipped, damage/shield are recomputed
  DisassemblyRequest {recipeLootId disassemble_..., itemId}: an unequipped item is taken apart (a never-upgraded one too since 2026-12-18,
      setting disassembly_plain); the fee of its level is paid, the returns are given back (dis_table below; the client's text: "Do you
      want to disassemble this item?" / "You cannot disassemble an equipped item.")
In the profile: upgrade_level {itemId: level}; for a drone the record field "upgrade"; running upgrades assembly.upgrade {"recipe|target": ...}.
Upgrade Hour (items.json upgrade_hour): in that hour upgrades cost 25% less uridium; a HUD message when it starts.
Old upgrade system (panel: legacy_upgrade, user request 2026-10-31): the 2013-2019 Skylab > Tech Factory > Item Upgrading
is not in the Unity client (only its texts remain: resource_itemUpgradeSystem); the Assembly's Upgrade tab does the same upgrades with
uridium only. Price: the old system's 100% success-chance cost (board-en "Upgrading Cost Charts", topic 12614: 3,905 to level 2,
+435 per level, 104,250 U. in total up to 16; all uridium items are the same), 17-20 with the same increase. Items that used to take credits (class0: LF-1,
MP-1, SG3N-A01, Flax) a quarter (today's ABRs are ~1/4 of class2's); CBS modules with their old totals (inner modules Hull/Deflector
402,750, outer modules 268,500). Multiplier: legacy_upgrade_price. The client shows the cost from its own recipe: the panel writes legacy_table()
to the client's BepInEx/openorbit/legacy_upgrade.json, and the plugin's LegacyUpgrade patch turns the recipes into uridium.
"""
import json, os, time

import inventory as INV
import game_data as DATA
import settings as SET
import event_calendar as CAL
import ranks as RT

HERE = os.path.dirname(os.path.abspath(__file__))
D = DATA.raw('client_items.json')             # + the active client's new items (client_catalog.py)
UP, DIS, ITEMS = D['upgrades'], D['disassembly'], D['items']
CLIENT_LEVELS = {k: c['levels'] for k, c in UP.items()}        # the client's own rows (15 / 19): the skip cost (jump_to) comes from them
CURRENCY = {'credits': 'currency_credits', 'uridium': 'currency_uridium'}
I32 = 2147483647


def table_rows(t):
    """Item upgrades (user request 2026-11-27; data/upgrade_levels.json, World Editor > Upgrades) -> {class: rows}:
    max_level - 1 steps per class (the game shows the protocol's level + 1: 30 = 29 steps); step n costs n x price in the class's currency
    plus n x each material, takes n x time_sec; the skip cost is the client's row of that step (beyond its last row: the last one, scaled).
    No 32-bit cap (user request 2026-11-27: "что бы макс число небыло 2.14 лярда"): the client keeps a recipe part's amount in an int
    (BuildPart.Ammount), so the plugin's recipe holds at most I32 per step while its have / need cells (CostCells.cs) show the real amount,
    and the server charges the real amount. Before, every step was capped at I32 here."""
    steps = max(1, min(int(t.get('max_level', 30)), 100) - 1)
    out = {}
    for k, own in CLIENT_LEVELS.items():
        spec = (t.get('classes') or {}).get(k)
        if not spec:
            out[k] = own
            continue
        rows = []
        for n in range(1, steps + 1):
            cost = {}
            price = int(spec.get('price', 0) or 0) * n
            if price > 0:
                cost[CURRENCY.get(spec.get('currency'), 'currency_uridium')] = price
            for loot, a in spec.get('materials') or []:
                if int(a) > 0:
                    cost[str(loot)] = cost.get(str(loot), 0) + int(a) * n
            i = min(n, len(own))
            jump = {l: max(1, int(round(v * n / float(i)))) for l, v in (own[i - 1].get('jump_to') or {}).items()} if own else {}
            rows.append({'level': n, 'duration_sec': int(spec.get('time_sec', 0) or 0) * n, 'cost': cost, 'jump_to': jump})
        out[k] = rows
    return out


def load_table():
    import game_data as GD
    try:
        return GD.load('upgrade_levels.json')
    except (OSError, ValueError):
        return {}


TABLE = load_table()
for _k, _rows in table_rows(TABLE).items():
    UP[_k]['levels'] = _rows
# items the client's own classes leave out (upgrade_levels.json extra_items; user requests 2026-12-05: UGS-HP01, first with the best
# shield generators in class2, then like LF-5 in class6): the server upgrades them with the class; the plugin adds them to the client's
# recipe (LegacyUpgrade.cs)
for _k, _extra in (TABLE.get('extra_items') or {}).items():
    if _k in UP:
        UP[_k]['items'] = list(UP[_k]['items']) + [str(_l) for _l in _extra if str(_l) not in UP[_k]['items'] and str(_l) in ITEMS]
INGREDIENTS = {loot for groups in (UP, DIS) for recipe in groups.values() for level in recipe['levels']
               for costs in (level.get('cost', {}), level.get('jump_to', {})) for loot in costs}
UP_OF = {loot: k for k, c in UP.items() for loot in c['items']}
DIS_OF = {loot: k for k, c in DIS.items() for loot in c['items']}
HOUR = json.load(open(os.path.join(HERE, 'data', 'items.json'), encoding='utf8'))['upgrade_hour']
LASER, SHIELD, ROCKET = 'LASER_DAMAGE_UPGRADE', 'GENERATOR_SHIELD_UPGRADE', 'ROCKETLAUNCHER_DAMAGE_UPGRADE'
DRONE_DAMAGE, DRONE_SHIELD = 'DRONE_DAMAGE_UPGRADE', 'DRONE_SHIELD_UPGRADE'
# the level badge of a hangar item (HangarShipEquipmentInventoryItem.UpgradeLevel, "key,displayed level"): the client
# (UINewHangarSystem.SetTypeIdentification) shows the badge when there is a row in the list and takes the text from TooltipPreparerFactory.ReturnItemLevelNum
# (the first of the keys in this order whose value is greater than 1); in the tooltip "Damage level" / "Shield level". When the list is empty the level field
# does not show the badge: upgraded items used to appear without a level
BADGE = {LASER: 'damageUpgradeLevel', ROCKET: 'damageUpgradeLevel', SHIELD: 'shieldUpgradeLevel',
         'CANNON_DAMAGE_UPGRADE': 'cannonDamageUpgradeLevel', 'CANNON_DEF_UPGRADE': 'cannonDefUpgradeLevel',
         'DRIVE_DAMAGE_UPGRADE': 'driveDamageUpgradeLevel', 'DRIVE_DEF_UPGRADE': 'driveDefUpgradeLevel'}


OLD_FIRST, OLD_INCREASE = 3905, 435
OLD_RATIO = {'upgrade_upgrade-class0': 0.25, 'upgrade_upgrade-class0-drone': 0.25,
             'upgrade_upgrade-class3-cbs': 268500 / 104250.0, 'upgrade_upgrade-class4-cbs': 402750 / 104250.0}


def legacy_step(k, i, m):
    """The old system's uridium for step i (from 0) of upgrade class k at price multiplier m."""
    return int(round((OLD_FIRST + OLD_INCREASE * i) * OLD_RATIO.get(k, 1.0) * m))


def legacy_table(is_open=None, multiplier=None):
    """The old system's uridium cost per level {class: [U. per row]} ({} if off); the panel writes it to the client too."""
    if not (SET.get('legacy_upgrade') if is_open is None else is_open):
        return {}
    m = SET.multiplier('legacy_upgrade_price') if multiplier is None else multiplier
    return {k: [legacy_step(k, i, m) for i in range(len(c['levels']))] for k, c in UP.items()}


def row_cost(key, i):
    """Cost of row i (from 0) of the upgrade class: if the old system is on, uridium only, otherwise the client's materials."""
    if SET.get('legacy_upgrade'):
        n = legacy_table()[key][i]
        return {'currency_uridium': n} if n > 0 else {}
    return {loot: a for loot, a in UP[key]['levels'][i]['cost'].items() if a > 0}


def mod(name, **f):
    f['_'] = name
    return f


def max_level(loot):
    k = UP_OF.get(loot)
    return len(UP[k]['levels']) if k else 0


def item_level(p, iid):
    return int(p.d.get('upgrade_level', {}).get(str(iid), 0))


def badge(loot, level):
    """Rows of the hangar badge: if upgraded, "key,level + 1" for each bonus type of the item (level 1 has no badge in the client)."""
    return ['%s,%d' % (BADGE[u['type']], level + 1) for u in ITEMS.get(loot, {}).get('upgrade', []) if u['type'] in BADGE] if level else []


def paid_parts(p, iid):
    """What the item's upgrades cost -> (charged, unsure) {loot: amount}. charged: what the upgrades took (since 2026-12-19 Upgrade.build
    records the charge: Upgrade Hour, Premium and Shop Discount applied, nothing under Free Assembly). unsure: levels whose charge is not
    known, at the rows' price: a record written before (it holds the rows' price whatever was charged), an upgrade started before and
    collected after, levels without a record (set in the panel, older saves: the rows' price with the current settings). A record above the
    item's level (lowered in the panel) is left out: all levels are unsure then."""
    k = UP_OF.get(p.d['items'].get(str(iid), ''))
    lv = item_level(p, iid) if k else 0
    rec = p.d.get('upgrade_paid', {}).get(str(iid))
    charged, unsure, start = {}, {}, 0
    if rec and rec['levels'] <= lv:
        start = rec['levels']
        if 'unsure' in rec:
            charged, unsure = dict(rec['cost']), dict(rec['unsure'])
        else:
            unsure = dict(rec['cost'])
    for i in range(start, lv):
        for loot, a in row_cost(k, i).items():
            unsure[loot] = unsure.get(loot, 0) + a
    return charged, unsure


def spent(p, iid):
    """Materials spent on the item's upgrades; recycling and Synthesis pay a share of them back (particle.upgrade_returns): what the upgrades
    charged, plus the unsure part (paid_parts) unless Free Assembly is on (upgrades cost nothing then, and as in the Disassembly's returns,
    dis_table, none of it comes back). Review 2026-12-19: free and discounted upgrades were paid back at the rows' full price (a C-Helios
    upgraded to level 10 under Free Assembly gave 880,000 U back when recycled; an Upgrade Hour upgrade gave back more than it cost)."""
    out, unsure = paid_parts(p, iid)
    if not SET.get('assembly_free'):
        for loot, a in unsure.items():
            out[loot] = out.get(loot, 0) + a
    return out


def busy(p, tid, drone=False):
    """An upgrade (running or waiting to be collected) targets this item/drone: it must not be sold, synthesised or disassembled meanwhile, or the
    payment is lost."""
    return any(k.endswith('|%d' % int(tid)) and ('-drone' in k) == drone for k in p.d.get('assembly', {}).get('upgrade', {}))


def factor(loot, level, kind):
    """Upgrade bonus multiplier: 1 + level x percent (1 if the item has no bonus of that type)."""
    if not level:
        return 1.0
    for u in ITEMS.get(loot, {}).get('upgrade', []):
        if u['type'] == kind:
            return 1 + level * u['percent'] / 100.0
    return 1.0


def drone_level(x):
    return int(x.get('upgrade', 0))


def bonus_hour(now=None):
    """The uridium discount (0.25) if Upgrade Hour is running, otherwise 0 (event_calendar.py: upgrade_hour, in local time)."""
    return HOUR['discount'] if CAL.is_active('upgrade_hour', now) else 0.0


# ------------------------------------------------------------ Disassembly returns
# User report 2026-12-18 (the Assembly window's «Разборка» tab: «Нет предметов»): the client lists only upgraded, unequipped items of its 8
# Disassembly classes (DisassemblyTypeModel.IsVisibleTarget: an upgradable item, UpgradeLevel > 0, not equipped) and the user had upgraded
# none. With disassembly_plain (on by default) the plugin (Disassembly.cs) lists never-upgraded ones too. What an item gives back and costs
# (dis_table; the panel writes the same table to the client's BepInEx/openorbit/disassembly.json, so the window shows these numbers):
#   item part    half of the resources (resource_*) of the item's own Assembly recipe in the world, rounded down (an always usable recipe
#                first); items without one have none
#   level 0      the item part + the class's first material in the client's own data (1 ABR, 2 ABR for drives and lenses, 450 Plasmatic
#                Equalization Plates, 9 Neutron Shards); no fee
#   level L > 0  the item part + the client's own row L (its fee in credits / uridium and its material back; above its last row the last
#                row) + disassembly_refund % of what the world's upgrades of the item's class cost up to level L (the old system's uridium
#                while that is on). Above 45 % the discounts that can meet on an upgrade (Upgrade Hour 25 %, Premium 5 %, Shop Discount 25 %)
#                would let upgrading and disassembling earn uridium.
# The same loot in the fee and the returns is netted, as the client does (TargetItemRecipeModel.JoinBuildParts adds parts of one loot).
# Free Assembly: no fee and no refund share (its upgrades cost nothing). upgrade_levels.json extra_items (UGS-HP01 with LF-5's class) belong
# to the Disassembly class of the same number.
DIS_NO_SOURCE = {'resource_collectable_flower-token'}     # as assembly.NO_SOURCE: recipes with a material that has no source are hidden
DIS_TEST = 'recipe_recipe-test'
DIS_MAX = 5000            # items one «Разобрать все» request takes at most (Upgrade.disassemble count)


def dis_up_class(key):
    """The upgrade class of a Disassembly class (disassemble_disassemble-class6 -> upgrade_upgrade-class6)."""
    return 'upgrade_upgrade-' + key.split('disassemble_disassemble-', 1)[-1]


def recipe_part(loot, recipes):
    """Half of the resources of the item's own Assembly recipe, rounded down ({} without one): an always usable recipe first, then one in
    the save's list, then by id; test recipes and ones with a material that has no source are left out."""
    found = [(k, r) for k, r in (recipes or {}).items() if (r.get('result') or {}).get(loot) and not k.startswith(DIS_TEST)
             and not set(r.get('parts') or {}) & DIS_NO_SOURCE]
    if not found:
        return {}
    k, r = min(found, key=lambda kr: (kr[1].get('usage') != 'ALWAYS_USABLE', 'recorded' not in kr[1], kr[0]))
    n = max(1, int(r['result'][loot]))
    out = {l: int(a) // (2 * n) for l, a in r['parts'].items() if l.startswith('resource_') and l in ITEMS}      # the client knows it
    return {l: a for l, a in sorted(out.items()) if a > 0}


# Uridium items (user request 2026-12-20, shot 50: «добавления всех уриковых предметов в разборке»): every item the shop sells for uridium
# that the player holds as an item instance (ship slot items: CPUs, robots, ship upgrades, speed generator, OS-L ...; drone and P.E.T.
# designs, P.E.T. gears and protocols; shop.slot_of / loose_item) can be disassembled, not only the client's own 8 classes' items.
#   class        the Disassembly class of its upgrade class's number when there is one (OS-L: upgrade class5 -> disassemble class5),
#                otherwise DIS_URI_HOME (class2, the uridium class: its never-upgraded row gives back 1 ABR, like LF-4 / SG3N-B02). The
#                client draws one item type per target loot, whatever the class (DisassemblyComponentSystem.AddTypes), so the class only
#                picks the row; the plugin adds the loot to that recipe's Targets (Disassembly.cs, as for the world's extra items).
#   uridium      disassembly_uri_share % (default 10) of its uridium price in the shop (the world's price, x the uridium shop price
#                multiplier), on top of the class row and its recipe part, for every uridium item (the 8 classes' own uridium items too:
#                LF-3, SG3N-B02, GL-Omega ...). P.E.T. gears / protocols by their level-1 price. Under 70 %: the shop sells for uridium
#                with at most 30 % off (Premium 5 % + Shop Discount 25 %), so buying and disassembling never earns uridium.
DIS_URI_HOME = 'disassemble_disassemble-class2'


def uri_prices(catalog, products=None):
    """{loot: uridium price} of the items sold for uridium that are item instances: catalog = shop.catalog() ({category: [{lootId, price,
    currency ('C' | 'U')} ...]}), products = the world's shop.json products (price / currency / category: a product the world added; one
    taken off sale keeps its price: the pilot may still hold it). Drones (not items: drone records) and ships are not in it."""
    import shop as SHP
    rows = {}
    for its in (catalog or {}).values():
        for it in its:
            rows.setdefault(it['lootId'], (it.get('currency'), it.get('price')))
    for loot, w in (products or {}).items():
        if w.get('price') is not None and (loot in rows or w.get('category')):
            rows[loot] = (w.get('currency') or (rows[loot][0] if loot in rows else 'U'), w['price'])
    out = {}
    for loot, (cur, price) in rows.items():
        try:
            price = float(price or 0)
        except (TypeError, ValueError):
            continue
        if cur == 'U' and price > 0 and loot in ITEMS and loot not in SHP.DRONES and (SHP.slot_of(loot) or SHP.loose_item(loot)) \
                and not SHP.RS.is_item(loot):            # Xeno Resonators: their own recycling recipe (resonator.py)
            out[loot] = int(price)
    return {l: v for l, v in sorted(out.items()) if v > 0}


def dis_home(loot):
    """The Disassembly class an item that is not in one of the client's 8 classes joins (see above) -> (class, plain_only). plain_only: the
    item has an upgrade class without a Disassembly class of its own (Helios / Nidhogg / Indra cannons and MR shields: class9, Erebus /
    Ouroboros: class2-*): class2's rows would refund class2's upgrade costs, not its own, so it is taken apart only while never upgraded
    (dis_cost refuses it above level 0; the plugin does not list it then)."""
    up = next((k for k, c in UP.items() if loot in c.get('items', [])), None)
    if up and up.startswith('upgrade_upgrade-'):
        k = 'disassemble_disassemble-' + up[len('upgrade_upgrade-'):]
        if k in DIS:
            return k, False
    return DIS_URI_HOME, bool(up)


def dis_table(up_rows, recipes, legacy=False, legacy_price=1.0, free=False, refund=40, plain=True, extra=None, uri=None, uri_share=10,
              uri_mult=1.0):
    """The Disassembly tab's numbers -> {'plain': bool, 'classes': {class: {'rows': [[level, [[loot, n] ...]] ...], 'items': {loot: [[loot,
    n] ...]}, 'targets': [loot ...]}}}: n < 0 is given back, n > 0 is the fee; an item at a level gets the row plus its own part (summed by
    loot). up_rows: the upgrade classes' rows ({class: UP levels}); recipes: the world's Assembly recipes; extra: upgrade_levels.json
    extra_items; uri: uri_prices() (the uridium items: they join a class's targets, uri_share % of price x uri_mult comes back). The server
    (dis_cost) and the panel (worlds.write_disassembly -> the plugin) use the same table."""
    # Free Assembly: the upgrades cost nothing (Upgrade.cost), so no share of them comes back: a free LF-3 upgrade to level 10 taken apart
    # paid 47,322,000 credits (23,450 uridium in the old system) out of nothing (review 2026-12-19)
    share = 0.0 if free else max(0.0, float(refund or 0)) / 100.0
    uri = {str(l): int(v) for l, v in (uri or {}).items()}
    ushare = max(0.0, float(uri_share or 0)) / 100.0 * max(0.0, float(uri_mult or 0))
    taken = {l for c in DIS.values() for l in c['items']}
    extras = {}
    for key, c in DIS.items():
        extras[key] = [str(l) for l in (extra or {}).get(dis_up_class(key), []) if str(l) not in taken and str(l) in ITEMS]
        taken |= set(extras[key])
    joins, plain_only = {}, {}
    for loot in sorted(uri):
        if loot not in taken and loot in ITEMS:
            k, only = dis_home(loot)
            joins.setdefault(k, []).append(loot)
            if only:
                plain_only.setdefault(k, []).append(loot)
            taken.add(loot)
    out = {}
    for key, c in DIS.items():
        up = dis_up_class(key)
        steps = up_rows.get(up) or []
        own = sorted(c['levels'], key=lambda r: r['level'])
        rows, paid = [], {}
        if plain:
            rows.append([0, [[l, a] for l, a in (own[0]['cost'] if own else {}).items() if a < 0]])
        for lv in range(1, len(steps) + 1):
            for l, a in (({'currency_uridium': legacy_step(up, lv - 1, legacy_price)} if legacy else
                          {l: a for l, a in steps[lv - 1]['cost'].items() if a > 0})).items():
                if a > 0:
                    paid[l] = paid.get(l, 0) + a
            row = next((r for r in reversed(own) if r['level'] <= lv), None)
            total = {}
            for l, a in ((row or {}).get('cost') or {}).items():
                if a < 0 or not free:
                    total[l] = total.get(l, 0) + a
            for l, a in sorted(paid.items()):
                if int(a * share) > 0 and (l.startswith('currency_') or l in ITEMS):     # a loot the client can draw
                    total[l] = total.get(l, 0) - int(a * share)
            rows.append([lv, [[l, a] for l, a in total.items() if a]])
        more = extras[key] + joins.get(key, [])
        items = {}
        for loot in list(c['items']) + more:
            part = recipe_part(loot, recipes)
            u = int(uri.get(loot, 0) * ushare)
            if u > 0:
                part['currency_uridium'] = part.get('currency_uridium', 0) + u
            if part:
                items[loot] = [[l, -a] for l, a in part.items()]
        out[key] = {'rows': rows, 'items': items, 'targets': more, 'plain_only': plain_only.get(key, [])}
    return {'plain': bool(plain), 'classes': out}


def dis_options(get):
    """dis_table's settings from a getter (the server's settings.get; the panel reads the save's settings file)."""
    sub = SET.SUB.get(('shop_price', 'uridium'))
    return dict(legacy=bool(get('legacy_upgrade')), legacy_price=float(get('legacy_upgrade_price')), free=bool(get('assembly_free')),
                refund=float(get('disassembly_refund')), plain=bool(get('disassembly_plain')),
                uri_share=float(get('disassembly_uri_share')),
                uri_mult=float(get('shop_price')) * (float(get(sub)) if sub else 1.0))       # the uridium price the shop asks (SET.multiplier)


_DIS_TABLES = {}
_URI = {}


def std_catalog():
    """The shop's standard catalog (shop.catalog over the save's or the shareable responses.json; as bot/catalog.py), read once."""
    if 'c' not in _URI:
        import paths as PTH
        import shop as SHP
        p = PTH.template('responses.json') if 'responses.json' in PTH.TEMPLATES else os.path.join(HERE, 'data', 'responses.json')
        y = {}
        if p and os.path.exists(p):
            with open(p, encoding='utf8') as f:
                y = json.load(f)
        _URI['c'] = SHP.catalog(y)
    return _URI['c']


def server_uri_prices():
    """uri_prices with this server's world shop (fixed while it runs)."""
    if 'u' not in _URI:
        import shop as SHP
        _URI['u'] = uri_prices(std_catalog(), SHP.WORLD_SHOP)
    return _URI['u']


def server_dis_table():
    """dis_table with this server's world (UP levels, assembly recipes, shop prices: fixed while it runs) and the save's current settings (a
    table per settings, ~30 ms to build)."""
    import assembly as ASM
    o = dis_options(SET.get)
    key = tuple(sorted(o.items()))
    if key not in _DIS_TABLES:
        _DIS_TABLES.clear()
        _DIS_TABLES[key] = dis_table({k: c['levels'] for k, c in UP.items()}, ASM.T, extra=TABLE.get('extra_items'), uri=server_uri_prices(),
                                     **o)
    return _DIS_TABLES[key]


def dis_items(key, table=None):
    """The items of a Disassembly class (the client's own and the world's extra ones)."""
    t = (table or server_dis_table())['classes'].get(key) or {}
    return list(DIS.get(key, {}).get('items', [])) + list(t.get('targets', []))


def dis_cost(key, loot, level, table=None):
    """(fee, back) {loot: amount} of disassembling loot at upgrade level `level` (protocol, from 0) with class key, or None when that level
    has no row (never upgraded while disassembly_plain is off). Above the table's top level (an item upgraded before max_level was lowered):
    the top row."""
    c = (table or server_dis_table())['classes'].get(key)
    rows = {lv: parts for lv, parts in (c or {}).get('rows', [])}
    if not rows or (level not in rows and level <= 0) or (level > 0 and loot in (c.get('plain_only') or [])):
        return None
    if level not in rows:
        level = max(rows)
    total = {}
    for l, a in rows[level] + (c.get('items') or {}).get(loot, []):
        total[l] = total.get(l, 0) + a
    return {l: a for l, a in total.items() if a > 0}, {l: -a for l, a in total.items() if a < 0}


class Upgrade:
    def __init__(self, profile, log=print):
        self.p, self.log = profile, log
        self.m = None                 # shop (inventory/currency update, speed/shield; binds the session)
        self.send = None
        self.refresh = None           # Assembly's recipe list (so the panel is redrawn when the time is up; H61)
        self.hour_on = bool(bonus_hour())
        self.old = self.old_key()       # when the old system's settings change, the recipe list again (tick)
        self.old_at = None

    @property
    def st(self):
        return self.p.d.setdefault('assembly', {}).setdefault('upgrade', {})

    # ------------------------------------------------------------ targets
    def target(self, key, tid):
        """(type, lootId, record) or None: an item ('item', loot, iid) or a drone ('drone', loot, record)."""
        loot = self.p.d['items'].get(str(tid))
        if loot:
            return 'item', loot, int(tid)
        x = next((d for d in self.p.d.get('drones', []) if d['uid'] == int(tid or 0)), None)
        if x and '-drone' in key:
            return 'drone', x['lootId'], x
        cbs = getattr(self.m, 'cbs', None)
        m = cbs.st['modules'].get(str(tid)) if cbs and '-cbs' in key and not cbs.where(tid) else None
        if m:
            return 'module', m['loot'], (int(tid), m)          # Clan Battle Station module (when not equipped; shop.module_items)
        return None

    def level_of(self, kind, ref):
        if kind == 'module':
            return int(ref[1].get('level', 0))
        return drone_level(ref) if kind == 'drone' else item_level(self.p, ref)

    def set_level(self, kind, ref, n):
        with self.p.lock:
            if kind == 'drone':
                ref['upgrade'] = n
            elif kind == 'module':                       # HP and shield to the new level's maximum (cbs.mx)
                ref[1]['level'] = n
                ref[1]['hp'], ref[1]['shield'] = self.m.cbs.mx(ref[1])
            else:
                self.p.d.setdefault('upgrade_level', {})[str(ref)] = n
            self.p.dirty = True

    # ------------------------------------------------------------ window
    def status(self, key, tid, now=None):
        now = now or time.time()
        b = self.st.get('%s|%d' % (key, int(tid or 0)))
        if b:
            if now < b['end_time']:
                return mod('AssemblyRecipeBuildStatusModule', buildAmount=b['level'], remainingTimeMillis=int((b['end_time'] - now) * 1000),
                           prevBuildCount=0)
            return mod('AssemblyRecipeReadyToCollectStatusModule', prevBuildCount=0, buildAmount=b['level'])
        return mod('AssemblyRecipeAvailableStatusModule', currentBuildCount=0, isNew=False)

    def update(self, key, tid=0, now=None):
        return ('AssemblyRecipeStatusUpdateCommand', dict(targetItemId=int(tid or 0), status=self.status(key, tid, now), lootId=key))

    def recipes(self, now=None):
        """To the login list: each class once (no target) and running/ready upgrades with their targets."""
        out = [mod('AssemblyRecipeModule', recipeLootId=k, targetItemId=0, type=mod('AssemblyRecipeRegularTypeModule'),
                   status=self.status(k, 0, now)) for k in list(UP) + list(DIS)]
        for key_type in sorted(self.st):
            k, t = key_type.split('|')
            out.append(mod('AssemblyRecipeModule', recipeLootId=k, targetItemId=int(t), type=mod('AssemblyRecipeRegularTypeModule'),
                           status=self.status(k, t, now)))
        return out

    # ------------------------------------------------------------ upgrade
    def cost(self, key, cur, n, now=None):
        """n levels from level cur: the sum of the costs and the time (Upgrade Hour uridium 25%, Premium 5% less; in the old system
        uridium only)."""
        rows = UP[key]['levels'][cur:cur + n]
        need = {}
        for i in range(cur, cur + len(rows)):
            for loot, a in row_cost(key, i).items():
                need[loot] = need.get(loot, 0) + a
        # discounts by the client's calculation (DiscountComponentSystem.GetAmountWithDiscount; live 2026-11-01): Upgrade Hour and
        # UserInventoryModule.activePremiumDiscount (Premium 5% + Shop Discount, shop.discount) are added, uridium is rounded down,
        # credits have no discount (LF-3 316 U. -> Premium 300, + Upgrade Hour 221). Before, only Upgrade Hour was taken, rounded up:
        # the window showed 300 with Premium while 316 was charged
        pct = int(round((bonus_hour(now) + (self.m.discount() if self.m else 0.0)) * 100))
        if pct and need.get('currency_uridium'):
            need['currency_uridium'] = need['currency_uridium'] * max(0, 100 - pct) // 100
        return {} if SET.get('assembly_free') else need, SET.duration(sum(r['duration_sec'] for r in rows), 'upgrade')            # panel: cooldown

    def build(self, f, now=None):
        now = now or time.time()
        key, tid = f.get('recipeLootId', ''), int(f.get('targetItemId') or 0)
        t = self.target(key, tid)
        if key not in UP or not t or t[1] not in UP[key]['items']:
            self.log('   no upgrade: %s target %s' % (key, tid))
            return [self.update(key, tid, now)] if key in UP else []
        kind, loot, ref = t
        if '%s|%d' % (key, tid) in self.st:
            return [self.update(key, tid, now)]
        cur = self.level_of(kind, ref)
        if cur >= len(UP[key]['levels']):
            self.log('   upgrade: %s is at the top level' % loot)
            return [self.update(key, tid, now)]
        # amount is the target level (from 0): the client sends one less than the level on the counter (UpgradeViewSystem/UISingularityDriveSystem
        # .HandleBuildClicked) and also counts the running upgrade's buildAmount as the target (CollectSteps(current, buildAmount)). It used to be
        # taken as a count: the same when starting from 0, then extra levels, time and cost came out (live test H60)
        target = min(int(f.get('amount') if f.get('amount') is not None else cur + 1), len(UP[key]['levels']))
        n = target - cur
        if n < 1:
            self.log('   upgrade: target level %d is not greater than the current (%d) (%s)' % (target, cur, loot))
            return [self.update(key, tid, now)]
        need, secs = self.cost(key, cur, n, now)
        miss = INV.missing(self.p, need)
        if miss:
            self.log('   upgrade: not enough materials %s (missing %s)' % (loot, miss))
            return [self.update(key, tid, now)]
        removed = INV.spend(self.p, need, reason='buy_SPECIAL', detail=key)
        # 'charged': what this upgrade took (discounts applied, nothing under Free Assembly); recycling and Synthesis pay a share of it back
        # (spent), even if the old system or Free Assembly is switched meanwhile. Until 2026-12-19 'paid' held the rows' full price whatever
        # was charged, so free upgrades were paid back (review)
        with self.p.lock:
            self.st['%s|%d' % (key, tid)] = dict(count=n, end_time=now + secs, target=tid, level=cur + n, charged=dict(need))
            self.p.dirty = True
        self.log('   upgrade started: %s %d -> %d (%d s, %s)' % (loot, cur, cur + n, secs, need))
        return INV.update_msgs(self.m, self.p, list(need), removed) + [self.update(key, tid, now)]

    def collect(self, f, now=None):
        now = now or time.time()
        key = f.get('recipeLootId') or f.get('lootId') or ''
        tid = int(f.get('targetItemId') or f.get('targetId') or 0)
        b = self.st.get('%s|%d' % (key, tid))
        if not b or now < b['end_time']:
            return [self.update(key, tid, now)] if key in UP else []
        t = self.target(key, tid)
        with self.p.lock:
            del self.st['%s|%d' % (key, tid)]
            self.p.dirty = True
        if not t:
            return [self.update(key, tid, now)]
        kind, loot, ref = t
        if kind == 'item' and ('charged' in b or 'paid' in b):
            # the record (paid_parts): cost = what the upgrades charged, unsure = the rows' price of the levels whose charge is not known
            # (an older record, levels without one, an upgrade started before 2026-12-19: its 'paid' is the rows' price)
            charged, unsure = paid_parts(self.p, ref)
            add, part = (b['charged'], charged) if 'charged' in b else (b['paid'], unsure)
            for l, a in add.items():
                part[l] = part.get(l, 0) + a
            with self.p.lock:
                self.p.d.setdefault('upgrade_paid', {})[str(ref)] = dict(levels=b['level'], cost=charged, unsure=unsure)
        self.set_level(kind, ref, b['level'])
        self.p.ach('upgrade', item=loot, level=b['level'])
        RT.note(self.p, 'upgraded_item', loot, b['level'])     # logbook: log_message_upgrade_finished (%item% from info, %level%)
        self.log('   upgrade finished: %s level %d' % (loot, b['level']))
        return self.item_msgs(kind, loot, ref) + [self.update(key, tid, now)]

    def item_msgs(self, kind, loot, ref):
        """Item/drone whose level changed: inventory and hangar update, speed/shield/damage if equipped."""
        if not self.m:
            return []
        self.p.sync_equipment()
        if kind == 'drone':
            return [self.m.drone_item(ref), self.m.equipment_cmd()] + self.m.apply_stats()     # its level in Assembly too
        if kind == 'module':
            return [self.m.module_item(*ref)]
        hm = self.p.hangar_map()
        msgs = [self.m.inv_item(ref, loot, 1, hm.get(ref, 0)), self.m.pack([self.m.hangar_item(ref, loot, 1, hm.get(ref, 0))])]
        import particle as PC
        if PC.restabilizable(loot):
            import ship_module as GM
            msgs.append(GM.list_cmd(self.p))               # the cannon's level and the upgrade refund are in Restabilize (H70)
        if loot in PC.DRIVES or loot in PC.LENSES:
            # at levels 5/10/15/20 a sub-attribute unlocks: the Update window's Stats slots come from the list (live test H62: at level 5 the slot
            # stayed "LV: 5 Unlock" and the attribute only arrived at the next login)
            msgs.append(PC.lock_list_cmd(self.p))
        if ref in hm:
            msgs += [self.m.equipment_cmd()] + self.m.apply_stats()
        return msgs

    def skip_cost(self, key, b, now=None):
        """Cost of skipping the time: the sum of the levels' skip costs (the client's data, Isochronate) x the remaining-time ratio, rounded. The client
        (TargetItemRecipeModel.GetSkipIngredients, UpgradeSkipListItem.UpdatePercentage) shows it with the same calculation; before, 1 uridium per remaining
        minute was charged while the window showed Isochronate (live test H58)."""
        now = time.time() if now is None else now
        rows = UP[key]['levels'][b['level'] - b['count']:b['level']]
        total = SET.duration(sum(r['duration_sec'] for r in rows), 'upgrade') or 1
        frac = min(1.0, max(0.0, (b['end_time'] - now) / total))
        need = {}
        for r in rows:
            for loot, a in r.get('jump_to', {}).items():
                need[loot] = need.get(loot, 0) + a
        return {} if SET.get('assembly_free') else {loot: max(1, int(a * frac + 0.5)) for loot, a in need.items()}

    def skip(self, f, now=None):
        now = now or time.time()
        key, tid = f.get('recipeLootId', ''), int(f.get('targetItemId') or 0)
        b = self.st.get('%s|%d' % (key, tid))
        if not b or now >= b['end_time']:
            return [self.update(key, tid, now)] if key in UP else []
        need = self.skip_cost(key, b, now)
        miss = INV.missing(self.p, need)
        if miss:
            self.log('   upgrade could not be skipped: %s missing %s' % (key, miss))
            return [self.update(key, tid, now)]
        removed = INV.spend(self.p, need, reason='buy_SPECIAL', detail=key)
        with self.p.lock:
            b['end_time'] = now
            self.p.dirty = True
        self.log('   upgrade skipped: %s target %d (%s)' % (key, tid, need))
        return INV.update_msgs(self.m, self.p, list(need), removed) + [self.update(key, tid, now)]

    # ------------------------------------------------------------ Disassembly
    def disassemble(self, f, now=None, count=1):
        """DisassemblyRequest {recipeLootId, itemId} from the Disassembly tab (the client sends it after its own confirmation and waits for
        no answer: it shows its button again after 1.5 s; the item's InventoryItemRemovedCommand redraws the list). Returns and fee: dis_cost.
        No AssemblyRecipeStatusUpdateCommand: one with the item as target made the client keep a recipe model per disassembled item
        (DisassemblyComponentSystem.HandleRecipeAdded -> UpgradeTypeModel.AddState).
        count > 1: the plugin's «Разобрать все (N)» (user request 2026-12-20, shot 50: «мульти разборка нужна»; LegacyModule DISA, see
        disassemble_many): the chosen item and up to count - 1 more of the same kind at the same upgrade level that may be disassembled
        (unequipped, no upgrade running, not rented: inventory.free_items), all in this one request: the fee x n is paid at once (n cut to
        what the fee allows), the items are taken out under the profile lock (an id that is gone is not paid for: its fee comes back), the
        returns x the items taken come in one reward line per loot."""
        key, iid = f.get('recipeLootId', ''), int(f.get('itemId') or 0)
        loot = self.p.d['items'].get(str(iid))
        import resonator as RS
        if key == RS.RECYCLE_RECIPE and self.m:            # 1.1.119 Xeno Resonator window: recycled into Xeno-Tech Fragments
            return RS.recycle(self.m, iid) if count <= 1 else []
        table = server_dis_table()
        if key not in DIS or not loot or loot not in dis_items(key, table):
            self.log('   no Disassembly: %s item %s' % (key, iid))
            return []
        if busy(self.p, iid):
            self.log('   no Disassembly: item %s is being upgraded' % iid)               # forum 150401
            return []
        if iid in self.p.equipped_ids():
            from legacy_protocol import legacy
            return [legacy('0|A|STM|msg_cannot_disassemble_equipped_item')]
        if iid in INV.on_loan(self.p)[1]:                  # Astral's rented items: the run's end deletes them
            self.log('   no Disassembly: %s is rented (Astral)' % loot)
            return []
        lv = item_level(self.p, iid)
        cost = dis_cost(key, loot, lv, table)
        if cost is None:
            self.log('   Disassembly: %s level %d cannot be disassembled (never-upgraded items off: disassembly_plain; or an upgraded plain-only item)' % (loot, lv))
            return []
        fee, back = cost
        ids = [iid]
        if count > 1:
            ids += [i for i in INV.free_items(self.p, loot) if i != iid and item_level(self.p, i) == lv][:min(int(count), DIS_MAX) - 1]
        n = len(ids)
        for l, a in fee.items():                           # as many as the fee allows (the chosen one first)
            if a > 0:
                n = min(n, INV.count(self.p, l) // a)
        if n < 1:
            self.log('   Disassembly: not enough for the fee %s' % fee)
            return []
        ids = ids[:n]
        paid = {l: a * n for l, a in fee.items()}
        removed = INV.spend(self.p, paid, reason='buy_SPECIAL', detail=key)
        if removed is None:
            self.log('   Disassembly: not enough for the fee %s' % paid)
            return []
        gone = []
        with self.p.lock:
            for i in ids:
                if self.p.d['items'].get(str(i)) == loot:
                    del self.p.d['items'][str(i)]
                    INV.forget(self.p, i)                  # upgrade, payment, module/particle records go with it (as on a sale)
                    gone.append(i)
            self.p.dirty = True
        msgs = INV.update_msgs(self.m, self.p, list(fee), gone)
        k = len(gone)
        for l, a in fee.items():                           # an id that vanished meanwhile: its fee back
            if a * (n - k) > 0:
                msgs += self.give(l, a * (n - k))
        for l, a in back.items():
            if a * k > 0:
                msgs += self.give(l, a * k)
        self.log('   Disassembly: %d x %s (level %d) disassembled, fee %s each, back %s each' % (k, loot, lv, fee, back))
        if k:
            RT.note(self.p, 'disassembled_item', loot, lv)      # logbook: log_message_disassembly_finished (%item% from info), once
        return msgs

    def disassemble_many(self, parts):
        """The plugin's «Разобрать все (N)» button (Disassembly.cs, 2026-12-20): LegacyModule DISA|<recipeLootId>|<itemId>|<N>, N = how many
        of that kind and level the tab showed (at most that many are taken, never more than DIS_MAX)."""
        try:
            key, iid, n = parts[1], int(parts[2]), int(parts[3])
        except (IndexError, ValueError):
            return []
        return self.disassemble({'recipeLootId': key, 'itemId': iid}, count=max(1, n))

    def give(self, loot, n):
        """A return: through the shop's reward path (money, resource counters and the client's log line); without a shop into the profile."""
        if self.m:
            return self.m.reward(loot, n) or []
        if loot in ('currency_credits', 'currency_uridium'):
            with self.p.lock:
                f = loot.split('_', 1)[1]
                self.p.d['pilot'][f] = self.p.d['pilot'].get(f, 0) + n
                self.p.dirty = True
        else:
            self.p.add_resource(loot, n)
        return []

    # ------------------------------------------------------------ requests
    def handles(self, name, f):
        key = f.get('recipeLootId') or ''
        if name == 'DisassemblyRequest':
            return True
        return name in ('AssemblyBuildRequest', 'AssemblyCollectRequest', 'AssemblySkipRequest') and key in UP

    def handle(self, name, f):
        if name == 'DisassemblyRequest':
            return self.disassemble(f)
        return {'AssemblyBuildRequest': self.build, 'AssemblyCollectRequest': self.collect, 'AssemblySkipRequest': self.skip}[name](f)

    def discount_msgs(self, now=None):
        """The discount on the client's upgrade costs (UserInventoryModule.activeHappyUpgradeDiscount, percent; the client's
        DiscountComponentSystem.UpdateFromServer): without it the window shows the full uridium while the server charged 25% less (live test H40).
        The module also carries the inventory list: the full list so the client's item counters are not erased (the shop's login counters)."""
        if not self.m:
            return []
        items = [f['item'] for n, f in self.m.count_msgs()]
        self.m.sent_discount = (round(bonus_hour(now), 4), round(self.m.discount(), 4))
        return [('UserInventoryModule', dict(activePremiumDiscount=int(round(self.m.discount() * 100)),
                                             activeRebateSubDiscount=0, inventoryItemModules=items,
                                             activeHappyUpgradeDiscount=int(round(bonus_hour(now) * 100))))]

    @staticmethod
    def old_key():
        return bool(SET.get('legacy_upgrade')), SET.multiplier('legacy_upgrade_price')

    def tick(self, now):
        # When the old system is turned on/off while the game is open, or its price changes: the client's recipe models cache the cost (on switching from on
        # to off the window kept showing uridium, live 2026-11-01); when the recipe list is sent again the models
        # are rebuilt. After 2 s: the plugin checks the cost file the panel writes at most once a second
        k = self.old_key()
        if k != self.old:
            self.old, self.old_at = k, now + 2.0
        if self.old_at and now >= self.old_at:
            self.old_at = None
            self.log('   old upgrade system: %s, price x%g' % ('on' if k[0] else 'off', k[1]))
            if self.send and self.refresh:
                self.send([self.refresh()])
        on = bool(bonus_hour(now))
        if on != self.hour_on:
            self.hour_on = on
            self.log('   Upgrade Hour %s' % ('started' if on else 'finished'))
            if self.send:
                from legacy_protocol import legacy
                msgs = [legacy('0|A|STM|bn_upgradeBounsHour_content')] if on else []     # "%25 uridyum indirimi" (the client's text)
                self.send(msgs + self.discount_msgs(now))
        # a Shop Discount or Premium starting or ending while the game is open (an auction win, a login reward, its end): the client prices
        # upgrades with the discount it was last given (live 2026-12-05: a Shop Discount won at the auction a second after the login, the
        # Upgrade tab showed 104,595 U. with 5% while the server charged 77,070 with 30%)
        sent = getattr(self.m, 'sent_discount', None) if self.m else None
        if sent is not None and self.send and (round(bonus_hour(now), 4), round(self.m.discount(), 4)) != sent:
            self.log('   upgrade discount for the client: %s -> %s%%' % (int(round(sent[1] * 100)), int(round(self.m.discount() * 100))))
            self.send(self.discount_msgs(now))
        done = [k for k, b in self.st.items() if not b.get('notified') and now >= b['end_time']]
        for k in done:
            with self.p.lock:
                self.st[k]['notified'] = True
                self.p.dirty = True
        if done and self.send:
            self.send([self.update(k.split('|')[0], int(k.split('|')[1]), now) for k in done] + ([self.refresh()] if self.refresh else []))
