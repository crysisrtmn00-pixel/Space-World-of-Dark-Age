"""The rewards of the clan event portals, editable per world (user request 2026-12-19: "в панели возможность редактирования наград для
порта событий"). Every member of the clan gets them once when a run is completed (clan_portal.py pays the human pilot, the bots get theirs
through bot.clan_event.reward_clan_bots).

A row: {'id': <item lootId | currency_credits | currency_uridium | currency_experience | currency_honour | currency_euro | ship_random>,
        'amount': int >= 1, 'chance': 0..1}
  currency_euro  the bonus-box euro (jackpot) in WHOLE euros; paid as shop.JACKPOT_LOOT 'currency_jackpot' x 100 cents (roll, pay_id)
  ship_random    one of PIRATE_SHIPS the pilot does not own yet (none when he owns all of them); amount is always 1
Each row is paid on its own with its chance (1.0 = always).

Storage: the world's patches of the virtual file 'clan_events' (no file in data/; the World Editor's Events section, "Clan events"):
  patches['clan_events']['/demaner/rewards'] = [rows], patches['clan_events']['/pirate/rewards'] = [rows]
so the world's data is {'demaner': {'rewards': [...]}, 'pirate': {'rewards': [...]}}. rows() reads the world on every call
(game_data.world(), re-read by game.watch_world when the world file changes), so a change reaches the running game at once.
Standard library only (the panel imports it too).
"""
import copy, json, os, random, re

import game_data as GD

KEYS = ('demaner', 'pirate')
FILE = 'clan_events'                     # the virtual data file of the world's patches
ROUTE = '/%s/rewards'
SHIP_RANDOM = 'ship_random'
EURO = 'currency_euro'
JACKPOT = 'currency_jackpot'             # shop.JACKPOT_LOOT: what shop.Shop.reward pays the euro as (cents)
CURRENCIES = ('currency_credits', 'currency_uridium', 'currency_experience', 'currency_honour', EURO)
SPECIAL = CURRENCIES + (SHIP_RANDOM,)
# the Pirate Raid's ships (clan_bonus.PIRATE_SHIPS; copied so the panel does not import the clan modules)
PIRATE_SHIPS = ('ship_g-vanquisher', 'ship_g-sovereign', 'ship_g-peacemaker')
MAX_ROWS = 30
AMOUNT_MAX = 10 ** 15                    # worlds.BIG: the most of an amount the server keeps
ID_RE = re.compile(r'^[a-z0-9][a-z0-9_.+-]{1,80}$')

# the standard rewards per member. Pirate Raid = the original (clan_bonus.PIRATE_REWARD + PIRATE_ITEMS + one ship the pilot does not
# own). the original Demaner Escort paid only the aliens' own rewards (no completion reward); now that every member is paid on completion,
# the standard is a quarter of the Pirate Raid's currencies and log disks (no shield, no ship)
DEFAULTS = {
    'pirate': [
        {'id': 'currency_experience', 'amount': 250000000, 'chance': 1.0},
        {'id': 'currency_honour', 'amount': 1000000, 'chance': 1.0},
        {'id': 'currency_credits', 'amount': 250000000, 'chance': 1.0},
        {'id': 'currency_uridium', 'amount': 500000, 'chance': 1.0},
        {'id': 'resource_logfile', 'amount': 5000, 'chance': 1.0},
        {'id': 'equipment_generator_shield_sg3n-b03', 'amount': 1, 'chance': 0.35},
        {'id': SHIP_RANDOM, 'amount': 1, 'chance': 1.0},
    ],
    'demaner': [
        {'id': 'currency_experience', 'amount': 62500000, 'chance': 1.0},
        {'id': 'currency_honour', 'amount': 250000, 'chance': 1.0},
        {'id': 'currency_credits', 'amount': 62500000, 'chance': 1.0},
        {'id': 'currency_uridium', 'amount': 125000, 'chance': 1.0},
        {'id': 'resource_logfile', 'amount': 1250, 'chance': 1.0},
    ],
}


def standard():
    """The standard data of the virtual file: {'demaner': {'rewards': rows}, 'pirate': {'rewards': rows}} (a copy)."""
    return {k: {'rewards': copy.deepcopy(DEFAULTS[k])} for k in KEYS}


def clean_row(r):
    """One row -> the clean row; ValueError when it does not fit."""
    if not isinstance(r, dict):
        raise ValueError('row')
    i = r.get('id')
    if i == JACKPOT:                         # the editor's picker gives the jackpot's id: it is the euro
        i = EURO
    if not isinstance(i, str) or not ID_RE.match(i):
        raise ValueError('id')
    try:
        n = int(round(float(r.get('amount', 1))))
        c = float(r.get('chance', 1.0))
    except (TypeError, ValueError, OverflowError):
        raise ValueError('number')
    if c != c:                               # NaN
        raise ValueError('chance')
    n = max(1, min(AMOUNT_MAX, n))
    if i == SHIP_RANDOM:
        n = 1
    return {'id': i, 'amount': n, 'chance': round(max(0.0, min(1.0, c)), 4)}


def clean(rows):
    """A whole list (the World Editor's save) -> clean rows; ValueError when it is no list or too long. An empty list is allowed (no reward)."""
    if not isinstance(rows, list) or len(rows) > MAX_ROWS:
        raise ValueError('rewards')
    return [clean_row(r) for r in rows]


_ACTIVE = {}                             # world file -> (mtime, data): the panel process's reads of the active save's world


def _active_world():
    """The active save's default world (save/slots/<active>/slot.json 'world' -> save/worlds/<id>.json), {} for the standard one: the panel
    process has no OO_WORLD, and its clan page shows the rewards of the world the game runs (processes.py gives the server that world)."""
    try:
        import paths as PTH
        slot = PTH.active_slot()
        if not slot:
            return {}
        with open(os.path.join(PTH.slot_dir(slot), 'slot.json'), encoding='utf8') as fh:
            did = (json.load(fh) or {}).get('world')
        if not isinstance(did, str) or did == 'standard' or not re.fullmatch(r'[a-z0-9_]{1,40}', did):
            return {}
        p = os.path.join(PTH.SAVE, 'worlds', did + '.json')
        t = os.path.getmtime(p)
        c = _ACTIVE.get(p)
        if c and c[0] == t:
            return c[1]
        d = _world(p)
        _ACTIVE[p] = (t, d)
        return d
    except Exception:
        return {}


def _world(world):
    if world is None:                        # the game server: its world (OO_WORLD, live); the panel: the active save's world
        return GD.world() if os.environ.get('OO_WORLD') else _active_world()
    if isinstance(world, str):               # a world file's path
        try:
            with open(world, encoding='utf8') as fh:
                d = json.load(fh)
            return d if isinstance(d, dict) else {}
        except (OSError, ValueError):
            return {}
    return world if isinstance(world, dict) else {}


def rows(key, world=None):
    """The rewards of an event ('demaner' | 'pirate') in the world (None: the game server's world, or in the panel the active save's world;
    a world dict or a world file's path)
    -> [{'id', 'amount', 'chance'}] (copies). The standard ones when the world has none; a broken row is skipped."""
    if key not in KEYS:
        return []
    w = _world(world)
    v = ((w.get('patches') or {}).get(FILE) or {}).get(ROUTE % key)
    if v is None:                            # also the contract's plain form: world['clan_events'][key]['rewards']
        v = ((w.get(FILE) or {}).get(key) or {}).get('rewards') if isinstance(w.get(FILE), dict) else None
    if not isinstance(v, list):
        return copy.deepcopy(DEFAULTS[key])
    out = []
    for r in v[:MAX_ROWS]:
        try:
            out.append(clean_row(r))
        except ValueError:
            continue
    return out


def pay_id(i):
    """A row's id -> the lootId shop.Shop.reward pays (the euro: the jackpot; its amount x EURO_CENTS)."""
    return JACKPOT if i == EURO else i


EURO_CENTS = 100                         # shop.Shop.reward('currency_jackpot', n) takes euro cents


def pick_ship(owned=()):
    """ship_random: one of PIRATE_SHIPS not in owned (None when all are)."""
    left = [x for x in PIRATE_SHIPS if x not in set(owned or ())]
    return random.choice(left) if left else None


def roll(rows_, owned=(), rng=None):
    """Rolls each row's chance -> [(lootId to pay, amount)]: currencies as their currency_* ids (euro as currency_jackpot, cents),
    ship_random resolved to a ship not in owned (skipped when all are owned), the euro as ('currency_jackpot', euros x 100 cents).
    Every pair is one shop.Shop.reward(loot, n) pays."""
    rng = rng or random
    out = []
    for r in rows_ or []:
        try:
            r = clean_row(r)
        except ValueError:
            continue
        if r['chance'] < 1.0 and rng.random() >= r['chance']:
            continue
        if r['id'] == SHIP_RANDOM:
            ship = pick_ship(owned)
            if ship:
                out.append((ship, 1))
            continue
        out.append((pay_id(r['id']), r['amount'] * (EURO_CENTS if r['id'] == EURO else 1)))
    return out


def currencies(paid):
    """[(loot, n)] -> {'ep', 'honor', 'credits', 'uridium'} sums of the currency rows (for a gain() call / a log line)."""
    m = {'currency_experience': 'ep', 'currency_honour': 'honor', 'currency_credits': 'credits', 'currency_uridium': 'uridium'}
    out = {}
    for l, n in paid:
        if l in m:
            out[m[l]] = out.get(m[l], 0) + n
    return out


# ---- display names (the clan window, the panel's clan page)
NAMES = {
    'currency_credits': {'en': 'Credits', 'ru': 'Кредиты', 'tr': 'Kredi', 'de': 'Credits', 'es': 'Créditos', 'fr': 'Crédits', 'pl': 'Kredyty',
                         'pt': 'Créditos',
                         'ro': 'Credite'},
    'currency_uridium': {'en': 'Uridium', 'ru': 'Уридиум', 'tr': 'Uridium', 'de': 'Uridium', 'es': 'Uridium', 'fr': 'Uridium', 'pl': 'Uridium',
                         'pt': 'Uridium',
                         'ro': 'Uridium'},
    'currency_experience': {'en': 'Experience points', 'ru': 'Опыт', 'tr': 'Tecrübe puanı', 'de': 'Erfahrungspunkte', 'es': 'Puntos de experiencia',
                            'fr': "Points d'expérience", 'pl': 'Punkty doświadczenia', 'pt': 'Pontos de experiência', 'ro': 'Puncte de experiență'},
    'currency_honour': {'en': 'Honor points', 'ru': 'Очки чести', 'tr': 'Onur puanı', 'de': 'Ehrenpunkte', 'es': 'Puntos de honor',
                        'fr': "Points d'honneur", 'pl': 'Punkty honoru', 'pt': 'Pontos de honra', 'ro': 'Puncte de onoare'},
    EURO: {'en': 'Euro (jackpot)', 'ru': 'Евро (джекпот)', 'tr': 'Euro (jackpot)', 'de': 'Euro (Jackpot)', 'es': 'Euro (bote)', 'fr': 'Euro (jackpot)',
           'pl': 'Euro (jackpot)', 'pt': 'Euro (jackpot)', 'ro': 'Euro (jackpot)'},
    SHIP_RANDOM: {'en': 'A ship you do not own yet (Vanquisher, Sovereign or Peacemaker)',
                  'ru': 'Корабль, которого у вас ещё нет (Vanquisher, Sovereign или Peacemaker)',
                  'tr': 'Henüz sahip olmadığınız bir gemi (Vanquisher, Sovereign veya Peacemaker)',
                  'de': 'Ein Schiff, das du noch nicht besitzt (Vanquisher, Sovereign oder Peacemaker)',
                  'es': 'Una nave que aún no tienes (Vanquisher, Sovereign o Peacemaker)',
                  'fr': 'Un vaisseau que vous ne possédez pas encore (Vanquisher, Sovereign ou Peacemaker)',
                  'pl': 'Statek, którego jeszcze nie masz (Vanquisher, Sovereign lub Peacemaker)',
                  'pt': 'Uma nave que você ainda não tem (Vanquisher, Sovereign ou Peacemaker)',
                  'ro': 'O navă pe care nu o ai încă (Vanquisher, Sovereign sau Peacemaker)'},
}
ICON = {SHIP_RANDOM: PIRATE_SHIPS[0], EURO: JACKPOT}
_CLIENT_NAMES = {}


def _client_names(lang):
    """The client's item names (its picture dump: <client>/BepInEx/openorbit/images/adlar_<lang>.json, the panel's client folder) or {}."""
    if lang in _CLIENT_NAMES:
        return _CLIENT_NAMES[lang]
    out = {}
    try:
        import paths as PTH
        cfg = PTH.panel_config() or {}
        folder = cfg.get('client_folder') or ''
        if folder and not os.path.isabs(folder):
            folder = os.path.join(os.path.dirname(PTH.HERE), folder)
        for code in (lang, 'en'):
            p = os.path.join(folder, 'BepInEx', 'openorbit', 'images', 'adlar_%s.json' % code)
            if folder and os.path.isfile(p):
                with open(p, encoding='utf8') as fh:
                    d = json.load(fh)
                if isinstance(d, dict):
                    out = d
                    break
    except Exception:
        out = {}
    _CLIENT_NAMES[lang] = out
    return out


def _readable(i):
    """A lootId with no known name -> a readable form ('equipment_generator_shield_sg3n-b03' -> 'SG3N-B03', 'resource_logfile' -> 'Logfile')."""
    last = i.split('_')[-1]
    return last.upper() if any(ch.isdigit() for ch in last) else last.replace('-', ' ').capitalize()


def name(i, lang='en', item_names=None):
    lang = str(lang or '')[:2].lower()                # the client's language may come as 'ru_RU' (texts.code)
    lang = lang if lang in ('en', 'ru', 'tr', 'de', 'es', 'fr', 'pl', 'pt', 'ro') else 'en'
    if i in NAMES:
        return NAMES[i].get(lang) or NAMES[i]['en']
    names_ = _client_names(lang) if item_names is None else item_names
    v = names_.get(i) if isinstance(names_, dict) else None
    if isinstance(v, dict):
        v = v.get('name') or v.get('fullname')
    return v if isinstance(v, str) and v.strip() else _readable(i)


def names(rows_, lang='en', item_names=None):
    """Rows -> display rows [{'id', 'name', 'amount', 'chance' (0..1), 'chance_pct', 'icon' (a lootId for the picture)}] in the language
    (en ru tr de es fr pl pt). The euro's amount is in whole euros (also 'euro': the same value). item_names: {lootId: name} (the client's dump
    of the panel's client folder when None)."""
    out = []
    for r in rows_ or []:
        try:
            r = clean_row(r)
        except ValueError:
            continue
        d = {'id': r['id'], 'name': name(r['id'], lang, item_names), 'amount': r['amount'], 'chance': r['chance'],
             'chance_pct': round(r['chance'] * 100, 2), 'icon': ICON.get(r['id'], r['id'])}
        if r['id'] == EURO:
            d['euro'] = r['amount']
        out.append(d)
    return out
