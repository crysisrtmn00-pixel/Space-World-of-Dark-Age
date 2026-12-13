"""This copy's name and links (server/panel/build.json, read once; user request 2026-12-13 "измени опен орбит на мое название Space World
of Dark Age ... все ссылки поменяй на мои же обновление и тд"):
  NAME           build.json 'name' (as panel.py read_build: 1-60 characters, else 'OpenOrbit'); text() puts it in place of "OpenOrbit" in a
                 (translated) text, English "an OpenOrbit" -> "a <name>".
  REPO           build.json 'repo' ('owner/name' on GitHub): the panel's updates (updater.py) and the project links; without it the original
                 repository.
  DISCORD_APP_*  build.json 'discord_app_id' / 'discord_app_name': the Discord application of Rich Presence (discord_rp.py). Discord shows the
                 application's name as the bold title of the profile card (an activity cannot set it); without them the original application.
  SOURCE_COPY    build.json 'source_copy': true in the user's own folders, where the GitHub version is made: the panel does not install
                 updates there (updater.py), so the published copy (other texts, its own plugin build) never overwrites the source.
"""
import json, os, re

BASE = 'OpenOrbit'
ORIGINAL_REPO = 'kaanumay/OpenOrbit'
ORIGINAL_APP = ('1565840028163248218', 'OpenOrbit')


def _read():
    try:
        with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build.json'), encoding='utf8') as fh:
            d = json.load(fh)
    except (OSError, ValueError):
        return {}
    return d if isinstance(d, dict) else {}


_B = _read()
NAME = str(_B.get('name') or '').strip()
if not NAME or len(NAME) > 60:
    NAME = BASE
REPO = str(_B.get('repo') or '').strip()
if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}', REPO):
    REPO = ORIGINAL_REPO
REPO_URL = 'https://github.com/' + REPO
_APP = str(_B.get('discord_app_id') or '').strip()
if re.fullmatch(r'\d{15,22}', _APP):
    DISCORD_APP_ID, DISCORD_APP_NAME = _APP, str(_B.get('discord_app_name') or '').strip()[:60] or NAME
else:
    DISCORD_APP_ID, DISCORD_APP_NAME = ORIGINAL_APP
SOURCE_COPY = _B.get('source_copy') is True


def text(s, name=None):
    """'OpenOrbit' in a text -> this copy's name (or `name`); English 'an OpenOrbit' -> 'a <name>' before a consonant."""
    s, name = str(s), name or NAME
    if name == BASE or BASE not in s:
        return s
    s = re.sub(r'\b([Aa])n (?=%s\b)' % BASE, lambda m: m.group(1) + ('n ' if name[:1].lower() in 'aeiou' else ' '), s)
    return s.replace(BASE, name)
