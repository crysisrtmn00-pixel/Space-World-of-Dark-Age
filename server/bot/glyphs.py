"""Letters the game client can draw in names (user request 2026-12-13: "Исправь имена ботов и при создание новых сто бы небыло квадратных
имен или литер у них в именах" - fix the bots' names, and no names or letters as squares in new ones).

Bot names come mostly from real players' names on dostats.info (bot/dostats.py), and players take letters from every corner of Unicode:
Javanese ornaments ꧁꧂, Yi syllables, Cherokee and Canadian syllabics used as Latin letters, Latin letters with strokes from Unicode 5-7,
combining zigzags. The client draws names with its ARIALUNI SDF font, a TextMeshPro font made from Arial Unicode MS (38,917 code points,
data/client_glyphs.json, read from the font file inside the client), plus the plugin's look-alike font (superscripts, small capitals, a
few decorations: FontFallback.cs, copied in PLUGIN below). Any other letter is a square over the ship and in the group, clan and chat
windows, and a missing-letter warning with its stack trace in the client's log: in the live test of 2026-12-13, 115 of the 3,800 bot names
of the two packs had such letters (93 different ones) and the client wrote 1,637 such warnings in 50 minutes.

drawable(name) gives the name with every letter the client cannot draw replaced by a look-alike it can draw (LOOK, then the letter's
decomposition, then its Unicode name for Latin letters), marks and invisible characters left out, and None when too little of the name
is left. The real-name pool (dostats.names), the generator, the user's own bots (panel) and the renaming of existing rosters
(panel/bots.fix_glyphs, at the panel's start) use it.
"""
import json
import os
import re
import unicodedata

DATA = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'data', 'client_glyphs.json')

# drawn by the plugin's look-alike font (FontFallback.cs SUP_FROM, SMALL_FROM, LOOK_FROM, WIDE_FROM): keep in step with those constants
PLUGIN_SUP = 'ᴬᴮᴰᴱᴳᴴᴵᴶᴷᴸᴹᴺᴼᴾᴿᵀᵁⱽᵂᵃᵇᶜᵈᵉᶠᵍʰⁱʲᵏˡᵐⁿᵒᵖʳˢᵗᵘᵛʷˣʸᶻ⁰¹²³⁴⁵⁶⁷⁸⁹'
PLUGIN_SMALL = 'ᴀʙᴄᴅᴇꜰɢʜɪᴊᴋʟᴍɴᴏᴘʀꜱᴛᴜᴠᴡʏᴢ'
PLUGIN_SMALL_OF = 'abcdefghijklmnoprstuvwyz'           # the letter each small capital stands for (SMALL_TO)
PLUGIN_LOOK = 'ƬĸℓєѕΛΔΣΞΙΘβαεηιρσυωĐĢĦĶŁłŞŠŦŹÐÇØø«»×¢¥•٠★☆†'
PLUGIN_WIDE = '　ㅤ'
PLUGIN = frozenset(PLUGIN_SUP + PLUGIN_SMALL + PLUGIN_LOOK + PLUGIN_WIDE)
SMALL_CAP = dict(zip(PLUGIN_SMALL_OF, PLUGIN_SMALL))

# letters seen in bot names and clan tags (the packs and the dostats cache of 2026-12-13) that no client font has -> a look-alike the
# client draws ('' = left out). Chosen by drawing both side by side (scratchpad names/chars_sheet.png).
LOOK = {
    # Latin letters with strokes, hooks and tails (Unicode 3-7)
    'Ș': 'Ş', 'ș': 'ş', 'Ȟ': 'Ĥ', 'Ƞ': 'η', 'ȯ': 'ó', 'ȶ': 't', 'Ⱥ': 'A', 'ȼ': '¢', 'ɀ': 'ʐ', 'Ƀ': 'B', 'Ʌ': 'Λ', 'ɍ': 'r', 'Ɏ': '¥',
    'Ɍ': 'R', 'Ƕ': 'H', 'Ꝉ': 'Ł', 'ꝋ': 'ø', 'ꝟ': 'v', 'Ꞣ': 'K', 'Ꞥ': 'N', 'Ꞧ': 'R', 'Ꞩ': 'S', 'Ʝ': 'J', 'ẞ': 'ß',
    # small capitals and modifier letters the plugin has no copy of (ᴘ ᴜ ɢ ʸ ⁱ are its own)
    'ᴆ': 'Đ', 'ᴌ': 'Ł', 'ᴎ': 'и', 'ᴙ': 'я', 'ᴩ': 'ᴘ', 'ᵞ': 'ʸ', 'ᵾ': 'ᴜ', 'ᶂ': 'ƒ', 'ᶉ': 'r', 'ᶤ': 'ⁱ',
    # Cyrillic and Greek letters from later Unicode versions
    'ѐ': 'è', 'ҏ': 'р', 'Ӆ': 'Л', 'Ӊ': 'Н', 'Ӎ': 'М', 'Ӷ': 'Г', 'Ԍ': 'G', 'ԍ': 'ɢ', 'Ԭ': 'Д',
    'Ͷ': 'И', 'Ϗ': 'K', 'ϝ': 'f', 'ϟ': 'Ϟ', 'Ϻ': 'M', 'ϻ': 'м', 'Ͼ': 'Ċ',
    # letters of other scripts used as Latin ones: Cherokee, Canadian syllabics, Tai Le, Sinhala, Yi, CJK strokes, kana
    'Ꭰ': 'D', 'Ꭵ': 'i', 'Ꭷ': 'ɑ', 'Ꮆ': 'G', 'Ꮥ': 'S', 'ᐯ': 'V', 'ᐰ': 'V', 'ᑕ': 'C', 'ᗩ': 'A', 'ᗪ': 'D', 'ᗰ': 'M', 'ᗴ': 'E', '᙭': 'X',
    'ᥲ': 'a', 'ට': 'o', '㇄': 'L', 'ㇱ': 'ｼ', 'ꇙ': 'S', 'ꉹ': 'Ɛ', 'ꋬ': 'A', 'ꑿ': 'Є', 'ꒋ': '‡',
    # symbols and ornaments
    'ᚖ': '◊', '֎': '۞', '₮': 'Ŧ', '₱': 'P', '⚡': '↯', '✨': '✧', '⭐': '★', '꧁': '«', '꧂': '»', '︖': '?',
    # left out: combining marks no client font has, the Cyrillic millions sign, a Hebrew mark, an empty filler (U+1CBC)
    '͊': '', '͎': '', '͏': '', '͕': '', '͛': '', '͜': '', '͞': '', '͟': '', '͢': '', 'ͧ': '', '͆': '', '҉': '', 'ׅ': '', '᲼': '',
}

_ranges = None


def _load():
    global _ranges
    if _ranges is None:
        with open(DATA, encoding='utf-8') as f:
            _ranges = [tuple(r) for r in json.load(f)['ranges']]
    return _ranges


_DRAWN = {}             # letter outside ASCII -> can_draw's answer


def can_draw(c):
    """Does the client draw this letter: printable ASCII, a letter of Arial Unicode MS or one of the plugin's look-alikes."""
    o = ord(c)
    if 0x20 <= o < 0x7f or c in PLUGIN:
        return True
    r = _DRAWN.get(c)
    if r is not None:
        return r
    rs = _load()
    lo, hi, r = 0, len(rs) - 1, False
    while lo <= hi:
        mid = (lo + hi) // 2
        a, b = rs[mid]
        if o < a:
            hi = mid - 1
        elif o > b:
            lo = mid + 1
        else:
            r = True
            break
    _DRAWN[c] = r           # kept per letter (2026-12-13: glyphs.shown over the clan window's 24,000 strings took 100 ms without it)
    return r


_LATIN = re.compile(r'^LATIN (CAPITAL LETTER|SMALL LETTER|LETTER SMALL CAPITAL|SMALL CAPITAL LETTER) ([A-Z])(?: |$)')


def letter(c):
    """One letter as the client can draw it: itself, its look-alike, its decomposed form, its Latin base letter, or '' (left out)."""
    if can_draw(c):
        return c
    if c in LOOK:
        return LOOK[c]
    o = ord(c)
    cat = unicodedata.category(c)
    if cat[0] in 'MC' or 0xFE00 <= o <= 0xFE0F or 0xE0100 <= o <= 0xE01EF:
        return ''           # marks, controls, format, private use, unassigned, variation selectors: nothing a reader misses
    if cat == 'Zs':
        return 'ㅤ'         # a space other than ASCII's (names have none): the filler names use between words, drawn wide
    d = ''.join(x for x in unicodedata.normalize('NFKD', c) if not unicodedata.category(x).startswith('M'))
    if d and d != c and all(can_draw(x) for x in d):
        return d            # a precomposed letter the font lacks: its base ("ǹ" -> "n"), compatibility forms ("ｍ" -> "m")
    m = _LATIN.match(unicodedata.name(c, ''))
    if m:
        kind, x = m.groups()
        if kind == 'CAPITAL LETTER':
            return x
        if kind == 'SMALL LETTER':
            return x.lower()
        return SMALL_CAP.get(x.lower(), x.lower())       # a small capital: the plugin's own small capital of that letter
    return ''               # a letter or symbol of a script no client font has


def missing(s):
    """The letters of s the client cannot draw (in order, once each)."""
    out = []
    for c in str(s or ''):
        if not can_draw(c) and c not in out:
            out.append(c)
    return ''.join(out)


def drawable(name, max_len=20):
    """The name with only letters the client draws; None when fewer than 3 characters or 2 letters / digits are left."""
    s = ''.join(letter(c) for c in str(name or ''))[:max_len]
    if len(s) < 3 or sum(1 for c in s if unicodedata.category(c)[0] in 'LN') < 2:
        return None
    return s


def drawable_tag(tag):
    """A clan tag (1-4 characters) with only letters the client draws; None when no letter or digit is left."""
    s = ''.join(letter(c) for c in str(tag or ''))[:4]
    return s if any(unicodedata.category(c)[0] in 'LN' for c in s) else None


_BAD = [None]


def _bad():
    """A regular expression that finds a letter the client cannot draw (line breaks and tabs are fine): the drawable letters as one
    character class, so shown() looks at a text in C (a letter-by-letter can_draw over a clan window's texts took 40-60 ms)."""
    if _BAD[0] is None:
        parts = [r'\t\n\r\x20-\x7e']
        parts += [r'\U%08x-\U%08x' % (int(a), int(b)) for a, b in _load()]
        parts += [r'\U%08x' % ord(c) for c in sorted(PLUGIN)]
        _BAD[0] = re.compile('[^%s]' % ''.join(parts))
    return _BAD[0]


_RENAMED = {'top': None, 'map': {}}


def _renamed():
    """{old name: new name} of the bot renames whose old name had letters the client cannot draw (panel/bots.fix_glyphs at the panel's
    start), from the name log (name_log.read is cached); rebuilt when the log changes."""
    import name_log as NL
    ev = NL.read()
    top = (len(ev), ev[-1].get('n') if ev else None)
    if _RENAMED['top'] != top:
        m = {}
        for e in ev:
            if e.get('type') == 'name' and e.get('old') and missing(e['old']):
                m.setdefault(str(e['old']), str(e.get('new') or ''))
        _RENAMED.update(top=top, map=m)
    return _RENAMED['map']


def shown(s):
    """A stored name or text as the client can draw it, where the renames leave the old one (2026-12-13, live check: auction winners,
    clan news, mail and treasury log, station module owners and the plugin's clan window kept old names with their squares; the name log
    leaves history as it was): an old name the panel renamed for its letters -> its new name; any other letter the client cannot draw ->
    its look-alike (letter()); line breaks and tabs stay. ASCII returns at once. Never raises (the text as it was)."""
    try:
        s = '' if s is None else str(s)
        if s.isascii() or not _bad().search(s):
            return s
        try:
            new_ = _renamed().get(s)
        except Exception:
            new_ = None
        if new_:
            return new_
        return ''.join(c if c in '\r\n\t' else letter(c) for c in s)
    except Exception:
        return s


def shown_all(x):
    """shown() over every string of a JSON-like value (dict values and list items; keys stay) -> a new value."""
    if isinstance(x, str):
        return shown(x)
    if isinstance(x, dict):
        return {k: shown_all(v) for k, v in x.items()}
    if isinstance(x, (list, tuple)):
        return [shown_all(v) for v in x]
    return x
