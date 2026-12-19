"""Name style on real servers (player request 2026-10-31: "the names look like something an AI would invent"). The ratios were counted from the 1,618 names of the
9 servers in dostats.info (tr3 de2 pl3 ru1 es1 fr1 int1 gbl6 mx1): 52% of the names have a non-ASCII letter, 25% are only letters
and digits, 6% end with a [CLAN] tag; the most common decorations are -»...«-, -=...=-, .:...:., **...**, ツ, ᵀᴹ, look-alikes in place of letters (Λ Σ Я И Ø
Ł Ð), small caps (ᴀʙᴄ), ㅤ in place of a space. The generator decorates the ASCII name (personality.generate_name) in this style; sade() undoes the decoration
(it recognizes "-»Ajαх«-" in chat when someone addresses "Ajax").
"""
import re
import unicodedata

# decoration ratio of the language's names (close to the share of non-ASCII names on its server)
STYLE_RATE = {'tr': 0.5, 'de': 0.6, 'pl': 0.45, 'ru': 0.55, 'es': 0.4, 'fr': 0.45, 'pt': 0.4, 'en': 0.45}

WRAPS = ((15, '-»', '«-'), (6, '-=', '=-'), (4, '.:', ':.'), (2, '.::', '::.'), (5, '**', '**'), (5, '*', '*'), (4, '#', ''),
         (2, '×', '×'), (2, '==', '=='), (2, '--', '--'), (4, '-', '-'), (1, '((', '))'), (1, '..', '..'), (2, '★', '★'),
         (1, '亗', '亗'), (1, 'ッ', 'ッ'), (1, '【', '】'), (1, '「', '」'), (1, '_', '_'), (1, '˘°*', '*°˘'), (1, '٠', '٠'),
         (1, '•', '•'), (1, '†', '†'))
SUFFIXES = ((4, 'ツ'), (3, 'ᵀᴹ'), (3, '™'), (1, '彡'), (1, '☆'), (1, '®'), (1, '亗'))
SEPARATORS = ('ㅤ', 'ㅤ', '　', '×', '_', '.', '•', '-')          # between two words
# capital look-alikes (Λ Σ Я ...) and fancy lowercase (α є я ...); small caps (ᴀ ʙ ᴄ)
UPPER_LOOKALIKES = {'A': 'ΛΔ', 'B': 'β', 'C': 'Ç', 'D': 'ÐĐ', 'E': 'ΣΞ', 'G': 'Ģ', 'H': 'Ħ', 'I': 'Ι', 'K': 'Ķ', 'L': 'Ł', 'N': 'И',
         'O': 'ØΘ', 'R': 'Я', 'S': 'ŞŠ', 'T': 'ŦƬ', 'U': 'Ц', 'W': 'Ш', 'Y': '¥', 'Z': 'Ź'}
LOWER_LOOKALIKES = {'a': 'α', 'b': 'в', 'c': '¢', 'e': 'єε', 'h': 'н', 'i': 'ι', 'k': 'кĸ', 'l': 'łℓ', 'm': 'м', 'n': 'ηи', 'o': 'σø',
         'p': 'ρ', 'r': 'я', 's': 'ѕ', 't': 'т', 'u': 'υ', 'w': 'ω', 'y': 'у', 'x': 'х'}
SMALL_CAPS = dict(zip('abcdefghijklmnopqrstuvwxyz', 'ᴀʙᴄᴅᴇꜰɢʜɪᴊᴋʟᴍɴᴏᴘqʀꜱᴛᴜᴠᴡxʏᴢ'))
CYRILLIC = (('shch', 'щ'), ('sh', 'ш'), ('ch', 'ч'), ('zh', 'ж'), ('kh', 'х'), ('ts', 'ц'), ('yu', 'ю'), ('ya', 'я'), ('yo', 'ё'),
         ('a', 'а'), ('b', 'б'), ('v', 'в'), ('g', 'г'), ('d', 'д'), ('e', 'е'), ('z', 'з'), ('i', 'и'), ('y', 'й'), ('k', 'к'),
         ('l', 'л'), ('m', 'м'), ('n', 'н'), ('o', 'о'), ('p', 'п'), ('r', 'р'), ('s', 'с'), ('t', 'т'), ('u', 'у'), ('f', 'ф'),
         ('h', 'х'), ('c', 'к'), ('w', 'в'), ('x', 'кс'), ('j', 'дж'))
MAX_LEN = 20

# sade(): fancy letter -> Latin (the tables above + Cyrillic)
_REVERSE = {}
for _l, _s in list(UPPER_LOOKALIKES.items()) + list(LOWER_LOOKALIKES.items()):
    for _c in _s:
        _REVERSE.setdefault(_c, _l.lower())
for _l, _c in SMALL_CAPS.items():
    _REVERSE.setdefault(_c, _l)
for _l, _c in CYRILLIC:
    if len(_c) == 1:
        _REVERSE.setdefault(_c, _l)
_REVERSE.update({'ж': 'zh', 'ш': 'sh', 'щ': 'shch', 'ч': 'ch', 'ц': 'ts', 'ю': 'yu', 'я': 'ya', 'ё': 'yo', 'ы': 'y', 'э': 'e',
              'х': 'h', 'ł': 'l', 'ø': 'o', 'ß': 'b', 'ı': 'i', 'đ': 'd', 'ð': 'd', 'ŧ': 't', 'ħ': 'h'})


def _sec(r, table):
    return r.choices([x[1:] if len(x) > 2 else x[1] for x in table], weights=[x[0] for x in table])[0]


def _split_words(name):
    """"DarkHunter_77" -> ['Dark', 'Hunter', '77']."""
    return [s for s in re.split(r'[_.\-]+|(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z])(?=\d)|(?<=\d)(?=[A-Za-z])', name) if s]


def _swap_letters(s, r):
    """Replace letters with look-alikes: capital look-alikes if all are capitals, otherwise fancy lowercase; sometimes small caps."""
    choice = r.random()
    if choice < 0.2:
        return ''.join(SMALL_CAPS.get(c.lower(), c) for c in s)
    ratio = r.uniform(0.35, 0.9)
    out = []
    for c in s:
        table = UPPER_LOOKALIKES if c.isupper() else LOWER_LOOKALIKES
        out.append(r.choice(table[c]) if c in table and r.random() < ratio else c)
    return ''.join(out)


def to_cyrillic(s):
    s, out = s.lower(), ''
    while s:
        for l, c in CYRILLIC:
            if s.startswith(l):
                out += c
                s = s[len(l):]
                break
        else:
            out += s[0]
            s = s[1:]
    return out


def decorate(name, r, lang='en', tag=None):
    """Decorate the ASCII name as on real servers (at the language's ratio; an undecorated name comes back as is). tag: clan tag suggestion
    (for the [TAG] suffix)."""
    if r.random() >= STYLE_RATE.get(lang, 0.45):
        return name
    for _ in range(6):
        s = name
        part = _split_words(s)
        if lang == 'ru' and r.random() < 0.45:
            s = to_cyrillic(s)
            if r.random() < 0.5:
                s = s.capitalize()
        elif r.random() < 0.55:
            if r.random() < 0.35:
                s = s.upper()
            s = _swap_letters(s, r)
        if len(part) > 1 and r.random() < 0.3:              # between words: ㅤ, ×, _ ...
            search = r.choice(SEPARATORS)
            n = len(part[0])
            s = s[:n] + search + s[n:]
        if r.random() < 0.55:
            on, last = _sec(r, WRAPS)
            s = on + s + last
        if r.random() < 0.18:
            s += _sec(r, SUFFIXES)
        if tag and r.random() < 0.1:
            s += '[%s]' % tag
        if 3 <= len(s) <= MAX_LEN and is_case_safe(s):
            return s
    return name


def is_case_safe(name):
    """Is case-insensitive comparison safe for this name (the game matches names with .lower()): "ß".upper() is "SS", "İ".lower()
    becomes two letters; such a name is not found when typed in capitals."""
    return name.upper().lower() == name.lower() and len(name.lower()) == len(name)


def plain(name):
    """Drop the decoration, a Latin lowercase skeleton: "-»Ajαх×Ħøø«-" -> "ajaxhoo"; "DarkHunter" -> "darkhunter"."""
    out = []
    for c in str(name):
        g = _REVERSE.get(c) or _REVERSE.get(c.lower())
        if g is None:
            g = unicodedata.normalize('NFKD', c)
            g = ''.join(x for x in g if not unicodedata.combining(x))
        out.append(g.lower())
    return re.sub(r'[^a-z0-9]', '', ''.join(out))


def is_mentioned(name, msg):
    """Does this name appear in the message: the full name, the name without a [TAG] written into it (only as an address: "Fox, hi"
    for [WAR]Fox), or (for a decorated name) its skeleton, on a word boundary."""
    low, bare, s = _forms(name)
    m = str(msg).lower()
    if _places(low, m) or _address_places(bare, m):
        return True
    if not s:
        return False
    return any(plain(w) == s or len(s) >= 5 and plain(w).startswith(s) for w in m.split())


# ------------------------------------------------------------------------------------------------- names written in a chat line
# (2026-12-18, player request: a name clicked in the chat window goes into the chat input as "Name, " so that a bot can be addressed)
# Every line a human writes is read against the names of all the pack's bots (about 3,000): is_mentioned built a regular expression per
# name (Python keeps 512 of them, so every line compiled them all again) and decoded every name's skeleton again, 0.4-0.5 s per line.
# A name's forms are kept now (_forms) and find() reads the line once.
_FORMS = {}
_BRACKET_TAG = re.compile(r'^\s*\[[^\[\]]{1,8}\]\s*|\s*\[[^\[\]]{1,8}\]\s*$')     # a clan tag written into a name: [WAR]Fox, ᵀᴹFOXᵀᴹ[WAR]


def _word_char(c):
    """A character of a word the way \\w sees it in a regular expression: letters, digits, underscore."""
    return c.isalnum() or c == '_'


def _forms(name):
    """name -> (the name in lower case, the name without a [TAG] at its start or end in lower case or '', its skeleton when that is
    another word than the name or '')."""
    f = _FORMS.get(name)
    if f is None:
        s = str(name)
        low = s.lower()
        bare = _BRACKET_TAG.sub('', s, count=1).strip().lower()
        if bare == low or len(bare) < 3 or not any(_word_char(c) for c in bare):
            bare = ''
        sk = plain(s)
        if len(sk) < 3 or sk == low:
            sk = ''
        if len(_FORMS) > 50000:
            _FORMS.clear()
        f = _FORMS[name] = (low, bare, sk)
    return f


def _places(word, text):
    """Where `word` stands in `text` with no letter, digit or _ right before or after it (as (?<!\\w)word(?!\\w)) -> [(start, end)]."""
    out = []
    if not word:
        return out
    n, size = len(word), len(text)
    i = text.find(word)
    while i >= 0:
        j = i + n
        if (i == 0 or not _word_char(text[i - 1])) and (j >= size or not _word_char(text[j])):
            out.append((i, j))
        i = text.find(word, i + 1)
    return out


def _address_places(word, text):
    """_places where `word` is written as an address, "," or ":" after it ("Lucky, hi": a common word as "Lucky" in "lucky you" is no
    name; the forms without a [TAG] or trailing spaces are read only so)."""
    out = []
    for x, y in _places(word, text):
        j = y
        while j < len(text) and text[j].isspace():
            j += 1
        if j < len(text) and text[j] in ',:':
            out.append((x, y))
    return out


def _skeleton_words(m):
    """The words of a lower-case line by their skeletons -> ({skeleton: [(start, end)]}, {first 5+ letters of a skeleton: [(start, end)]})."""
    whole, start = {}, {}
    for w in re.finditer(r'\S+', m):
        s = plain(w.group())
        if not s:
            continue
        place = w.span()
        whole.setdefault(s, []).append(place)
        for k in range(5, len(s) + 1):
            start.setdefault(s[:k], []).append(place)
    return whole, start


class Found:
    """The names written in a chat line (find): names, places, rest, lead, after."""
    __slots__ = ('names', 'places', 'rest', 'lead', 'after')

    def __init__(self, names, places, rest, lead, after):
        self.names, self.places, self.rest, self.lead, self.after = names, places, rest, lead, after

    def __repr__(self):
        return 'Found(%r, lead=%r, rest=%r)' % (self.names, self.lead, self.rest)


def find(names, msg):
    """The names (out of `names`) written in a chat line, as is_mentioned finds each one -> Found:
    .names  in the order they first appear in the line, each once; a name found only inside a longer name found there is left out
            ("Dark" in "Dark Knight, hi", "Fox" in "[WAR]Fox, hi"), and a name read from its skeleton only ("Ajax" for -»Ajαх«-) is left
            out where another name is written in full;
    .places {name: [(start, end)]} in the line;
    .rest   the line with the names written out blanked (the name, or the name without its [TAG] as an address): what it says besides
            them. The line's intent is read from it: "Noob Master, hi" is no insult, "-»Helper«-, hi" no call for help, "1v1-King, hi"
            no duel, and "GateKeeper 2-4, hi" names no map. A name read only from its skeleton stays a word of the line: the user's
            roster has Nооb, Hello:)) and ɴɪɢʜᴛ, and "you noob", "hello all", "good night" still say it (review 2026-12-19);
    .lead   the names written out that the line starts with as an address, each followed by "," or ":" ("Nick, Vasya, come 2-3": Nick
            and Vasya; the chat window writes a clicked name as "Name, "; "hello, come here" is to everyone, not to Hello:));
    .after  the line after that address ("come 2-3")."""
    text = str(msg or '')
    m = text.lower()
    back = None
    if len(m) != len(text):                         # "İ" becomes two letters in lower case: places are counted back in the line itself
        back = [i for i, c in enumerate(text) for _ in c.lower()]
    full, loose, words = {}, {}, None                # full: name -> (places, found without its [TAG]); loose: name -> places
    for n in names:
        low, bare, s = _forms(n)
        hit = _places(low, m)
        if hit:
            full[n] = (hit, False)
            continue
        hit = _address_places(bare, m)
        if hit:
            full[n] = (hit, True)
        elif s:
            if words is None:
                words = _skeleton_words(m)
            hit = (words[0] if len(s) < 5 else words[1]).get(s)
            if hit:
                loose[n] = hit
    keep = {}
    for n, (hit, bare) in full.items():
        # left out inside another name found there: a longer one, or the same letters that are the other one's full name (in "Fox, hi"
        # the pilot Fox is meant, not [WAR]Fox)
        others = [(p, ob) for o, (h, ob) in full.items() if o != n for p in h]
        if not all(any(a <= x and y <= b and (b - a > y - x or (bare and not ob)) for (a, b), ob in others) for x, y in hit):
            keep[n] = hit
    written = [p for h in keep.values() for p in h]
    for n, hit in loose.items():
        if not all(any(x < b and a < y for a, b in written) for x, y in hit):
            keep[n] = hit
    if back is not None:
        keep = {n: [(back[x], back[y - 1] + 1) for x, y in hit] for n, hit in keep.items()}

    def own(n):          # its places but those inside a longer name written there ("Dark Knight, Dark, hi": Dark from its own place)
        out = [(x, y) for x, y in keep[n] if not any(a <= x and y <= b and b - a > y - x for o in keep if o != n for a, b in keep[o])]
        return out or keep[n]
    order = sorted(keep, key=lambda n: min(own(n)))
    spelled = {n: hit for n, hit in keep.items() if n not in loose}      # (not the names read from a skeleton: .rest, .lead)
    rest = blank(text, [p for h in spelled.values() for p in h])
    starts = {}                                          # where a name begins -> (its end, name)
    for n, hit in spelled.items():
        for x, y in hit:
            starts.setdefault(x, []).append((y, n))
    lead, pos, size = [], 0, len(text)
    while True:
        i = pos
        while i < size and text[i].isspace():
            i += 1
        if i not in starts:
            break
        y, n = max(starts[i])                            # the longest name written there
        while y < size and text[y].isspace():
            y += 1
        if y >= size or text[y] not in ',:':
            break
        y += 1
        if n not in lead:
            lead.append(n)
        pos = y
    return Found(order, {n: keep[n] for n in order}, rest, lead, text[pos:].strip() if lead else text)


def blank(text, places):
    """`text` with the [(start, end)] places blanked, one space for each run of them (find's .rest; talk/nlu.read blanks every name
    find found, those read from a skeleton too)."""
    out, last = [], 0
    for x, y in sorted(places):
        if y <= last:
            continue
        if x >= last:
            out.append(text[last:x])
            out.append(' ')
        last = y
    out.append(text[last:])
    return ''.join(out)
