"""What is new in a newer game client (user request 2026-12-19, the Client page's empty right side: "краткая сводка что нового в новом
клиенте"). Read straight from the client folders' own files, so a client that never ran (no BepInEx dump yet) has its summary too:

  DarkOrbit_Data/il2cpp_data/Metadata/global-metadata.dat    string literals: the lootIds of the client's item data (Equipment / Ammunition /
                                                             Ship ... $$Initialize use them as literals) and the code's other strings
  StreamingAssets/aa/BuildTarget/localizations_assets_all.bundle   the client's texts (UnityFS, LZ4 blocks): one MonoBehaviour per language
                                                             and category, the language only in its container path
                                                             Assets/Res/Localization/Data/<lang>/data/<category>.asset; item names
                                                             items_<lootId>_fullname (the plugin's adlar_<lang>.json), type line _short,
                                                             quest_title_<id>, npc_name_<id>
  StreamingAssets/aa/BuildTarget/xml_assets_all.bundle       other/maps-config.xml: the maps (<map id= name= groupSystemName=>)
  StreamingAssets/aa/catalog.json                            Addressables addresses: ship / drone / P.E.T. looks, alien and map prefabs, windows
  StreamingAssets/aa/BuildTarget/catalog_<YYYY.MM.DD.HH.MM.SS>.json   the build's date (in its name)

The newest client folder on the computer is compared with the next older version: another client folder, or the fingerprint kept of a
version whose folder is gone (the panel's Update deletes the old folder: remember() runs first). Kept in <save>/client_news/:
fp_<version>.json.gz (per version: item lootIds, item names in the panel's 8 languages, crc32 of every English text, maps, addresses,
crc32 of the code's strings) and news_<old>_<new>.json (the summary, names in the 8 languages). The page asks /api/client/news: a kept
summary is returned at once; otherwise a background thread makes it (a few seconds of pure Python LZ4) and the page asks again.
Only reads the client folders; never starts the game or its servers.

    python client_news.py <old client folder> <new client folder> [lang]      prints the summary (no cache)
"""
import bisect, glob, gzip, json, os, re, struct, threading, time, zlib

LANGS = ('en', 'ru', 'tr', 'de', 'es', 'fr', 'pl', 'pt', 'ro')          # the panel's languages (lang.py)
FORMAT = 1                                                         # fingerprint / summary layout: a new number makes them again
DATA = 'DarkOrbit_Data'
AA = os.path.join(DATA, 'StreamingAssets', 'aa')
META = os.path.join(DATA, 'il2cpp_data', 'Metadata', 'global-metadata.dat')
LOC = os.path.join(AA, 'BuildTarget', 'localizations_assets_all.bundle')
XML = os.path.join(AA, 'BuildTarget', 'xml_assets_all.bundle')
CATALOG = os.path.join(AA, 'catalog.json')
SOURCES = (META, LOC, XML, CATALOG)
LIST_MAX = 40                     # entries kept of a long list (other texts, code strings, addresses); the count is always whole


class ReadError(Exception):
    pass


# ------------------------------------------------------------------ UnityFS bundles (LZ4 / LZ4HC blocks)
def lz4_block(src, size):
    """One LZ4 block (no frame) -> bytes of the given size."""
    dst = bytearray()
    s, n = 0, len(src)
    while s < n:
        t = src[s]
        s += 1
        lit = t >> 4
        if lit == 15:
            x = 255
            while x == 255:
                x = src[s]
                s += 1
                lit += x
        if lit:
            dst += src[s:s + lit]
            s += lit
        if s >= n:
            break
        off = src[s] | src[s + 1] << 8
        s += 2
        ml = t & 15
        if ml == 15:
            x = 255
            while x == 255:
                x = src[s]
                s += 1
                ml += x
        ml += 4
        start = len(dst) - off
        if off == 0 or start < 0:
            raise ReadError('LZ4: bad match offset')
        if ml <= off:
            dst += dst[start:start + ml]
        else:                                      # overlapping copy: the last <off> bytes repeat
            dst += (bytes(dst[start:]) * (ml // off + 1))[:ml]
    if len(dst) != size:
        raise ReadError('LZ4: %d bytes instead of %d' % (len(dst), size))
    return bytes(dst)


class Bundle:
    """A UnityFS asset bundle: its blocks are unpacked when read, the last two kept (the assets are read in their order)."""

    def __init__(self, path):
        self.fh = open(path, 'rb')
        try:
            self._head()
        except (struct.error, ValueError, IndexError) as e:
            self.fh.close()
            raise ReadError('%s: %s' % (os.path.basename(path), e))
        except Exception:
            self.fh.close()
            raise

    def _head(self):
        f = self.fh
        head = f.read(1024)
        if not head.startswith(b'UnityFS\0'):
            raise ReadError('not a UnityFS bundle')
        p = 8
        ver, = struct.unpack_from('>I', head, p)
        p += 4
        for _ in range(2):                         # engine version strings
            p = head.index(b'\0', p) + 1
        _size, cbi, ubi, flags = struct.unpack_from('>qIII', head, p)
        p += 20
        if ver >= 7:
            p = (p + 15) & ~15
        if flags & 0x80:                           # block info at the end of the file
            f.seek(-cbi, 2)
            raw = f.read(cbi)
            data = p
        else:
            f.seek(p)
            raw = f.read(cbi)
            data = p + cbi
        if flags & 0x200:
            data = (data + 15) & ~15
        info = self._unpack(raw, ubi, flags & 0x3f)
        q = 16                                     # hash
        nb, = struct.unpack_from('>i', info, q)
        q += 4
        self.blocks, self.starts = [], []
        uoff, coff = 0, data
        for _ in range(nb):
            u, c, fl = struct.unpack_from('>IIH', info, q)
            q += 10
            self.blocks.append((uoff, u, coff, c, fl & 0x3f))
            self.starts.append(uoff)
            uoff += u
            coff += c
        nn, = struct.unpack_from('>i', info, q)
        q += 4
        self.nodes = []
        for _ in range(nn):
            o, sz, _fl = struct.unpack_from('>qqI', info, q)
            q += 20
            e = info.index(b'\0', q)
            self.nodes.append((o, sz, info[q:e].decode('utf8', 'replace')))
            q = e + 1
        if not self.nodes:
            raise ReadError('bundle without files')
        self.cache = {}

    @staticmethod
    def _unpack(raw, size, comp):
        if comp == 0:
            return raw[:size]
        if comp in (2, 3):
            return lz4_block(raw, size)
        raise ReadError('unsupported bundle compression %d' % comp)

    def block(self, i):
        d = self.cache.get(i)
        if d is None:
            _uoff, u, coff, c, comp = self.blocks[i]
            self.fh.seek(coff)
            d = self._unpack(self.fh.read(c), u, comp)
            if len(self.cache) >= 2:                  # the block farthest from this one goes
                self.cache.pop(max(self.cache, key=lambda k: abs(k - i)))
            self.cache[i] = d
        return d

    def read(self, off, n):
        """n bytes at off of the unpacked data stream."""
        out = bytearray()
        i = bisect.bisect_right(self.starts, off) - 1
        while n > 0:
            if i < 0 or i >= len(self.blocks):
                raise ReadError('read past the end of the bundle')
            d = self.block(i)
            bo = off - self.blocks[i][0]
            take = min(n, len(d) - bo)
            out += d[bo:bo + take]
            off += take
            n -= take
            i += 1
        return bytes(out)

    def close(self):
        self.fh.close()


def _string(d, o):
    """Unity serialized string (int32 length, UTF-8, aligned to 4) at o -> (text, next offset)."""
    n, = struct.unpack_from('<i', d, o)
    if n < 0 or o + 4 + n > len(d):
        raise ReadError('bad string')
    return d[o + 4:o + 4 + n].decode('utf8', 'replace'), (o + 4 + n + 3) & ~3


class Assets:
    """The bundle's serialized file (v22, Unity 2022): object table and the AssetBundle's container (path -> object)."""

    def __init__(self, path):
        self.b = Bundle(path)
        try:
            self.objects, self.container = self._read()
        except (struct.error, ValueError, IndexError) as e:
            self.b.close()
            raise ReadError('%s: %s' % (os.path.basename(path), e))
        except Exception:
            self.b.close()
            raise

    def _read(self):
        base = self.b.nodes[0][0]
        h = self.b.read(base, 48)
        ver, = struct.unpack_from('>I', h, 8)
        if ver < 22:
            raise ReadError('serialized file version %d' % ver)
        ms, _fs, do = struct.unpack_from('>IQQ', h, 20)
        m = self.b.read(base, 48 + ms)
        p = m.index(b'\0', 48) + 1                 # engine version
        p += 4                                     # target platform
        tree = m[p]
        p += 1
        nt, = struct.unpack_from('<i', m, p)
        p += 4
        classes = []
        for _ in range(nt):
            cid, _stripped, _script = struct.unpack_from('<iBh', m, p)
            p += 7
            if cid == 114:
                p += 16                            # script id
            p += 16                                # type hash
            if tree:
                nodes, strings = struct.unpack_from('<ii', m, p)
                p += 8 + nodes * 32 + strings
                deps, = struct.unpack_from('<i', m, p)
                p += 4 + 4 * deps
            classes.append(cid)
        no, = struct.unpack_from('<i', m, p)
        p += 4
        objs = {}
        for _ in range(no):
            p = (p + 3) & ~3
            pid, start, size, ti = struct.unpack_from('<qqIi', m, p)
            p += 24
            objs[pid] = (base + do + start, size, classes[ti] if 0 <= ti < len(classes) else None)
        ab = [o for o in objs.values() if o[2] == 142]
        if not ab:
            raise ReadError('no AssetBundle object')
        d = self.b.read(ab[0][0], ab[0][1])
        _name, o = _string(d, 0)
        n, = struct.unpack_from('<i', d, o)        # preload table: PPtr (file id, path id)
        o += 4 + n * 12
        n, = struct.unpack_from('<i', d, o)
        o += 4
        cont = {}
        for _ in range(n):
            key, o = _string(d, o)
            _pi, _ps, _fid, pid = struct.unpack_from('<iiiq', d, o)
            o += 20
            if pid in objs:
                cont[key] = pid
        return objs, cont

    def raw(self, path):
        off, size, _cls = self.objects[self.container[path]]
        return self.b.read(off, size)

    def close(self):
        self.b.close()


LOC_PATH = re.compile(r'Assets/Res/Localization/Data/([^/]+)/data/(\w+)\.asset\Z')


class Texts:
    """The client's texts: (language, category) -> {key: text}."""

    def __init__(self, path):
        self.a = Assets(path)
        self.where = {}
        for k in self.a.container:
            m = LOC_PATH.match(k)
            if m:
                self.where[(m.group(1), m.group(2))] = k

    def categories(self, lang):
        """The language's categories in their order in the bundle (read in that order, each block is unpacked once)."""
        cs = [c for (lg, c) in self.where if lg == lang]
        return sorted(cs, key=lambda c: self.a.objects[self.a.container[self.where[(lang, c)]]][0])

    def read(self, lang, cat):
        k = self.where.get((lang, cat))
        if not k:
            return {}
        d = self.a.raw(k)
        try:
            o = 12 + 4 + 12                        # m_GameObject, m_Enabled, m_Script
            _name, o = _string(d, o)
            n, = struct.unpack_from('<i', d, o)
            o += 4
            out = {}
            for _ in range(n):
                key, o = _string(d, o)
                val, o = _string(d, o)
                out[key] = val
            return out
        except (struct.error, ReadError) as e:
            raise ReadError('texts %s/%s: %s' % (lang, cat, e))

    def close(self):
        self.a.close()


# ------------------------------------------------------------------ the client's data
def literals(path):
    """global-metadata.dat's string literals (the header's first two tables, the same from metadata v24 to v31)."""
    with open(path, 'rb') as fh:
        b = fh.read()
    magic, = struct.unpack_from('<I', b, 0)
    if magic != 0xFAB11BAF:
        raise ReadError('global-metadata.dat: unknown format')
    off, size = struct.unpack_from('<Ii', b, 8)
    doff, _dsize = struct.unpack_from('<Ii', b, 16)
    out = []
    for i in range(size // 8):
        n, di = struct.unpack_from('<II', b, off + i * 8)
        out.append(b[doff + di:doff + di + n].decode('utf8', 'replace'))
    return out


# an item lootId of the client's data: the categories its items use; STRICT (forms no text key has) counts a lootId with no name too
ITEM_ID = re.compile(r'(?:equipment|ammunition|resource|ship|drone|pet|booster|package|deal|recipe|bpk|module|tech|upgrade|ability|skill'
                     r'|captain|currency)_[a-z0-9][a-z0-9_.+-]*\Z', re.I)
STRICT = re.compile(r'(?:(?:equipment|ammunition)_[a-z]+_[a-z0-9][a-z0-9.+-]*(?:_[a-z0-9][a-z0-9.+-]*)?|ship_[a-z0-9-]+(?:_design_[a-z0-9.+-]+)?'
                    r'|(?:drone|pet)_designs_[a-z0-9.+-]+|booster_[a-z0-9.+-]+|resource_(?:ore|collectable|key|gatepart|blueprint)_[a-z0-9.+-]+)\Z')
KINDS = (            # first match wins; the page's order and titles are panel.js NEWS_KINDS
    ('design', r'ship_[^_]+_design_|drone_designs_|pet_designs_'),
    ('ship', r'ship_'),
    ('laser', r'equipment_weapon_laser_'),
    ('cannon', r'equipment_weapon_(?:cannon|drive)_|equipment_cannon_'),
    ('launcher', r'equipment_weapon_rocketlauncher_'),
    ('laser_ammo', r'ammunition_laser_'),
    ('rocket', r'ammunition_(?:rocket|rocketlauncher|mine|specialammo|firework|ggportal)_'),
    ('slug', r'ammunition_(?:slug|spool)_'),
    ('generator', r'equipment_generator_'),
    ('extra', r'equipment_extra_'),
    ('module', r'equipment_(?:shipupgrade|core|lens|xenoresonator)_|module_'),
    ('drone', r'drone_|pet_|equipment_(?:petgear|aiprotocol)_'),
    ('booster', r'booster_'),
    ('pack', r'package_|deal_|bpk_|event_deal|event-deal-|custom_package_'),
    ('resource', r'resource_'),
    ('blueprint', r'recipe_'),
    ('ability', r'ability_|skill_|tech_'),
)
KIND_RE = [(k, re.compile(p)) for k, p in KINDS]


def kind(loot):
    for k, r in KIND_RE:
        if r.match(loot):
            return k
    return 'other'


ITEM_TEXT = re.compile(r'items_(.+)_(fullname|short|description|tooltip_description)\Z')
ASSETS = (('look', re.compile(r'Assets/Res/Textures/ShipsNew/(.+)\.asset\Z')),
          ('npc', re.compile(r'Assets/Res/Prefabs/NPC/(?:.+/)?(.+)\.prefab\Z')),
          ('map', re.compile(r'Assets/Res/Prefabs/Map/(.+)\.prefab\Z')),
          ('window', re.compile(r'Assets/Bundles/UI/(?:.+/)?(.+)\.prefab\Z')))
MAP_TAG = re.compile(r'<map\b([^>]*)>')
ATTR = re.compile(r'(\w+)="([^"]*)"')
# new texts that name an event or a mode: the news board's headline, the breaking news' title, in-game event titles, gate titles, the
# mode and event titles of flashres (title_plutus, title_kristallon_apotheosis: tools/client_loc/map_names.py)
EVENT_KEYS = {'resource_news': re.compile(r'bn_(?!category_).+_headline'), 'resource_breakingNews': re.compile(r'breakingNewsTitle_.+'),
              'resource_ingameEvents': re.compile(r'.+_(?:headline|title)'), 'resource_galaxyGates': re.compile(r'gate_title_[a-z0-9]+'),
              'flashres': re.compile(r'title_.+')}


def crc(s):
    return zlib.crc32(s.encode('utf8'))


def signature(folder):
    """The sizes of the files read (-1: missing): two folders of one version share it, a re-download that changed them does not."""
    out = []
    for p in SOURCES:
        try:
            out.append(os.path.getsize(os.path.join(folder, p)))
        except OSError:
            out.append(-1)
    return out


def build_date(folder):
    """The build's date: catalog_<YYYY.MM.DD.HH.MM.SS>.json in BuildTarget (Addressables names it so), else global-metadata.dat's date."""
    names = glob.glob(os.path.join(glob.escape(os.path.join(folder, AA, 'BuildTarget')), 'catalog_*.json'))
    best = None
    for n in names:
        m = re.match(r'catalog_(\d{4})\.(\d\d)\.(\d\d)\.(\d\d)\.(\d\d)\.(\d\d)\.json\Z', os.path.basename(n))
        if m:
            v = '%s-%s-%s %s:%s' % m.groups()[:5]
            best = max(best or v, v)
    if best:
        return best
    try:
        return time.strftime('%Y-%m-%d %H:%M', time.localtime(os.path.getmtime(os.path.join(folder, META))))
    except OSError:
        return None


def plain(s, n=160):
    """A client text for a list line: no markup, one line, at most n characters."""
    s = re.sub(r'<[^>]*>', ' ', s or '')
    s = re.sub(r'%[A-Z0-9_]+%', '…', s)
    s = re.sub(r'\s+', ' ', s).strip()
    return s if len(s) <= n else s[:n - 1].rstrip() + '…'


class Scan:
    """One client folder read: its fingerprint (fp, kept on disk) and, while open, its texts for the summary."""

    def __init__(self, folder, version):
        self.folder, self.texts, self.en, self.lits = folder, None, {}, []
        self.names, self.types = {}, {}             # lang -> {lootId: fullname / short}
        fp = self.fp = {'format': FORMAT, 'version': version, 'build': build_date(folder), 'sig': signature(folder),
                        'made': time.strftime('%Y-%m-%d %H:%M'), 'items': [], 'text_items': [], 'names': {}, 'text_crc': {},
                        'lit_crc': [], 'maps': {}, 'assets': {}, 'issues': []}
        try:
            self.texts = Texts(os.path.join(folder, LOC))
            for cat in self.texts.categories('en'):
                self.en[cat] = self.texts.read('en', cat)
            fp['text_crc'] = {cat: {k: crc(v) for k, v in d.items()} for cat, d in self.en.items()}
            for lang in LANGS:
                d = self.en.get('resource_items', {}) if lang == 'en' else self.texts.read(lang, 'resource_items')
                self.names[lang] = {k[6:-9]: v for k, v in d.items() if k.startswith('items_') and k.endswith('_fullname')}
                self.types[lang] = {k[6:-6]: v for k, v in d.items() if k.startswith('items_') and k.endswith('_short')}
            fp['names'] = {lang: self.names[lang] for lang in LANGS}
        except Exception as e:                     # each source on its own: a part the client changed leaves the others
            fp['issues'].append('texts: %s' % e)
        named = set(self.names.get('en', {}))
        fp['text_items'] = sorted(named)
        # a ship lootId with no name of its own that is a named design's look (ship_orcus-neon of ship_orcus_design_orcus-neon) is no ship
        looks = {'ship_' + x.split('_design_', 1)[1] for x in named if x.startswith('ship_') and '_design_' in x}
        try:
            self.lits = literals(os.path.join(folder, META))
            fp['lit_crc'] = sorted({crc(s) for s in self.lits})
            fp['items'] = sorted({s for s in self.lits if ITEM_ID.match(s) and (s in named or (STRICT.match(s) and s not in looks))})
        except Exception as e:
            fp['issues'].append('code: %s' % e)
        try:
            fp['maps'] = read_maps(os.path.join(folder, XML))
        except Exception as e:
            fp['issues'].append('maps: %s' % e)
        try:
            fp['assets'] = read_assets(os.path.join(folder, CATALOG))
        except Exception as e:
            fp['issues'].append('addresses: %s' % e)

    def lang_texts(self, lang, keys):
        """{category: {key: text}} of the given keys ({category: [keys]}) in a language (English if the language lacks one)."""
        out = {}
        for cat, ks in keys.items():
            if not ks:
                continue
            try:
                d = self.en.get(cat, {}) if lang == 'en' or not self.texts else self.texts.read(lang, cat)
            except ReadError:
                d = {}
            en = self.en.get(cat, {})
            out[cat] = {k: d.get(k) or en.get(k) or '' for k in ks}
        return out

    def close(self):
        if self.texts:
            self.texts.close()
            self.texts = None


def read_maps(path):
    """other/maps-config.xml of xml_assets_all.bundle -> {id: [name, group]}."""
    a = Assets(path)
    try:
        k = next((k for k in a.container if k.endswith('/other/maps-config.xml')), None)
        if not k:
            return {}
        d = a.raw(k)
        _name, o = _string(d, 0)
        n, = struct.unpack_from('<i', d, o)
        xml = d[o + 4:o + 4 + n].decode('utf8', 'replace')
    finally:
        a.close()
    out = {}
    for m in MAP_TAG.finditer(xml):
        at = dict(ATTR.findall(m.group(1)))
        if at.get('id', '').isdigit():
            out[at['id']] = [at.get('name') or '', at.get('groupSystemName') or '']
    return out


def read_assets(path):
    """catalog.json's addresses of ship / drone / P.E.T. looks, alien and map prefabs and windows -> {kind: [names]}."""
    with open(path, encoding='utf8') as fh:
        ids = json.load(fh)['m_InternalIds']
    out = {k: set() for k, _ in ASSETS}
    for x in ids:
        if not isinstance(x, str) or not x.startswith('Assets/'):
            continue
        for k, r in ASSETS:
            m = r.match(x)
            if m:
                out[k].add(m.group(1))
                break
    return {k: sorted(v) for k, v in out.items()}


# ------------------------------------------------------------------ the comparison
def compare(old, new):
    """old: a fingerprint; new: a Scan of the newer folder -> the summary (names and texts in the 8 languages)."""
    nf = new.fp
    names_old = old.get('names') or {}
    # only the parts read in both versions are compared (a part one side could not read would list everything as new or removed)
    has_code = bool(nf['lit_crc'] and old.get('lit_crc'))
    has_text = bool(nf['text_crc'] and old.get('text_crc'))

    def names(loot, src_names, src_types=None):
        n = {lang: (src_names.get(lang) or {}).get(loot) for lang in LANGS}
        t = {lang: (src_types.get(lang) or {}).get(loot) for lang in LANGS} if src_types else {}
        return ({k: v for k, v in n.items() if v} or None), ({k: v for k, v in t.items() if v} or None)

    old_items, new_items = (set(old.get('items') or []), set(nf['items'])) if has_code else (set(), set())
    old_named, new_named = (set(old.get('text_items') or []), set(nf['text_items'])) if has_text else (set(), set())
    items = []
    for loot in sorted(new_items - old_items):
        n, t = names(loot, new.names, new.types)
        items.append({'id': loot, 'kind': kind(loot), 'state': 'new', 'name': n, 'type': t, 'was_text': loot in old_named})
    # kinds the client defines by their texts alone (shop packs: 6 of 1,374 named ones are in its item data, abilities 15 of 157): a new
    # name there is a new item; elsewhere a name without item data is announced (its data comes with a later client)
    cover = {}
    for x in new_named:
        k = kind(x)
        a, b = cover.get(k, (0, 0))
        cover[k] = (a + (x in new_items), b + 1)
    by_text = {k for k, (a, b) in cover.items() if a < b * 0.5} if has_code else set(cover)
    for loot in sorted(new_named - old_named - old_items - new_items):
        n, t = names(loot, new.names, new.types)
        items.append({'id': loot, 'kind': kind(loot), 'state': 'new' if kind(loot) in by_text else 'text', 'name': n, 'type': t})
    for loot in sorted(old_items - new_items):
        n, _t = names(loot, names_old)
        items.append({'id': loot, 'kind': kind(loot), 'state': 'gone', 'name': n})

    # texts: new / changed / gone keys per category (English is the reference)
    oc, nc = (old.get('text_crc') or {}, nf['text_crc']) if has_text else ({}, {})
    new_keys, changed_keys, gone = {}, {}, 0
    for cat, d in nc.items():
        o = oc.get(cat, {})
        new_keys[cat] = [k for k in d if k not in o]
        changed_keys[cat] = [k for k in d if k in o and o[k] != d[k]]
        gone += sum(1 for k in o if k not in d)
    gone += sum(len(d) for cat, d in oc.items() if cat not in nc)

    # items whose texts changed (in both versions, as data or as texts)
    both = (old_items | old_named) & (new_items | new_named)
    changed = {}
    for k in changed_keys.get('resource_items', []):
        m = ITEM_TEXT.match(k)
        if m and m.group(1) in both:
            changed.setdefault(m.group(1), set()).add('name' if m.group(2) == 'fullname' else 'text')
    for loot in sorted(changed):
        n, t = names(loot, new.names, new.types)
        items.append({'id': loot, 'kind': kind(loot), 'state': 'changed', 'name': n, 'type': t, 'what': sorted(changed[loot])})
        if 'name' in changed[loot]:
            items[-1]['old_name'] = names(loot, names_old)[0]

    # quests, aliens, events: new keys of their categories; the rest of the new texts as a sample
    used = {cat: set() for cat in new_keys}
    quest_ids = [k for k in new_keys.get('resource_quest', []) if re.fullmatch(r'quest_title_\d+', k)]
    npc_ids = [k for k in new_keys.get('resource_constants', []) if re.fullmatch(r'npc_name_\d+', k)]
    event_ids = {cat: [k for k in new_keys.get(cat, []) if r.fullmatch(k)] for cat, r in EVENT_KEYS.items()}
    for cat in new_keys:
        for k in new_keys[cat]:
            if cat == 'resource_items' or cat == 'resource_quest' or (cat == 'resource_constants' and k in npc_ids):
                used[cat].add(k)
        used[cat].update(event_ids.get(cat, []))
    other = {cat: [k for k in ks if k not in used[cat] and (new.en.get(cat, {}).get(k) or '').strip()] for cat, ks in new_keys.items()}
    other_count = sum(len(v) for v in other.values())
    sample, left = {}, LIST_MAX
    for cat in sorted(other):
        if left <= 0:
            break
        sample[cat] = other[cat][:left]
        left -= len(sample[cat])
    want = {'resource_quest': quest_ids, 'resource_constants': npc_ids}
    for cat, ks in event_ids.items():
        want.setdefault(cat, [])
        want[cat] = list(want[cat]) + ks
    for cat, ks in sample.items():
        want[cat] = list(want.get(cat, [])) + ks
    per_lang = {lang: new.lang_texts(lang, want) for lang in LANGS}

    def text(cat, k):
        return {lang: plain(per_lang[lang].get(cat, {}).get(k)) for lang in LANGS if plain(per_lang[lang].get(cat, {}).get(k))}

    quests, by_title = [], {}
    for k in sorted(quest_ids, key=lambda x: int(x.rsplit('_', 1)[1])):
        t = text('resource_quest', k)
        en = t.get('en') or k
        if en in by_title:
            by_title[en]['count'] += 1
            continue
        by_title[en] = {'id': int(k.rsplit('_', 1)[1]), 'name': t, 'count': 1}
        quests.append(by_title[en])
    npcs = [{'id': int(k.rsplit('_', 1)[1]), 'name': text('resource_constants', k)} for k in sorted(npc_ids, key=lambda x: int(x.rsplit('_', 1)[1]))]
    events, seen = [], set()
    for cat in EVENT_KEYS:
        for k in event_ids.get(cat, []):
            t = text(cat, k)
            if t and t.get('en', k) not in seen:
                seen.add(t.get('en', k))
                events.append({'key': k, 'name': t})
    texts = {'new': sum(len(v) for v in new_keys.values()), 'changed': sum(len(v) for v in changed_keys.values()), 'gone': gone,
             'other': other_count, 'sample': [{'key': k, 'text': text(cat, k)} for cat, ks in sample.items() for k in ks]}

    # maps
    om, nm = (old.get('maps') or {}, nf['maps']) if old.get('maps') and nf['maps'] else ({}, {})
    maps = [{'id': int(i), 'name': nm[i][0], 'group': nm[i][1], 'state': 'new'} for i in sorted(set(nm) - set(om), key=int)]
    maps += [{'id': int(i), 'name': om[i][0], 'group': om[i][1], 'state': 'gone'} for i in sorted(set(om) - set(nm), key=int)]
    maps += [{'id': int(i), 'name': nm[i][0], 'group': nm[i][1], 'state': 'renamed', 'old_name': om[i][0]}
             for i in sorted(set(om) & set(nm), key=int) if om[i][0] != nm[i][0]]

    # the code's new strings (not item lootIds) and the new addresses
    olc = set(old.get('lit_crc') or []) if has_code else set()
    code_new = [s for s in dict.fromkeys(new.lits) if crc(s) not in olc and s.strip() and not ITEM_ID.match(s)] if has_code else []
    code = {'new': len(code_new), 'gone': len(olc - set(nf['lit_crc'])) if has_code else 0, 'sample': code_new[:LIST_MAX]}
    oa, na = old.get('assets') or {}, nf['assets']
    assets = {}
    for k, _r in ASSETS:
        a, b = set(oa.get(k) or []), set(na.get(k) or [])
        if not a or not b:                        # a side without addresses (not read) is not compared
            continue
        n = sorted(b - a)
        assets[k] = {'new': len(n), 'gone': len(a - b), 'sample': n[:LIST_MAX]}

    return {'format': FORMAT, 'made': time.strftime('%Y-%m-%d %H:%M'),
            'old': {k: old.get(k) for k in ('version', 'build', 'sig')}, 'new': {k: nf.get(k) for k in ('version', 'build', 'sig')},
            'items': items, 'quests': quests, 'npcs': npcs, 'events': events, 'maps': maps, 'texts': texts, 'code': code,
            'assets': assets, 'issues': (old.get('issues') or []) + nf['issues']}


def localize(summary, lang):
    """The summary for the page in one language (English where the client has no text in it)."""
    def one(d):
        return (d or {}).get(lang) or (d or {}).get('en') or None
    out = dict(summary)
    out['items'] = [dict(i, name=one(i.get('name')), type=one(i.get('type')), old_name=one(i.get('old_name'))) for i in summary['items']]
    out['quests'] = [dict(q, name=one(q['name'])) for q in summary['quests']]
    out['npcs'] = [dict(n, name=one(n['name'])) for n in summary['npcs']]
    out['events'] = [dict(e, name=one(e['name'])) for e in summary['events']]
    out['texts'] = dict(summary['texts'], sample=[one(s['text']) for s in summary['texts']['sample'] if one(s['text'])])
    return out


# ------------------------------------------------------------------ cache and background job (the panel's side)
def vkey(v):
    return tuple(int(x) for x in re.findall(r'\d+', v or '')) or (0, 0, 0)


def safe(v):
    return re.sub(r'[^0-9A-Za-z._-]', '_', v or '?')


class News:
    """/api/client/news: the newest client folder compared with the version before it (folder or kept fingerprint)."""

    def __init__(self, cache_dir, log=lambda m: None):
        self.dir, self.log = cache_dir, log
        self.lock = threading.Lock()
        self.job = None                       # (old version, new version) being made
        self.failed = {}                      # (old, new) -> (signatures, error): not tried again by itself
        self.started = 0

    # ---- files
    def _fp_path(self, version):
        return os.path.join(self.dir, 'fp_%s.json.gz' % safe(version))

    def _news_path(self, old, new):
        return os.path.join(self.dir, 'news_%s_%s.json' % (safe(old), safe(new)))

    def _write(self, path, data, gz=False):
        os.makedirs(self.dir, exist_ok=True)
        tmp = '%s.%d.tmp' % (path, threading.get_ident())      # remember() (download thread) and a read may write one file at once
        raw = json.dumps(data, ensure_ascii=False, separators=(',', ':')).encode('utf8')
        with open(tmp, 'wb') as fh:
            fh.write(gzip.compress(raw, 6) if gz else raw)
        os.replace(tmp, path)

    def load_fp(self, version):
        try:
            with gzip.open(self._fp_path(version), 'rb') as fh:
                d = json.loads(fh.read().decode('utf8'))
            return d if isinstance(d, dict) and d.get('format') == FORMAT else None
        except (OSError, ValueError, EOFError):
            return None

    def kept_versions(self):
        try:
            names = os.listdir(self.dir)
        except OSError:
            return []
        return [m.group(1) for m in (re.fullmatch(r'fp_([0-9A-Za-z._-]+)\.json\.gz', n) for n in names) if m]

    # ---- which two versions
    def pair(self, folders):
        """folders: [(route, version)] (the client in use first) -> (new (route, version), old (route or None, version)) or None."""
        by = {}
        for route, v in folders:
            if v and route and v not in by:
                by[v] = route
        if not by:
            return None
        newest = max(by, key=vkey)
        older = [v for v in set(by) | set(self.kept_versions()) if vkey(v) < vkey(newest)]
        if not older:
            return (by[newest], newest), None
        o = max(older, key=vkey)
        return (by[newest], newest), (by.get(o), o)

    def _cached(self, new, old):
        """The kept summary if it still matches both folders' files."""
        try:
            with open(self._news_path(old[1], new[1]), encoding='utf8') as fh:
                s = json.load(fh)
        except (OSError, ValueError):
            return None
        if not isinstance(s, dict) or s.get('format') != FORMAT or s['new'].get('sig') != signature(new[0]):
            return None
        if old[0] and os.path.isdir(old[0]) and s['old'].get('sig') != signature(old[0]):
            return None
        return s

    # ---- the page
    def view(self, folders, lang='en', retry=False):
        p = self.pair(folders)
        if not p:
            return {'state': 'none'}
        new, old = p
        if not old:                                # one version only: keep its fingerprint for the next one (quietly, once)
            if not os.path.isfile(self._fp_path(new[1])) and (None, new[1]) not in self.failed:
                self._start(new, None)
            return {'state': 'single', 'new': {'version': new[1], 'build': build_date(new[0])}}
        s = self._cached(new, old)
        if s:
            return dict(localize(s, lang), state='ready')
        key = (old[1], new[1])
        sigs = (signature(new[0]), signature(old[0]) if old[0] else None)
        with self.lock:
            running = self.job is not None
            if self.job == key:
                return {'state': 'running', 'new': {'version': new[1]}, 'old': {'version': old[1]}, 'since': int(time.time() - self.started)}
            f = self.failed.get(key)
            if f and f[0] == sigs and not retry:
                return {'state': 'error', 'error': f[1], 'new': {'version': new[1]}, 'old': {'version': old[1]}}
            if retry:
                self.failed.pop(key, None)
        if not running:
            self._start(new, old)
        return {'state': 'running', 'new': {'version': new[1]}, 'old': {'version': old[1]}, 'since': 0}

    def _start(self, new, old):
        key = (old[1] if old else None, new[1])
        with self.lock:
            if self.job is not None:
                return False
            self.job, self.started = key, time.time()
        threading.Thread(target=self._run, args=(new, old, key), name='client-news', daemon=True).start()
        return True

    def _run(self, new, old, key):
        sigs = (signature(new[0]), signature(old[0]) if old and old[0] else None)
        t0 = time.time()
        try:
            self.make(new, old)
            self.log('client news: %s -> %s in %.1f s' % (key[0] or '-', key[1], time.time() - t0))
        except Exception as e:                     # never takes the panel down; the page shows it and offers "Read again"
            err = '%s: %s' % (type(e).__name__, e)
            with self.lock:
                self.failed[key] = (sigs, err)
            self.log('client news: %s -> %s failed: %s' % (key[0] or '-', key[1], err))
        finally:
            with self.lock:
                self.job = None

    def make(self, new, old):
        """Reads the folder(s), keeps the fingerprints and (with an older version) the summary -> the summary or None."""
        scan = Scan(new[0], new[1])
        try:
            if not scan.fp['lit_crc'] and not scan.fp['text_crc']:
                raise ReadError('; '.join(scan.fp['issues']) or 'no data')
            self._write(self._fp_path(new[1]), scan.fp, gz=True)
            if not old:
                return None
            ofp = None
            if old[0] and os.path.isdir(old[0]):
                ofp = self.load_fp(old[1])
                if not ofp or ofp.get('sig') != signature(old[0]):
                    o = Scan(old[0], old[1])
                    o.close()
                    ofp = o.fp
                    if ofp['lit_crc'] or ofp['text_crc']:
                        self._write(self._fp_path(old[1]), ofp, gz=True)
            else:
                ofp = self.load_fp(old[1])
            if not ofp:
                raise ReadError('no data of %s' % old[1])
            s = compare(ofp, scan)
            self._write(self._news_path(old[1], new[1]), s)
            return s
        finally:
            scan.close()

    def remember(self, folder, version):
        """Keeps a client's fingerprint before its folder is deleted (the panel's Update), so the next summary can compare with it."""
        if not version:
            return
        fp = self.load_fp(version)
        if fp and fp.get('sig') == signature(folder):
            return
        try:
            s = Scan(folder, version)
            s.close()
            if not s.fp['lit_crc'] and not s.fp['text_crc']:
                raise ReadError('; '.join(s.fp['issues']) or 'no data')
            self._write(self._fp_path(version), s.fp, gz=True)
            self.log('client news: kept the data of %s' % version)
        except Exception as e:
            self.log('client news: %s not kept: %r' % (version, e))


if __name__ == '__main__':
    import sys
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    ver = lambda f: (re.search(r'(\d+\.\d+\.\d+)', os.path.basename(os.path.normpath(f))) or [None, '?'])[1]
    t0 = time.time()
    o = Scan(sys.argv[1], ver(sys.argv[1]))
    o.close()
    n = Scan(sys.argv[2], ver(sys.argv[2]))
    s = compare(o.fp, n)
    n.close()
    sys.stdout.reconfigure(encoding='utf-8')
    print(json.dumps(localize(s, sys.argv[3] if len(sys.argv) > 3 else 'en'), ensure_ascii=False, indent=1))
    print('%.1f s' % (time.time() - t0), file=sys.stderr)
