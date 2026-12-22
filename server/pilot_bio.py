"""The pilot dossier (user report 2026-12-17, screenshots: every "Player info" line said "No info provided", the "contact:" label was
untranslated, avatars were limited to 15 KB / 115 x 125): the profile fields and the pilot's avatar.

Profile fields: country, city, date of birth (age), gender, interests, contact. Client 1.1.120 still has them in its "Edit profile" window
(UIEditProfile: day / month / year, gender and country dropdowns, city / interests / contact inputs) but the prefab's rows are inactive;
the plugin (PilotProfile.cs) shows them again and the client's own Save sends them with InternalPilotBioUpdateRequest. The server keeps
them in the profile's 'pilot_bio' (game.py) and returns them in InternalPilotBioUserProfileCommand: the dossier shows the strings as they
are (country / gender are the client's own dropdown texts, in its language) and the age as a number. The panel's save card edits the same
fields (panel/saves.py, ui/saves.js "Pilot profile"); bots get plausible values of their own (bot_bio).
The age is worked out here from the date of birth only: the client sends "now - year" with the year 2010 standing in for a year never
chosen (InitYearDropDown), so an age without a year means nothing. Records written before this fix ('v' missing) whose year is 1900 came
from the hidden dropdowns: the client's dropdown helper lands on the last row when the stored value is not in its list (country "Japan" /
"Япония", gender female, year 1900) and a re-opened window saved those rows (PilotProfile.cs E2); their dropdown fields are not shown.

Avatars: the client asks for <Settings.DownloadImageHost>/uploads/avatar/<instance>/<id[-2:]>/<id>.png (dossier, chat, mail; the
real server's CDN); the plugin points that host at the local web server (web.py), which serves the display copy from the save slot's
avatars folder (404: the client keeps its default picture). The uploaded picture (PNG / JPG, any size up to 4096 x 4096 and 10 MB; the
panel also takes GIF / WebP / BMP) is kept as it is next to it (<id>_original.<ext>); the display copy is made by whoever decoded the
picture (the plugin on the graphics card, the panel's browser on a canvas): the middle cut to the dossier's 115 : 125 frame at twice
its size, 230 x 250 PNG. The client's own upload went to https://127.0.0.1/unityApi/upload.php (payment.py), so the plugin uploads
through the panel channel instead (panel_channel POST /avatar).
Standard library only: game.py, panel_channel.py, web.py and the panel share it.
"""
import datetime, glob, hashlib, os, re, struct, time

TEXT_FIELDS = ('country', 'city', 'sex', 'interest', 'contact')
MAX_LEN = {'country': 60, 'city': 60, 'sex': 30, 'interest': 200, 'contact': 200}
DATE_FIELDS = ('day', 'month', 'year')
PRIVACY = ('privacySettingsUserInfo', 'privacySettingsEquipment', 'privacySettingsClan', 'privacySettingsSkilltree',
           'privacySettingsMessages')
PLACEHOLDERS = {'-', '--', '---', '----'}         # the client's "nothing chosen" rows (country '---', gender '----', day '--')
FIRST_YEAR = 1900                                  # the client's year list ends here (ProfileData.GetYears)
MAX_AGE = 100                                      # an older age is a dropdown left on its last row (1900): not shown
# a one-line field's line breaks of every kind: C0 and C1 controls, and the Unicode line / paragraph separators, where TextMeshPro breaks the
# dossier's row too (they went through before the 2026-12-19 review)
CONTROL = re.compile(r'[\x00-\x1f\x7f-\x9f\u2028\u2029]')

AVATAR_DIR = 'avatars'
MAX_FILE = 10 * 1024 * 1024                        # the uploaded picture (user: "до 4к"; 10 MB covers a 4096 x 4096 JPG)
MAX_SIDE = 4096
DISPLAY_W, DISPLAY_H = 230, 250                    # the display copy: twice the dossier's 115 x 125 frame
DISPLAY_MAX = 1024                                 # a display copy larger than this is refused
DISPLAY_BYTES = 2 * 1024 * 1024
KINDS = ('png', 'jpg', 'gif', 'webp', 'bmp')
PNG_SIGNATURE = b'\x89PNG\r\n\x1a\n'

# the client's gender texts (localization edit_profile_page_male / _female): what its dropdown sends, so the panel and the bots store the
# same words the game shows
GENDER = {'en': ('Male', 'Female'), 'ru': ('мужской', 'женский'), 'tr': ('Erkek', 'Kadın'), 'de': ('männlich', 'weiblich'),
          'es': ('hombre', 'mujer'), 'fr': ('Masculin', 'Féminin'), 'pl': ('mężczyzna', 'kobieta'), 'pt': ('masculino', 'feminino'),
          'ro': ('Masculin', 'Feminin')}


# ------------------------------------------------------------------ profile fields
def clean_text(value, field):
    s = CONTROL.sub(' ', str(value or '')).strip()
    if s in PLACEHOLDERS:
        return ''
    return s[:MAX_LEN.get(field, 60)].strip()


def _int(value, lo, hi):
    try:
        n = int(value)
    except (TypeError, ValueError):
        return 0
    return n if lo <= n <= hi else 0


def clean_date(day, month, year, today=None):
    """-> (day, month, year), 0 where not given; a day the month does not have is dropped."""
    today = today or datetime.date.today()
    year = _int(year, FIRST_YEAR, today.year)
    month = _int(month, 1, 12)
    day = _int(day, 1, 31)
    if day and month:
        import calendar
        if day > calendar.monthrange(year or 2000, month)[1]:      # a 29 February is kept when the year is not given
            day = 0
    return day, month, year


def age_of(bio, today=None):
    """The age from the date of birth (years completed); 0 = not shown (no year, or older than MAX_AGE). The client's own 'age' is not
    used: without a chosen year it is counted from 2010."""
    today = today or datetime.date.today()
    day, month, year = clean_date(bio.get('day'), bio.get('month'), bio.get('year'), today)
    if not year:
        return 0
    age = today.year - year - ((today.month, today.day) < (month or 1, day or 1))
    return age if 0 < age <= MAX_AGE else 0


STALE = {'country': '', 'sex': '', 'day': 0, 'month': 0, 'year': 0, 'age': 0}


def stale(bio):
    """A record saved while the 1.1.120 edit window's rows were hidden (before this fix: no 'v') with the year 1900: the dropdowns' last
    rows, never chosen by the player (module notes)."""
    return isinstance(bio, dict) and 'v' not in bio and _int(bio.get('year'), 0, 9999) == FIRST_YEAR


def clean(fields, old=None, today=None):
    """The fields of an InternalPilotBioUpdateRequest (or the panel's form) -> the stored 'pilot_bio': text fields trimmed and placeholders
    dropped, the date checked, the age worked out; the privacy settings as numbers; what the request does not have (the status text,
    the avatar's date) kept from the old record; 'v': 1 marks a record written by this version."""
    old = dict(old or {})
    if stale(old):
        old.update(STALE)
    out = {}
    for k in TEXT_FIELDS:
        out[k] = clean_text(fields.get(k, old.get(k, '')), k)
    out['day'], out['month'], out['year'] = clean_date(*(fields.get(k, old.get(k, 0)) for k in DATE_FIELDS), today=today)
    out['age'] = age_of(out, today)
    for k in PRIVACY:
        v = fields.get(k, old.get(k, 0))
        out[k] = _int(v.get('value', 0) if isinstance(v, dict) else v, 0, 10)
    for k, v in old.items():                        # statusMessage, avatarDate ...
        if k not in out:
            out[k] = v
    out['v'] = 1
    return out


def for_client(bio, today=None):
    """The stored record -> the InternalPilotBioUserProfileCommand fields (the age counted for today: it grows with the years)."""
    if stale(bio):
        bio = dict(bio, **STALE)
    out = {k: clean_text(bio.get(k, ''), k) for k in TEXT_FIELDS}
    out['day'], out['month'], out['year'] = clean_date(*(bio.get(k, 0) for k in DATE_FIELDS), today=today)
    out['age'] = age_of(bio, today)
    for k in PRIVACY:
        if k in bio:
            out[k] = _int(bio[k], 0, 10)
    if 'statusMessage' in bio:
        out['statusMessage'] = str(bio.get('statusMessage') or '')
    return out


# another pilot's fields as the dossier shows them: literally. TextMeshPro reads '<...>' as a tag in the rows whose rich text is on (the
# country and gender rows of the 1.1.120 prefab), so a friend-server guest's '<size=500%>' or '<color=red>' there changed the host's
# dossier (2026-12-19 review). A WORD JOINER after each '<' (U+2060: no width, no picture; TextMeshPro makes one in every font asset) is
# no tag, so the text shows as typed. The plugin also draws these rows without rich text (PilotProfile.cs D3); this covers the clients
# without it. The pilot's own card goes out as stored: the edit window sends its fields back.
NO_TAG = '\u2060'
SHOWN_FIELDS = TEXT_FIELDS + ('statusMessage',)


def shown(bio):
    """InternalPilotBioUserProfileCommand fields of another pilot's card -> the same with no TextMeshPro tag in the texts."""
    out = dict(bio)
    for k in SHOWN_FIELDS:
        v = out.get(k)
        if isinstance(v, str) and '<' in v:
            out[k] = v.replace('<', '<' + NO_TAG)
    return out


# the dossier's personal fields stay out of the logs: game.py's request log wrote every InternalPilotBioUpdateRequest field into gs.log (a
# player's contact, city, country, date of birth ...; logs get shared with bug reports; 2026-12-19 review); the line keeps which were given
PERSONAL = TEXT_FIELDS + DATE_FIELDS + ('age',)
LOG_HIDDEN = ('InternalPilotBioUpdateRequest',)


def log_fields(name, fields):
    """A request's fields for the log: in LOG_HIDDEN requests the personal ones as '<n chars>' / '<set>' (empty ones as they are)."""
    if name not in LOG_HIDDEN or not isinstance(fields, dict):
        return fields
    out = dict(fields)
    for k in PERSONAL:
        v = out.get(k)
        if isinstance(v, str) and v:
            out[k] = '<%d chars>' % len(v)
        elif v not in (None, '', 0):
            out[k] = '<set>'
    return out


def form(bio, today=None):
    """The panel's form values: the stored record as the client gets it."""
    return for_client(bio or {}, today)


# ------------------------------------------------------------------ bots (user decision 2026-12-18: plausible values, cheaply)
BOT_UID = (1800000000, 1900000000)                 # bot ids (bot/state.BOT_UID_BASE; name_log.BOT_UID)


def is_bot(uid):
    try:
        return BOT_UID[0] <= int(uid) < BOT_UID[1]
    except (TypeError, ValueError):
        return False


BOT_PLACES = (  # (country en, country ru, ((city en, city ru), ...))
    ('Germany', 'Германия', (('Berlin', 'Берлин'), ('Hamburg', 'Гамбург'), ('Munich', 'Мюнхен'))),
    ('Russia', 'Россия', (('Moscow', 'Москва'), ('Saint Petersburg', 'Санкт-Петербург'), ('Kazan', 'Казань'))),
    ('Ukraine', 'Украина', (('Kyiv', 'Киев'), ('Odesa', 'Одесса'), ('Lviv', 'Львов'))),
    ('Turkey', 'Турция', (('Istanbul', 'Стамбул'), ('Ankara', 'Анкара'), ('Izmir', 'Измир'))),
    ('Poland', 'Польша', (('Warsaw', 'Варшава'), ('Krakow', 'Краков'), ('Gdansk', 'Гданьск'))),
    ('Spain', 'Испания', (('Madrid', 'Мадрид'), ('Barcelona', 'Барселона'), ('Valencia', 'Валенсия'))),
    ('France', 'Франция', (('Paris', 'Париж'), ('Lyon', 'Лион'), ('Marseille', 'Марсель'))),
    ('Brazil', 'Бразилия', (('Sao Paulo', 'Сан-Паулу'), ('Rio de Janeiro', 'Рио-де-Жанейро'), ('Curitiba', 'Куритиба'))),
    ('United Kingdom', 'Великобритания', (('London', 'Лондон'), ('Manchester', 'Манчестер'), ('Leeds', 'Лидс'))),
    ('Italy', 'Италия', (('Rome', 'Рим'), ('Milan', 'Милан'), ('Turin', 'Турин'))),
    ('Kazakhstan', 'Казахстан', (('Almaty', 'Алматы'), ('Astana', 'Астана'), ('Karaganda', 'Караганда'))),
    ('USA', 'США', (('New York', 'Нью-Йорк'), ('Chicago', 'Чикаго'), ('Seattle', 'Сиэтл'))),
)
BOT_INTERESTS = (('PvP', 'PvP'), ('Galaxy Gates', 'Галактические врата'), ('trading', 'торговля'), ('mining', 'добыча руды'),
                 ('clan wars', 'клановые войны'), ('hunting aliens', 'охота на пришельцев'), ('ship designs', 'дизайны кораблей'),
                 ('the Skylab', 'Скайлаб'), ('drones', 'дроны'), ('events', 'события'))


def bot_bio(uid, lang='en', today=None):
    """A bot's dossier from its id (the same every time): a country and a city, a date of birth 18..50 years back, a gender and two
    interests, in Russian for a Russian client and in English otherwise (the client shows the strings as they are)."""
    today = today or datetime.date.today()
    h = hashlib.sha1(('bot-bio-%s' % uid).encode()).digest()
    ru = lang == 'ru'
    country = BOT_PLACES[h[0] % len(BOT_PLACES)]
    city = country[2][h[1] % len(country[2])]
    year = today.year - 18 - h[2] % 33
    month, day = 1 + h[3] % 12, 1 + h[4] % 28
    a, b = h[5] % len(BOT_INTERESTS), h[6] % len(BOT_INTERESTS)
    interests = [BOT_INTERESTS[a]] + ([BOT_INTERESTS[b]] if b != a else [])
    bio = {'country': country[1] if ru else country[0], 'city': city[1] if ru else city[0],
           'sex': GENDER.get(lang, GENDER['en'])[1 if h[7] % 5 == 0 else 0],
           'interest': ', '.join(x[1] if ru else x[0] for x in interests), 'contact': '',
           'day': day, 'month': month, 'year': year}
    bio['age'] = age_of(bio, today)
    return bio


# ------------------------------------------------------------------ avatars
def image_info(data):
    """The picture's kind and size from its header -> (kind, width, height) or None (a kind it does not know, a broken header)."""
    try:
        if data[:8] == PNG_SIGNATURE and data[12:16] == b'IHDR':
            w, h = struct.unpack('>II', data[16:24])
            return 'png', w, h
        if data[:2] == b'\xff\xd8':
            o = 2
            while o + 9 < len(data):
                if data[o] != 0xFF:
                    o += 1
                    continue
                m = data[o + 1]
                if m == 0xFF:
                    o += 1
                    continue
                if m in (0x01, 0xD8) or 0xD0 <= m <= 0xD7:
                    o += 2
                    continue
                if m in (0xD9, 0xDA):                  # end / start of scan before any frame header
                    return None
                n = struct.unpack('>H', data[o + 2:o + 4])[0]
                if 0xC0 <= m <= 0xCF and m not in (0xC4, 0xC8, 0xCC):
                    h, w = struct.unpack('>HH', data[o + 5:o + 9])
                    return 'jpg', w, h
                o += 2 + n
            return None
        if data[:6] in (b'GIF87a', b'GIF89a'):
            w, h = struct.unpack('<HH', data[6:10])
            return 'gif', w, h
        if data[:4] == b'RIFF' and data[8:12] == b'WEBP':
            chunk = data[12:16]
            if chunk == b'VP8X':
                w = 1 + int.from_bytes(data[24:27], 'little')
                h = 1 + int.from_bytes(data[27:30], 'little')
                return 'webp', w, h
            if chunk == b'VP8L':
                b = int.from_bytes(data[21:25], 'little')
                return 'webp', 1 + (b & 0x3FFF), 1 + ((b >> 14) & 0x3FFF)
            if chunk == b'VP8 ':
                w, h = struct.unpack('<HH', data[26:30])
                return 'webp', w & 0x3FFF, h & 0x3FFF
            return None
        if data[:2] == b'BM':
            w, h = struct.unpack('<ii', data[18:26])
            return 'bmp', abs(w), abs(h)
    except (struct.error, IndexError):
        return None
    return None


class AvatarError(ValueError):
    """A picture that cannot be taken; the code is a key of TEXTS (the panel and the plugin show it in their language)."""

    def __init__(self, code, **kw):
        super().__init__(code)
        self.code, self.kw = code, kw


def check_original(data):
    """The uploaded picture -> (kind, w, h); AvatarError: too big a file, not a picture, too many pixels."""
    if not data:
        raise AvatarError('empty')
    if len(data) > MAX_FILE:
        raise AvatarError('file_size', size=len(data))
    info = image_info(data)
    if info is None or info[0] not in KINDS:
        raise AvatarError('kind')
    kind, w, h = info
    if w <= 0 or h <= 0:
        raise AvatarError('kind')
    if w > MAX_SIDE or h > MAX_SIDE:
        raise AvatarError('pixels', w=w, h=h)
    return kind, w, h


def check_display(data):
    info = image_info(data or b'')
    if not data or len(data) > DISPLAY_BYTES or info is None or info[0] != 'png' or not (0 < info[1] <= DISPLAY_MAX and 0 < info[2] <= DISPLAY_MAX):
        raise AvatarError('display')
    return info[1], info[2]


def folder_of(profile_path):
    """The save slot's avatars folder (next to profile.json)."""
    return os.path.join(os.path.dirname(os.path.abspath(profile_path)), AVATAR_DIR)


def _uid(uid):
    uid = int(uid)
    if not 0 < uid < 2 ** 31:
        raise AvatarError('uid')
    return uid


def display_path(folder, uid):
    return os.path.join(folder, '%d.png' % _uid(uid))


def _write(path, data):
    with open(path + '.tmp', 'wb') as fh:
        fh.write(data)
    os.replace(path + '.tmp', path)


def originals(folder, uid):
    return glob.glob(os.path.join(glob.escape(folder), '%d_original.*' % _uid(uid)))


def save_avatar(folder, uid, original, display):
    """Keep the uploaded picture and its display copy for this pilot -> avatar_info."""
    uid = _uid(uid)
    kind, w, h = check_original(original)
    check_display(display)
    os.makedirs(folder, exist_ok=True)
    keep = os.path.join(folder, '%d_original.%s' % (uid, kind))
    _write(keep, original)
    for old in originals(folder, uid):
        if os.path.normcase(old) != os.path.normcase(keep):
            try:
                os.remove(old)
            except OSError:
                pass
    _write(display_path(folder, uid), display)
    return avatar_info(folder, uid)


def remove_avatar(folder, uid):
    """-> True if there was a picture."""
    found = False
    for p in originals(folder, uid) + [display_path(folder, uid)]:
        try:
            os.remove(p)
            found = True
        except OSError:
            pass
    return found


def avatar_info(folder, uid):
    """{'updated', 'width', 'height', 'bytes', 'kind', 'display': [w, h]} of the pilot's picture, or None."""
    p = display_path(folder, uid)
    if not os.path.isfile(p):
        return None
    out = {'updated': time.strftime('%Y-%m-%d %H:%M:%S', time.localtime(os.path.getmtime(p)))}
    try:
        with open(p, 'rb') as fh:
            d = image_info(fh.read(32))
        out['display'] = [d[1], d[2]] if d else None
    except OSError:
        out['display'] = None
    for o in originals(folder, uid):
        try:
            with open(o, 'rb') as fh:
                head = fh.read(256 * 1024)          # a JPG's frame header can come after big EXIF data
            info = image_info(head)
            out.update(kind=info[0] if info else os.path.splitext(o)[1].lstrip('.'), width=info[1] if info else 0,
                       height=info[2] if info else 0, bytes=os.path.getsize(o))
        except OSError:
            pass
        break
    return out


def read_display(folder, uid):
    """The pilot's display copy, only when it is one (check_display: a PNG of at most DISPLAY_BYTES and DISPLAY_MAX x DISPLAY_MAX) -> bytes or
    None. The client and the panel's browser decode it: a file that came another way (an imported save's, one put there by hand) could be
    anything, e.g. a 30 KB PNG of 16000 x 16000 pixels that takes 1 GB once decoded (2026-12-19 review)."""
    try:
        with open(display_path(folder, uid), 'rb') as fh:
            data = fh.read(DISPLAY_BYTES + 1)
        check_display(data)
        return data
    except (OSError, AvatarError):
        return None


IMPORT_NAME = re.compile(r'^(\d{1,10})(?:\.png|_original\.(png|jpg|gif|webp|bmp))$')


def check_file(name, data):
    """A file of an imported save's avatars folder (panel/saves.py import_file) checked as an upload is: '<id>.png' a display copy,
    '<id>_original.<ext>' an original of that kind -> True to keep it. A save .zip from someone else can carry anything there."""
    m = IMPORT_NAME.match(name or '')
    if not m:
        return False
    try:
        _uid(m.group(1))
        if m.group(2) is None:
            check_display(data)
        elif check_original(data)[0] != m.group(2):
            return False
    except (AvatarError, ValueError):
        return False
    return True


AVATAR_URL = re.compile(r'^/+uploads/avatar/[^/]*/[^/]*/(\d{1,10})\.png$')


def url_uid(path):
    """The pilot id of the client's avatar address (/uploads/avatar/<instance>/<id[-2:]>/<id>.png) or None."""
    m = AVATAR_URL.match(path)
    return int(m.group(1)) if m and 0 < int(m.group(1)) < 2 ** 31 else None
