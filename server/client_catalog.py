"""The game client's own item list, read from its files, and the items it has that the server's catalogs do not know yet.

User request 2026-12-20: when a new client brings new ammunition, equipment, shields, cannons, ships, designs or shop packages, they
appear by themselves in the World Editor (marked "new from client <version>") and in the game's catalogs, with values from the client's
own data where it has them (sale value, stack size, slots, upgrade steps, ship HP / speed / cargo / price ...) and the closest known item's
values otherwise; the shop sells one once the World Editor gives it a price.

How the client defines items: IL2CPP-generated code, one big method per category (DarkOrbit.Equipment$$Initialize, Ammunition, Resource,
Ship, DroneItem, Pet, Booster, Currency, Module, Tech) that builds an attributes object per item: its lootId (a string literal stored at
+0x1c), class (a 'net.bigpoint.darkorbit.asset....Type' literal) and type literals, number fields, then traits (Sellable, Stackable,
Equipable, Upgradable, Slotable, Repairable ...). The scan finds these methods through global-metadata.dat and GameAssembly.dll's code
registration, then reads the method's machine code as a stream of events matched on fixed x86 encodings (no disassembler needed):
  string literal loads  A1 / 8B 05..3D / FF 35 <slot>   (the slot's initial value is the literal's metadata token: (5 << 29) | (index << 1) | 1)
  calls                 E8 <rel32>                      (named through the method table: trait constructors, Slot, ItemTraits.Add ...)
  double constants      F2 0F 10 <disp32>  F2 0F 11 <store>   (movsd xmm, [const] ; movsd [reg+off], xmm)
  int / byte stores     C7 <modrm> <off> <imm32>, C6 <modrm> <off> <imm8>
  register stores       89 <modrm> <off>                (the lootId store at +0x1c marks an item)
Some fields are set before the lootId (client-item-data-order): an item's run starts at the last attributes constructor before its lootId.
The scan is cached per client build in save/client_catalog/ (about 10 s once per new client; the panel warms it at start).

Standard library only (game_data.py, the game server and the panel use it).
"""
import bisect, glob, json, os, re, struct, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DATA = os.path.join(HERE, 'data')
SAVE = os.environ.get('OO_SAVE_DIR') or os.path.join(HERE, 'save')
CACHE_DIR = os.path.join(SAVE, 'client_catalog')
SCAN_VERSION = 4                     # bump when the scan's output changes: old caches are read again
CATEGORIES = ('Ammunition', 'Booster', 'Currency', 'DroneItem', 'Equipment', 'Module', 'Pet', 'Resource', 'Ship', 'Tech')
CLASS_PREFIX = 'net.bigpoint.darkorbit.'
LOOT_RX = re.compile(r'^[a-zA-Z]+_[a-zA-Z0-9][\w\-.+]*$')
TRAIT_WORDS = {'sellable', 'stackable', 'equipable', 'upgradable', 'slotable', 'repairable', 'currency_', 'recyclable'}
# a trait's own name, stored last in most of them: after it, the trait's numbers are over (the Module method has folded trait constructors)
TRAIT_END = {'SellableTrait': 'sellable', 'StackableTrait': 'stackable', 'EquipableTrait': 'equipable', 'UpgradableTrait': 'upgradable'}
LOOT_OFFSET = 0x1c                   # ItemAttributes.LootId


class ScanError(Exception):
    pass


# ---- reading the client's files
class _Metadata:
    """global-metadata.dat v29-31: string literals, names, images, types, methods (only what the scan needs)."""
    FIELDS = ('stringLiteral', 'stringLiteralData', 'string', 'events', 'properties', 'methods', 'parameterDefaultValues',
              'fieldDefaultValues', 'fieldAndParameterDefaultValueData', 'fieldMarshaledSizes', 'parameters', 'fields',
              'genericParameters', 'genericParameterConstraints', 'genericContainers', 'nestedTypes', 'interfaces',
              'vtableMethods', 'interfaceOffsets', 'typeDefinitions', 'images', 'assemblies')

    def __init__(self, path):
        b = self.b = open(path, 'rb').read()
        magic, self.version = struct.unpack_from('<Ii', b, 0)
        if magic != 0xFAB11BAF or not 29 <= self.version <= 31:
            raise ScanError('unsupported metadata (magic %x, version %d)' % (magic, self.version))
        self.h = {n: struct.unpack_from('<Ii', b, 8 + i * 8) for i, n in enumerate(self.FIELDS)}
        o, n = self.h['stringLiteral']
        d = self.h['stringLiteralData'][0]
        self.literals = [b[d + di:d + di + ln].decode('utf8', 'replace') for ln, di in struct.iter_unpack('<Ii', b[o:o + n - n % 8])]

    def s(self, i):
        o = self.h['string'][0] + i
        return self.b[o:self.b.index(b'\0', o)].decode('utf8', 'replace')

    def rows(self, name, fmt):
        o, n = self.h[name]
        k = struct.calcsize(fmt)
        return struct.iter_unpack(fmt, self.b[o:o + n - n % k])


class _PE:
    def __init__(self, path):
        b = self.b = open(path, 'rb').read()
        e = struct.unpack_from('<I', b, 0x3C)[0]
        if b[e:e + 4] != b'PE\0\0':
            raise ScanError('GameAssembly.dll is not a PE file')
        nsec, opt_size = struct.unpack_from('<H', b, e + 6)[0], struct.unpack_from('<H', b, e + 20)[0]
        opt = e + 24
        if struct.unpack_from('<H', b, opt)[0] != 0x10B:
            raise ScanError('GameAssembly.dll is not 32-bit')        # the x86 encodings below are 32-bit ones
        self.base = struct.unpack_from('<I', b, opt + 28)[0]
        self.sections = []
        for i in range(nsec):
            name, vsize, va, rsize, roff = struct.unpack_from('<8sIIII', b, opt + opt_size + i * 40)
            self.sections.append((self.base + va, max(vsize, rsize), roff, rsize))

    def off(self, va):
        for s_va, size, roff, rsize in self.sections:
            if s_va <= va < s_va + size:
                o = va - s_va
                return roff + o if o < rsize else None
        return None

    def va(self, off):
        for s_va, size, roff, rsize in self.sections:
            if roff <= off < roff + rsize:
                return s_va + off - roff
        return None

    def u32(self, va):
        o = self.off(va)
        return None if o is None or o + 4 > len(self.b) else struct.unpack_from('<I', self.b, o)[0]

    def codegen_pointers(self, module, count):
        """Il2CppCodeGenModule {moduleName*, methodPointerCount, methodPointers*} of the image -> its method addresses."""
        needle, start = module.encode() + b'\0', 0
        while True:
            o = self.b.find(needle, start)
            if o < 0:
                return None
            start = o + 1
            if o and self.b[o - 1]:
                continue
            ptr, p = struct.pack('<I', self.va(o) or 0), 0
            while True:
                q = self.b.find(ptr, p)
                if q < 0:
                    break
                p = q + 1
                if q % 4 or q + 12 > len(self.b):
                    continue
                cnt, mp = struct.unpack_from('<II', self.b, q + 4)
                mo = self.off(mp)
                if cnt == count and mo is not None:
                    return list(struct.unpack_from('<%dI' % cnt, self.b, mo))


_RX = {
    'lit': re.compile(rb'(?=(\xA1|\x8B[\x05\x0D\x15\x1D\x25\x2D\x35\x3D]|\xFF\x35)(.{4}))', re.S),
    'call': re.compile(rb'(?=\xE8(.{4}))', re.S),
    'dbl': re.compile(rb'(?=\xF2\x0F\x10[\x05\x0D\x15\x1D\x25\x2D\x35\x3D](.{4})\xF2\x0F\x11([\x40-\x43\x46\x47\x48-\x4B\x4E\x4F])(.))', re.S),
    'int': re.compile(rb'(?=\xC7([\x40-\x43\x46\x47])(.)(.{4}))', re.S),
    'int32': re.compile(rb'(?=\xC7([\x80-\x83\x86\x87])(.{4})(.{4}))', re.S),
    'byte': re.compile(rb'(?=\xC6([\x40-\x43\x46\x47])(.)(.))', re.S),
    'store': re.compile(rb'(?=\x89([\x40-\x43\x46\x47\x48-\x4B\x4E\x4F\x50-\x53\x56\x57\x58-\x5B\x5E\x5F\x70-\x73\x76\x77\x78-\x7B\x7E\x7F])(.))', re.S),
}


class _Client:
    def __init__(self, folder):
        meta = os.path.join(folder, 'DarkOrbit_Data', 'il2cpp_data', 'Metadata', 'global-metadata.dat')
        self.m = _Metadata(meta)
        self.pe = _PE(os.path.join(folder, 'GameAssembly.dll'))
        m = self.m
        # Il2CppImageDefinition: nameIndex, assemblyIndex, typeStart, typeCount, ...
        img = next(((r[2], r[3]) for r in m.rows('images', '<IiiIiIiIiI') if m.s(r[0]) == 'Assembly-CSharp.dll'), None)
        if not img:
            raise ScanError('no Assembly-CSharp image')
        types = list(m.rows('typeDefinitions', '<IIiiiiiIiiiiiiii8HII'))     # v31: 88 bytes
        methods = list(m.rows('methods', '<IiiIiiIHHHH'))                      # v31: 36 bytes
        first, count = img
        nmeth = sum(types[t][16] for t in range(first, first + count))
        ptrs = self.pe.codegen_pointers('Assembly-CSharp.dll', nmeth)
        if not ptrs:
            raise ScanError('no code registration for Assembly-CSharp')

        def tname(t):
            r, n, seen = types[t], m.s(types[t][0]), 0
            ns, d = m.s(r[1]), r[3]
            while 0 <= d < len(types) and seen < 8 and not ns:
                n, ns, d, seen = m.s(types[d][0]) + '.' + n, m.s(types[d][1]), types[d][3], seen + 1
            return (ns + '.' if ns else '') + n

        self.names, self.init = {}, {}
        for t in range(first, first + count):
            r = types[t]
            if r[9] < 0 or not r[16]:
                continue
            tn = None
            for mi in range(r[9], r[9] + r[16]):
                mrow = methods[mi]
                rid = mrow[6] & 0xFFFFFF
                a = ptrs[rid - 1] if 0 < rid <= len(ptrs) else 0
                if not a:
                    continue
                mn = m.s(mrow[0])
                tn = tn or tname(t)
                self.names.setdefault(a, tn + '$$' + mn)
                if mn == 'Initialize' and m.s(r[1]) == 'DarkOrbit' and m.s(r[0]) in CATEGORIES:
                    self.init[m.s(r[0])] = max(self.init.get(m.s(r[0]), 0), a)
        self.sorted = sorted(set(ptrs) - {0})
        self._lit = {}

    def lit(self, slot):
        if slot not in self._lit:
            v = self.pe.u32(slot)
            s = None
            if v and v & 1 and v >> 29 == 5:
                i = (v & 0x1FFFFFFE) >> 1
                if i < len(self.m.literals):
                    s = self.m.literals[i]
            self._lit[slot] = s
        return self._lit[slot]

    def events(self, start):
        """The method's events in code order: (pos, kind, value...)."""
        i = bisect.bisect_right(self.sorted, start)
        end = self.sorted[i] if i < len(self.sorted) else start + 0x100000
        o0 = self.pe.off(start)
        code = self.pe.b[o0:o0 + (end - start)]
        ev = []
        u32, s32 = (lambda x: struct.unpack('<I', x)[0]), (lambda x: struct.unpack('<i', x)[0])
        for mt in _RX['lit'].finditer(code):
            s = self.lit(u32(mt.group(2)))
            if s is not None:
                ev.append((mt.start(), 'lit', s, len(mt.group(1)) + 4))
        for mt in _RX['call'].finditer(code):
            n = self.names.get((start + mt.start() + 5 + s32(mt.group(1))) & 0xFFFFFFFF)
            if n:
                ev.append((mt.start(), 'call', n))
        for mt in _RX['dbl'].finditer(code):
            o = self.pe.off(u32(mt.group(1)))
            if o is not None and o + 8 <= len(self.pe.b):
                v = struct.unpack_from('<d', self.pe.b, o)[0]
                if v == v and abs(v) < 1e300:
                    ev.append((mt.start(), 'dbl', mt.group(3)[0], v))
        # the instructions found so far are certain (their address operand resolved): a number store matched inside one of them is
        # a false match of its bytes (they differed between 1.1.120 and 1.1.121 builds of the same item)
        spans = sorted((e[0], e[0] + (e[3] if e[1] == 'lit' else 5 if e[1] == 'call' else 12)) for e in ev)
        starts = [x[0] for x in spans]

        def inside(pos):
            i = bisect.bisect_right(starts, pos) - 1
            return i >= 0 and spans[i][0] < pos < spans[i][1]
        for mt in _RX['int'].finditer(code):
            if not inside(mt.start()):
                ev.append((mt.start(), 'int', mt.group(2)[0], s32(mt.group(3))))
        for mt in _RX['int32'].finditer(code):
            off = s32(mt.group(2))
            if 0 <= off < 0x1000 and not inside(mt.start()):
                ev.append((mt.start(), 'int', off, s32(mt.group(3))))
        for mt in _RX['byte'].finditer(code):
            if not inside(mt.start()):
                ev.append((mt.start(), 'byte', mt.group(2)[0], mt.group(3)[0]))
        for mt in _RX['store'].finditer(code):
            if mt.group(2)[0] == LOOT_OFFSET and not inside(mt.start()):
                ev.append((mt.start(), 'store', LOOT_OFFSET))
        ev.sort(key=lambda e: e[0])
        return ev


def _is_boundary(name):
    """An attributes object's constructor (an item's run starts at the last one before its lootId)."""
    return name.endswith('$$.ctor') and 'Trait' not in name and not name.startswith('DarkOrbit.Slot$$')


def _items(ev, category):
    """Split one Initialize method's events into items: {lootId: entry}."""
    loot_at = []
    stores = [e[0] for e in ev if e[1] == 'store']
    for k, e in enumerate(ev):
        if e[1] != 'lit' or not LOOT_RX.match(e[2]) or e[2].endswith('_'):
            continue
        j = bisect.bisect_left(stores, e[0] + e[3])
        if j < len(stores) and stores[j] - (e[0] + e[3]) <= 9:
            loot_at.append(k)
    out = {}
    for n, k in enumerate(loot_at):
        prev = loot_at[n - 1] if n else -1
        start = k
        for q in range(k - 1, prev, -1):
            if ev[q][1] == 'call' and _is_boundary(ev[q][2]):
                start = q + 1
                break
        nxt = loot_at[n + 1] if n + 1 < len(loot_at) else len(ev)
        end = nxt
        for q in range(nxt - 1, k, -1):           # up to the next item's attributes constructor
            if ev[q][1] == 'call' and _is_boundary(ev[q][2]):
                end = q
                break
        loot = ev[k][2]
        if loot in out:
            continue
        out[loot] = _entry(ev[start:k], ev[k + 1:end], category)
    return out


def _entry(pre, run, category):
    """One item's client data in the client_items.json shape + 'fields' (number fields of the attributes object by offset), 'strings'."""
    d = {'category': category}
    fields, strings = {}, []

    def num(e):                                   # the last store of a field wins (some are cleared first, then set)
        if e[1] == 'int':
            fields['i%x' % e[2]] = e[3]
        elif e[1] == 'byte':
            fields['b%x' % e[2]] = e[3]
        elif e[1] == 'dbl':
            fields['d%x' % e[2]] = e[3]

    for e in pre:
        num(e)
    trait = None
    up = slot = None
    ups, equip = [], False
    closed = after_slots = False
    seq = []
    for e in run:
        kind = e[1]
        if kind == 'call':
            n = e[2]
            equip = False                          # Equipable: a named call inside it builds a bonus object (Ouroboros DAMAGE 5%)
            if n.endswith('Trait$$.ctor') or n.endswith('ItemTraits$$.ctor'):
                closed = False
                trait = n.split('$$')[0].split('.')[-1]
                equip = trait == 'EquipableTrait'      # its list ends at the trait's own name ('equipable')
                if trait == 'UpgradableTrait':
                    up = {}
                    ups.append(up)
                elif trait == 'RepairableTrait':
                    d['repair'] = {}
            elif n == 'DarkOrbit.Slot$$.ctor' and trait == 'SlotableTrait':
                slot = [None, None]
                d.setdefault('_slots', []).append(slot)
            continue
        if kind == 'lit':
            s = e[2]
            if s not in strings:
                strings.append(s)
            if trait == 'SlotableTrait' or after_slots:
                seq.append(s)
            if s == 'slotable':
                after_slots, seq[:] = True, []
            if trait in TRAIT_END and s == TRAIT_END[trait] and trait != 'EquipableTrait':
                closed = True
            if trait is None:
                if s.startswith(CLASS_PREFIX) and 'class_name' not in d:
                    d['class_name'] = s.split('.')[-1]
                    d['class_path'] = s
                elif 'class_name' in d and 'type' not in d and s != d['class_path']:
                    d['type'] = s
            elif trait == 'EquipableTrait' and equip:
                if s == 'equipable':
                    equip = False
                elif s.isupper() and s not in d.setdefault('equippable', []):
                    d['equippable'].append(s)
            elif trait == 'UpgradableTrait' and up is not None and s not in TRAIT_WORDS:
                if s.endswith('_CALCULATION'):
                    up.setdefault('calc', s)
                elif s.isupper():
                    up.setdefault('type', s)
            elif trait == 'RepairableTrait' and s.startswith('currency_') and s != 'currency_':
                d['repair'].setdefault('0x20', s)
            elif trait == 'SlotableTrait' and slot is not None and slot[0] is None and not s.startswith(CLASS_PREFIX) and s not in TRAIT_WORDS:
                slot[0] = s
            continue
        if trait is None:
            num(e)
        elif closed:
            continue
        elif trait == 'SellableTrait' and kind == 'dbl':     # levelled items (P.E.T. protocols ...): the last level's, as client_items.json
            d['selling'] = e[3]
        elif trait == 'StackableTrait' and kind == 'dbl':
            d['stack'] = e[3]
        elif trait == 'UpgradableTrait' and up is not None:
            if kind == 'dbl':
                up.setdefault('percent', e[3])
            elif kind == 'int' and e[2] == 0x18:
                up.setdefault('maximum', e[3])
        elif trait == 'RepairableTrait' and kind == 'dbl':
            d['repair'].setdefault('0x%x' % e[2], e[3])
        elif trait == 'SlotableTrait' and slot is not None and kind == 'int' and e[2] == 0x10 and slot[1] is None:
            slot[1] = e[3]
    sl = d.pop('_slots', None)
    if sl:
        d['slots'] = {n: s for n, s in sl if n and s is not None}
    if fields:
        d['fields'] = fields
    if strings:
        d['strings'] = strings
    if seq:                                      # a ship's abilities follow its slots: NAME, duration, cooldown (each literal is loaded twice)
        runs, out = [], []
        for x in seq:
            if runs and runs[-1][0] == x:
                runs[-1][1] += 1
            else:
                runs.append([x, 1])
        for x, n in runs:
            out += [x] * ((n + 1) // 2)
        sk = []
        for i in range(len(out) - 2):
            if re.match(r'^[A-Z][A-Z0-9_]+$', out[i]) and re.match(r'^\d*$', out[i + 1]) and re.match(r'^\d*$', out[i + 2]):
                sk.append({'name': out[i], 'duration': out[i + 1], 'cooldown': out[i + 2]})
        if sk:
            d['skills'] = sk
    if ups:                                      # one per kind (a drone repeats them per level: the last level's, as client_items.json)
        by = {}
        for u in ups:
            if u.get('type'):
                u.setdefault('calc', 'LINEAR_CALCULATION')
                by.pop(u['type'], None)
                by[u['type']] = u
        order = []
        for u in ups:
            if u.get('type') and u['type'] not in order:
                order.append(u['type'])
        d['upgrade'] = [by[t] for t in order]
    return d


# ---- the client's game.xml (drone and P.E.T. design ids: what the server sends for an appearance in space)
XML_BUNDLE = os.path.join('DarkOrbit_Data', 'StreamingAssets', 'aa', 'BuildTarget', 'xml_assets_all.bundle')


def _lz4(src):
    out, i, n = bytearray(), 0, len(src)
    while i < n:
        t = src[i]
        i += 1
        ln = t >> 4
        if ln == 15:
            while True:
                b = src[i]
                i += 1
                ln += b
                if b != 255:
                    break
        out += src[i:i + ln]
        i += ln
        if i >= n:
            break
        off = src[i] | (src[i + 1] << 8)
        i += 2
        m = t & 15
        if m == 15:
            while True:
                b = src[i]
                i += 1
                m += b
                if b != 255:
                    break
        m += 4
        s = len(out) - off
        while m > 0:                              # an overlapping match repeats the last `off` bytes
            k = min(off, m)
            out += out[s:s + k]
            m -= k
    return bytes(out)


def _unityfs(path):
    """The data of a UnityFS asset bundle (LZ4 / uncompressed blocks; Unity 2022)."""
    b = open(path, 'rb').read()
    if b[:8] != b'UnityFS\0':
        raise ScanError('not a UnityFS bundle')
    ver = struct.unpack_from('>I', b, 8)[0]
    o = b.index(b'\0', b.index(b'\0', 12) + 1) + 1
    size, csz, usz, flags = struct.unpack_from('>qIII', b, o)
    o += 20
    if ver >= 7:
        o = (o + 15) // 16 * 16
    if flags & 0x80:
        bi = b[len(b) - csz:]
    else:
        bi, o = b[o:o + csz], o + csz
    if flags & 0x3F in (2, 3):
        bi = _lz4(bi)
    elif flags & 0x3F:
        raise ScanError('bundle compression %d' % (flags & 0x3F))
    nb = struct.unpack_from('>i', bi, 16)[0]
    blocks = [struct.unpack_from('>IIH', bi, 20 + k * 10) for k in range(nb)]
    if flags & 0x200:
        o = (o + 15) // 16 * 16
    data = bytearray()
    for u, c, f in blocks:
        chunk, o = b[o:o + c], o + c
        data += _lz4(chunk) if f & 0x3F in (2, 3) else chunk if not f & 0x3F else b''
    return bytes(data)


def _norm(s):
    return re.sub(r'[\s_]+', '-', s.strip().lower())


def _xml_ids(folder):
    """{'drone': {name: [id]}, 'pet': {name: [id]}} from game.xml: drone designs <design id assetId>, P.E.T. appearances <asset id
    comment> with their display2D picture key (items.json drone_designs ids / pet.designs: 140 of 174 and 118 of 125 known ones found
    by name, none wrong)."""
    txt = _unityfs(os.path.join(folder, XML_BUNDLE)).decode('utf8', 'replace')
    drone, pet = {}, {}
    for m in re.finditer(r'<design id="(\d+)" assetId="([^"]+)"', txt):
        drone.setdefault(_norm(m.group(2)), []).append(int(m.group(1)))
    for m in re.finditer(r'<asset id="(\d+)"([^>]*)>(.*?)</asset>', txt, re.S):
        names = set(_norm(c) for c in re.findall(r'comment="([^"]+)"', m.group(2)))
        names |= set(_norm(v) for v in re.findall(r'selector="display2D"[^>]*values="([^",]+)', m.group(3)))
        for n in list(names):
            names.add(n[4:] if n.startswith('pet-') else n)
        for n in names:
            pet.setdefault(n, []).append(int(m.group(1)))
    return {'drone': drone, 'pet': pet}


def design_id(xml, loot):
    """A new drone / P.E.T. design's game.xml id by its name (None when the name matches no single id)."""
    if loot.startswith('drone_designs_'):
        s, table = _norm(loot[len('drone_designs_'):]), (xml or {}).get('drone') or {}
        keys = (s, 'drone-' + s)
    elif loot.startswith('pet_designs_'):
        s, table = _norm(loot[len('pet_designs_'):]), (xml or {}).get('pet') or {}
        keys = (s, s[4:] if s.startswith('pet-') else s, 'pet-' + s)
    else:
        return None
    found = set()
    for k in keys:
        found |= set(table.get(k) or ())
    return found.pop() if len(found) == 1 else None


# ---- the active client and the cache
def version_of(folder):
    """x.y.z from the folder name (DarkOrbit_Version1.1.121), None without one (the scan reads the client's own 'DarkOrbit Unity Client x.y.z')."""
    m = re.search(r'(\d+\.\d+\.\d+)', os.path.basename(os.path.normpath(folder or '')))
    return m.group(1) if m else None


def _vkey(v):
    return tuple(int(x) for x in re.findall(r'\d+', v or '')) or (0,)


def active_folder():
    """The client the panel uses: OO_CLIENT_FOLDER (the panel sets it, its game servers inherit it), else save/panel.json client_folder,
    else the newest DarkOrbit_Version* folder of the project or a folder in it (panel/client.py resolve without a setting)."""
    f = os.environ.get('OO_CLIENT_FOLDER')
    if f and os.path.isfile(os.path.join(f, 'GameAssembly.dll')):
        return f
    try:
        with open(os.path.join(SAVE, 'panel.json'), encoding='utf8') as fh:
            f = (json.load(fh) or {}).get('client_folder')
        if isinstance(f, str) and f:                  # the panel uses the chosen folder as it is: no other client's items then
            return f if os.path.isfile(os.path.join(f, 'GameAssembly.dll')) else None
    except (OSError, ValueError, AttributeError):
        pass
    root = glob.escape(ROOT)
    found = [d for pat in (os.path.join(root, 'DarkOrbit*'), os.path.join(root, '*', 'DarkOrbit*'))
             for d in glob.glob(pat) if os.path.isfile(os.path.join(d, 'GameAssembly.dll'))]
    return max(found, key=lambda d: _vkey(version_of(d))) if found else None


def _stamp(folder):
    """What identifies a client build: size and time of its code and metadata files."""
    out = []
    for p in ('GameAssembly.dll', os.path.join('DarkOrbit_Data', 'il2cpp_data', 'Metadata', 'global-metadata.dat')):
        st = os.stat(os.path.join(folder, p))
        out.append('%d-%d' % (st.st_size, int(st.st_mtime)))
    return '_'.join(out)


def _cache_file(folder):
    return os.path.join(CACHE_DIR, 'client_%s_%s.json' % (version_of(folder) or 'unknown', _stamp(folder)))


_LOCK = threading.Lock()
_MEM = {}


def scan(folder, use_cache=True):
    """{'version', 'folder', 'stamp', 'items': {lootId: entry}, 'took'} of the client folder (cached per build)."""
    folder = os.path.normpath(folder)
    with _LOCK:
        try:
            key = _cache_file(folder)
        except OSError as e:
            raise ScanError('client files: %s' % e)
        if use_cache and key in _MEM:
            return _MEM[key]
        if use_cache and os.path.isfile(key):
            try:
                with open(key, encoding='utf8') as fh:
                    d = json.load(fh)
                if d.get('scan_version') == SCAN_VERSION:
                    _MEM[key] = d
                    return d
            except (OSError, ValueError):
                pass
        t = time.time()
        c = _Client(folder)
        items = {}
        for cat in CATEGORIES:
            if cat in c.init:
                for loot, e in _items(c.events(c.init[cat]), cat).items():
                    items.setdefault(loot, e)
        if not items:
            raise ScanError('no items found in the client code')
        try:
            xml = _xml_ids(folder)
        except (OSError, ValueError, ScanError, struct.error, IndexError) as e:
            xml = {'error': '%s: %s' % (type(e).__name__, e)}
        own = next((m.group(1) for m in map(re.compile(r'^DarkOrbit Unity Client (\d+\.\d+\.\d+)$').match, c.m.literals) if m), None)
        d = {'scan_version': SCAN_VERSION, 'version': own or version_of(folder), 'folder': folder, 'stamp': _stamp(folder),
             'took': round(time.time() - t, 1), 'items': items, 'xml': xml}
        try:
            os.makedirs(CACHE_DIR, exist_ok=True)
            tmp = key + '.tmp'
            with open(tmp, 'w', encoding='utf8') as fh:
                json.dump(d, fh, ensure_ascii=False, separators=(',', ':'))
            os.replace(tmp, key)
        except OSError:
            pass
        _MEM[key] = d
        return d


def cached(folder=None):
    """The active (or given) client's scan if it is in the cache already (no scan), else None."""
    folder = folder or active_folder()
    if not folder:
        return None
    try:
        key = _cache_file(os.path.normpath(folder))
    except OSError:
        return None
    if key in _MEM:
        return _MEM[key]
    if os.path.isfile(key):
        try:
            return scan(folder)
        except (ScanError, OSError, ValueError):
            return None
    return None



# ---- what is new, and the rows the server's tables get for it
FILES = ('client_items.json', 'items.json', 'particle.json')
OFF = ('0', 'false', 'no', 'off')
# client_items.json keys read from the attributes object's number fields: the field is learned from the items both lists know
# (ships 1.1.120: uid +0x4c, model +0x90, hp +0x64, speed +0x94, cargo +0x78, price +0x38), so a new client's moved field is found again
LEARN_KEYS = ('uid', 'model', 'hp', 'speed', 'cargo', 'price')
# the server tables a new item gets a row in: (file, path, lootId prefix, client classes). The row is the closest known item's (_sibling),
# only its keys most rows of the table have (an item's own perks such as LF-4-HP's hp_per_laser or a ship's bonus are not copied), and every
# number a client field holds for the known items is the client's own (_learn: lasers damage, generators shield / absorb / speed, ships
# hp / slots / cargo / speed, rockets damage, particle cannon base damage and ship bonus, breaker defense, drive damage ...)
TABLES = (
    ('items.json', ('lasers',), 'equipment_weapon_laser_', ('LaserType',)),
    ('items.json', ('laser_ammo',), 'ammunition_laser_', ('AmmunitionType',)),
    ('items.json', ('rockets',), 'ammunition_rocket_', ('AmmunitionType',)),
    ('items.json', ('combat_items', 'launcher_ammo'), 'ammunition_rocketlauncher_', ('AmmunitionType',)),
    ('items.json', ('shield_generators',), 'equipment_generator_shield_', ('ShieldType',)),
    ('items.json', ('speed_generators',), 'equipment_generator_speed_', ('EngineType',)),
    ('items.json', ('repair_robots',), 'equipment_extra_repbot_', ('RobotType',)),
    ('items.json', ('ships',), 'ship_', ('ShipType',)),
    ('items.json', ('boosters', 'kinds'), 'booster_', ('ExtraType',)),        # a booster's row is its effects: all of the closest one's
    ('items.json', ('drone_designs',), 'drone_designs_', ('DroneDesignType', 'DroneCustomizationType')),
    ('items.json', ('pet', 'designs'), 'pet_designs_', ('PetCustomizationType',)),
    ('particle.json', ('cannons',), 'equipment_weapon_cannon_', ('CannonType',)),
    ('particle.json', ('breakers',), 'equipment_cannon_shield_', ('CannonShieldType',)),
    ('particle.json', ('slugs',), 'ammunition_slug_', ('AmmunitionType',)),
    ('particle.json', ('drives',), 'equipment_weapon_drive_', ('DriveType',)),
    ('particle.json', ('lenses',), 'equipment_lens_', ('LensType',)),
)
NOT_COPIED = ('name', 'source', 'id')                # a row's own name / source note / a game.xml id (+ a ship row's 'base': its design's base ship)
CORE_SHARE = 0.6                                     # a key is copied when more rows of its table have it
ALL_KEYS = (('boosters', 'kinds'),)                  # tables whose rows are each item's own effect list: the closest row whole
# the World Editor section where a table's rows are edited (panel worlds.SECTIONS)
EDITOR = {'lasers': 'weapons', 'laser_ammo': 'weapons', 'rockets': 'weapons', 'launcher_ammo': 'weapons', 'shield_generators': 'weapons',
          'speed_generators': 'weapons', 'ships': 'ships', 'drone_designs': 'designs', 'designs': 'designs'}
EMPTY = {'version': None, 'folder': None, 'client_items': {}, 'rows': {}, 'new': {}, 'error': None}


def _load(file):
    with open(os.path.join(DATA, file), encoding='utf8') as fh:
        return json.load(fh)


def _get(d, path):
    for p in path:
        d = d.get(p) if isinstance(d, dict) else None
    return d if isinstance(d, dict) else None


def _common(a, b):
    n = 0
    for x, y in zip(a, b):
        if x != y:
            break
        n += 1
    return n


SCALES = (1, 0.01, 100, 0.001, 1000)


def _learn(pairs):
    """[(client fields, known value)] -> (field, scale) when one client field times the scale equals the known value in most pairs
    (at least 70% of 4 or more, or all of 2 or 3), else None."""
    from collections import Counter
    c, n = Counter(), 0
    for fields, v in pairs:
        if isinstance(v, bool) or not isinstance(v, (int, float)):
            continue
        n += 1
        for f, x in fields.items():
            if isinstance(x, (int, float)):
                for sc in SCALES:
                    if abs(x * sc - v) <= 1e-9 * max(1, abs(v)):
                        c[(f, sc)] += 1
    if n < 2 or not c:
        return None
    (f, sc), k = c.most_common(1)[0]
    return (f, sc) if (k >= 0.7 * n if n >= 4 else k == n) else None


def _value(fields, learned):
    f, sc = learned
    x = fields[f] * sc
    return int(round(x)) if sc != 1 and abs(x - round(x)) < 1e-9 else (round(x, 6) if sc != 1 else fields[f])


def _client_entry(e, learned):
    out = {k: e[k] for k in ('type', 'class_name') if k in e}
    f = e.get('fields') or {}
    for k in LEARN_KEYS:                         # a class the server knows: its own fields only; a new class: what all classes share
        lk = learned.get((e.get('class_name'), k)) if e.get('class_name') in learned.get('classes', ()) else learned.get((None, k))
        if lk and lk[0] in f:
            out[k] = _value(f, lk)
    for k in ('skills', 'selling', 'stack', 'equippable', 'upgrade', 'repair', 'slots'):
        if e.get(k) not in (None, [], {}):
            out[k] = e[k]
    return out


def _num_gap(a, b):
    """How far the last numbers of two lootIds are apart (REP-4 is closer to REP-3 than to REP-S)."""
    x, y = re.findall(r'\d+', a), re.findall(r'\d+', b)
    return abs(int(x[-1]) - int(y[-1])) if x and y else 10 ** 9


def _sibling(loot, e, candidates, base):
    """The known item closest to the new one: same client type, then the longest common lootId start + end (MR-A02 -> MR-C02,
    UL-Midas-Citadel+ -> UL-Helios-Citadel+), then the same class."""
    best, key = None, None
    for c in candidates:
        b = base.get(c) or {}
        k = (b.get('type') == e.get('type'), _common(loot, c) + _common(loot[::-1], c[::-1]), b.get('class_name') == e.get('class_name'),
             -_num_gap(loot, c), -abs(len(c) - len(loot)), c)
        if key is None or k > key:
            best, key = c, k
    return best


def _tokens(loot):
    return re.split(r'[_-]', loot)


def _token_rule(rows, k):
    """A text key that is one part of the lootId in the known rows (particle cannons: type 'helios' and quality 'c' of
    ..._c-helios) -> that part's place (from the start), else None."""
    from collections import Counter
    c, n = Counter(), 0
    for l, r in rows.items():
        v = r.get(k)
        if isinstance(v, str):
            n += 1
            t = _tokens(l)
            if v in t:
                c[t.index(v)] += 1
    if n < 2 or not c:
        return None
    i, m = c.most_common(1)[0]
    return i if m >= 0.9 * n else None


def _row(table, loot, e, sib, sc, path):
    """A table row for the new item (see TABLES)."""
    import copy
    rows = {l: r for l, r in table.items() if isinstance(r, dict) and not l.startswith('_')}
    src = rows[sib]
    skip = NOT_COPIED + (('base',) if path == ('ships',) else ())
    if path in ALL_KEYS:
        keys = [k for k in src if not k.startswith('_') and k not in skip]
    else:
        have = {}
        for r in rows.values():
            for k in r:
                have[k] = have.get(k, 0) + 1
        keys = [k for k, n in have.items() if n > CORE_SHARE * len(rows) and not k.startswith('_') and k not in skip]
    f, row = e.get('fields') or {}, {}
    for k in keys:
        lk = _learn([((sc.get(l) or {}).get('fields') or {}, r.get(k)) for l, r in rows.items() if l in sc])
        ti = _token_rule(rows, k)
        if lk and lk[0] in f:
            row[k] = _value(f, lk)                     # the client's own number
        elif ti is not None and ti < len(_tokens(loot)):
            row[k] = _tokens(loot)[ti]                 # the item's own name part
        elif k in src:
            row[k] = copy.deepcopy(src[k])             # the closest item's
    return row


def derive(sc, base_items=None, files=None):
    """The scan against the server's own data -> {'client_items': {lootId: entry}, 'rows': {'items.json': {'/path': {lootId: row}}},
    'new': {lootId: {...}}}. base_items / files: the standard data (tests give their own)."""
    base = base_items if base_items is not None else _load('client_items.json')['items']
    files = files or {f: _load(f) for f in FILES if f != 'client_items.json'}
    items = sc['items']
    learned = {'classes': {b.get('class_name') for b in base.values()}}
    for k in LEARN_KEYS:
        pairs_all, by = [], {}
        for l, b in base.items():
            if k in b and l in items:
                p = ((items[l].get('fields') or {}), b[k])
                by.setdefault(b.get('class_name'), []).append(p)
                pairs_all.append(p)
        for cls, pairs in by.items():
            lk = _learn(pairs)
            if lk:
                learned[(cls, k)] = lk
        lk = _learn(pairs_all)
        if lk:
            learned[(None, k)] = lk
    out = {'client_items': {}, 'rows': {}, 'new': {}}
    ver = sc.get('version')
    for loot, e in sorted(items.items()):
        if loot in base or e.get('category') == 'Currency' or not e.get('class_name'):
            continue
        ce = _client_entry(e, learned)
        out['client_items'][loot] = ce
        info = {'version': ver, 'category': e.get('category'), 'class_name': e.get('class_name'), 'type': e.get('type'), 'tables': [],
                'sibling': None, 'selling': e.get('selling'), 'price': ce.get('price')}
        for s in e.get('strings') or ():  # the client's second key for the same item (designs by model shipId_N, payment items)
            if re.match(r'^(shipId|paymentItem)_\d+$', s) and s not in base and s not in items:
                if s.startswith('shipId_') and ce.get('model') is not None and s != 'shipId_%s' % ce['model']:
                    continue
                out['client_items'].setdefault(s, dict(ce))
                info.setdefault('aliases', []).append(s)
        for file, path, prefix, classes in TABLES:
            if not loot.startswith(prefix) or e.get('class_name') not in classes or (path == ('ships',) and '_design_' in loot):
                continue
            table = _get(files.get(file) or {}, path)
            if not table:
                continue
            route = '/' + '/'.join(path)
            if path in (('drone_designs',), ('pet', 'designs')):     # an appearance needs its game.xml id; a drone design its slot
                did = design_id(sc.get('xml'), loot)
                if did is None:
                    info.setdefault('missing', []).append(path[-1])
                    continue
                row = did if path == ('pet', 'designs') else \
                    {'id': did, 'slot': 'design' if e.get('class_name') == 'DroneDesignType' else 'visual'}
            else:
                cands = [l for l, r in table.items() if l in base and base[l].get('class_name') in classes and isinstance(r, dict)]
                if not cands:
                    continue
                sib = _sibling(loot, e, cands, base)
                row = _row(table, loot, e, sib, items, path)
                info['sibling'] = sib
                if path == ('ships',):    # a new ship: the client's own slots and stats (its design-free base values)
                    sl = ce.get('slots') or {}
                    for k, ck in (('laser', 'lasers'), ('generators', 'generators'), ('extra', 'extras')):
                        if ck in sl:
                            row[k] = sl[ck]
                    for k, ck in (('hp', 'hp'), ('cargo', 'cargo'), ('base_speed', 'speed')):
                        if ce.get(ck) is not None:
                            row[k] = ce[ck]
            out['rows'].setdefault(file, {}).setdefault(route, {})[loot] = row
            info['tables'].append('%s:%s' % (file, route))
            info['editor'] = EDITOR.get(path[-1])
        if loot.startswith('ship_') and '_design_' in loot:
            info['editor'] = 'designs'
        out['new'][loot] = info
    return out


def merge(file, data, add):
    """data (a standard data file's content) + the client's new items (in place; nothing known is replaced) -> data."""
    if not add or not isinstance(data, dict):
        return data
    if file == 'client_items.json':
        its = data.get('items')
        if isinstance(its, dict):
            for l, e in add.get('client_items', {}).items():
                its.setdefault(l, e)
        return data
    for route, rows in (add.get('rows', {}).get(file) or {}).items():
        t = data
        for p in route.strip('/').split('/'):
            t = t.get(p) if isinstance(t, dict) else None
        if isinstance(t, dict):
            for l, r in rows.items():
                t.setdefault(l, r)
    return data


_ADD = {'key': None, 'value': None, 'checked': 0.0}


def additions(folder=None, wait=True):
    """The active client's new items (EMPTY without a client, when OO_CLIENT_CATALOG=0, or when the scan fails: 'error').
    wait=False: no scan now when the build is not in the cache yet (the caller shows 'reading the client').
    Kept in memory; checked again at most every 2 s (a client switch in the panel, a data update)."""
    if (os.environ.get('OO_CLIENT_CATALOG') or '').lower() in OFF:
        return EMPTY
    now = time.time()
    if _ADD['value'] is not None and folder is None and now - _ADD['checked'] < 2:
        return _ADD['value']
    f = folder or active_folder()
    if not f:
        return EMPTY
    try:
        key = (os.path.normpath(f), _stamp(f), tuple(os.path.getmtime(os.path.join(DATA, x)) for x in FILES))
    except OSError as e:
        return dict(EMPTY, error=str(e))
    if key == _ADD['key'] and _ADD['value'] is not None:
        _ADD['checked'] = now
        return _ADD['value']
    if not wait and cached(f) is None:
        return dict(EMPTY, folder=f, version=version_of(f), pending=True)
    try:
        sc = scan(f)
        v = dict(derive(sc), version=sc.get('version'), folder=f, error=None)
    except (ScanError, OSError, ValueError, KeyError, struct.error) as e:
        v = dict(EMPTY, folder=f, version=version_of(f), error='%s: %s' % (type(e).__name__, e))
    if folder is None:
        _ADD.update(key=key, value=v, checked=now)
    return v


def new_items():
    """{lootId: info} of the active client's new items (the World Editor's marks)."""
    return additions().get('new') or {}

if __name__ == '__main__':                                  # python client_catalog.py <client folder> [lootId ...]
    import sys
    f = sys.argv[1] if len(sys.argv) > 1 else active_folder()
    d = scan(f, use_cache=False)
    print(d['version'], len(d['items']), 'items in', d['took'], 's')
    for l in sys.argv[2:]:
        print(l, json.dumps(d['items'].get(l), ensure_ascii=False))
    a = derive(d)
    print('new items:', len(a['new']))
    for l, i in a['new'].items():
        print(' ', l, json.dumps(i, ensure_ascii=False), json.dumps(a['client_items'][l], ensure_ascii=False)[:300])
