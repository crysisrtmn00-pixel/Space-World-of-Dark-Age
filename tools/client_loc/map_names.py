"""server/data/map_names.json from the client's own texts (2026-12-19, user report: "Breach (E)" in the Russian clan window).

    python tools/client_loc/map_names.py <locdump out dir>       (see locdump.py)

The event and mode maps' names in the panel's eight languages: the client's own titles where it has them (the key of each below), this
build's own names (Demaner Escort, Pirate Raid, Hermes Gate: the plugin's plugin_texts.json; Birthday Gate: the panel's texts), and short
forms for the narrow Map columns (hand-made, ~12 characters with the difficulty letter). map_links.label / short_label read the file."""
import json, os, sys

LANGS = ('en', 'ru', 'tr', 'de', 'es', 'fr', 'pl', 'pt')
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'server', 'data', 'map_names.json')
PLUGIN_TEXTS = os.path.join(HERE, '..', '..', 'server', 'panel', 'plugin', 'plugin_texts.json')

# English base name as map_links.label gives it (the difficulty cut off) -> the client's text key
CLIENT = {
    'The Breach': 'q2_condition_FINISH_GALAXY_GATE_COLDWAVE_EASY',      # the client's "Cold Wave (easy)": its maps 77/78 "GG Cold Wave"
    'Gauntlet of Plutus': 'title_plutus',
    "Plutus' Trove of Riches": 'title_plutus_trove',
    'Tiered Arena': 'title_tieredArena',
    'Trial of Terrors': 'title_Halloween2016',
    'Permafrost Fissure': 'title_permafrost_fissure',
    'Quarantine Zone': 'title_quarantine_zone',
    'Compromising Invasion': 'quest_title_122106',
    'Devolarium Attack': 'title_devolarium_attack',
    'Custom Tournament': 'title_custom_tournament',
    'Eternal Blacklight': 'ship_boost_event_blacklight_maps',
    'Astral Ascension': 'title_astral_ascension',
    'Treacherous Domain': 'title_WorldBoss',
    'Kristallon Apotheosis': 'title_kristallon_apotheosis',
    'Command Hall': 'title_command_hall',
    'Frozen Labyrinth': 'title_frozen_labyrinth',
    'Eternal Gate': 'title_eternal_gate',
    # prefixes: "Vortex of Greed IV", "Escort VRU 7", "Experiment Zone 2-1"
    'Vortex of Greed': 'label_strikeandexit',
    'Escort VRU': 'title_escort_vru',
    'Escort MMO': 'title_escort_mmo',
    'Escort EIC': 'title_escort_eic',
    'Experiment Zone': 'title_experiment_zone',
}
PREFIXES = ['Vortex of Greed', 'Escort VRU', 'Escort MMO', 'Escort EIC', 'Experiment Zone']
# the client's whole names with the difficulty
CLIENT_FULL = {
    'The Breach (Easy)': 'q2_condition_FINISH_GALAXY_GATE_COLDWAVE_EASY',
    'The Breach (Hard)': 'q2_condition_FINISH_GALAXY_GATE_COLDWAVE_HARD',
    'Tiered Arena (Low)': 'title_tieredArena_low',
    'Tiered Arena (High)': 'title_tieredArena_high',
}
LEVEL_KEYS = {'easy': 'trinitytrials_difficulty1', 'normal': 'trinitytrials_difficulty2', 'hard': 'trinitytrials_difficulty3'}
# this build's own maps (plugin_texts.json has them; Birthday Gate as the panel's "Birthday Gate (X-1)." texts)
OWN_PLUGIN = ('Demaner Escort', 'Pirate Raid', 'Hermes Gate')
OWN = {
    'Birthday Gate': {'ru': 'Врата дня рождения', 'tr': 'Doğum Günü Kapısı', 'de': 'Geburtstagstor', 'es': 'Puerta de cumpleaños',
                      'fr': "Portail d'anniversaire", 'pl': 'Brama urodzinowa', 'pt': 'Portão de aniversário'},
}
# "MMO Invasion" (61-69): the client's "Invasion" word with the company
INVASION = {'ru': '{w} {c}', 'tr': '{c} İstilası', 'de': '{c}-{w}', 'es': '{w} {c}', 'fr': '{w} {c}', 'pl': '{w} {c}', 'pt': '{w} {c}'}

# short forms for the Map columns (map_links.SHORT_MAX): the difficulty adds " (letter)"
SHORT = {
    'The Breach':            {'ru': 'Холод', 'tr': 'Soğuk', 'de': 'Kälte', 'es': 'Ola frío', 'fr': 'Froid', 'pl': 'Mróz', 'pt': 'Frio'},
    'Gauntlet of Plutus':    {'ru': 'Plutus', 'tr': 'Plutus', 'de': 'Plutus', 'es': 'Plutus', 'fr': 'Plutus', 'pl': 'Plutus', 'pt': 'Plutus'},
    "Plutus' Trove of Riches": {'ru': 'Тайник', 'tr': 'Hazine', 'de': 'Schatz', 'es': 'Riquezas', 'fr': 'Trésor', 'pl': 'Skarbiec',
                                'pt': 'Tesouros'},
    'Tiered Arena':          {'ru': 'Арена', 'tr': 'Arena', 'de': 'Arena', 'es': 'Arena', 'fr': 'Arène', 'pl': 'Arena', 'pt': 'Arena'},
    'Trial of Terrors':      {'ru': 'Ужасы', 'tr': 'Terör', 'de': 'Schrecken', 'es': 'Terrores', 'fr': 'Terreur', 'pl': 'Groza', 'pt': 'Terror'},
    'Permafrost Fissure':    {'ru': 'Трещина', 'tr': 'Çatlak', 'de': 'Permafrost', 'es': 'Fisura', 'fr': 'Permafrost', 'pl': 'Szczelina',
                              'pt': 'Permafrost'},
    'Quarantine Zone':       {'ru': 'Карантин', 'tr': 'Karantina', 'de': 'Quarantäne', 'es': 'Cuarentena', 'fr': 'Quarantaine',
                              'pl': 'Kwarantanna', 'pt': 'Quarentena'},
    'Compromising Invasion': {'ru': 'П. вторжение', 'tr': 'Zorlu İstila', 'de': 'K. Invasion', 'es': 'I. comprom.', 'fr': 'Inv. compr.',
                              'pl': 'Inwazja', 'pt': 'Inv. Compr.'},
    'Devolarium Attack':     {'ru': 'Деволариумы', 'tr': 'Devolarium', 'de': 'Devolarium', 'es': 'Devolarium', 'fr': 'Devolariums',
                              'pl': 'Devolarium', 'pt': 'Devolarium'},
    'Custom Tournament':     {'ru': 'Свой турнир', 'tr': 'Özel Turnuva', 'de': 'Turnier', 'es': 'Torneo', 'fr': 'Tournoi', 'pl': 'Turniej',
                              'pt': 'Torneio'},
    'Eternal Blacklight':    {'ru': 'Black Light', 'tr': 'Blacklight', 'de': 'Black Light', 'es': 'Black Light', 'fr': 'Black Light',
                              'pl': 'Black Light', 'pt': 'Black Light'},
    'Astral Ascension':      {'ru': 'Астрал', 'tr': 'Astral', 'de': 'Astral', 'es': 'Astral', 'fr': 'Astral', 'pl': 'Wzniesienie', 'pt': 'Astral'},
    'Treacherous Domain':    {'ru': 'Коварство', 'tr': 'Tehlike', 'de': 'Terrain', 'es': 'Dominio', 'fr': 'Domaine', 'pl': 'Królestwo',
                              'pt': 'Domínio'},
    'Kristallon Apotheosis': {'ru': 'Апофеоз', 'tr': 'Apotheosis', 'de': 'Apotheosis', 'es': 'Apoteosis', 'fr': 'Apothéose',
                              'pl': 'Ubóstwienie', 'pt': 'Apoteose'},
    'Command Hall':          {'ru': 'Команд. зал', 'tr': 'Komuta Sal.', 'de': 'Komm.-Halle', 'es': 'Salón mando', 'fr': 'Centre cmd.',
                              'pl': 'Sala dowodz.', 'pt': 'Comando'},
    'Frozen Labyrinth':      {'ru': 'Лабиринт', 'tr': 'Labirent', 'de': 'Labyrinth', 'es': 'Laberinto', 'fr': 'Labyrinthe', 'pl': 'Labirynt',
                              'pt': 'Labirinto'},
    'Eternal Gate':          {'ru': 'Вечность', 'tr': 'Ebedi Kapı', 'de': 'Unendlich', 'es': 'P. eterna', 'fr': 'P. éternel', 'pl': 'Wieczność',
                              'pt': 'Gate Eterno'},
    'Vortex of Greed':       {'ru': 'Пучина', 'tr': 'Girdap', 'de': 'Gier', 'es': 'Codicia', 'fr': 'Cupidité', 'pl': 'Chciwość', 'pt': 'Ganância'},
    'Escort VRU':            {'ru': 'Конв. VRU', 'tr': 'Esk. VRU', 'de': 'Begl. VRU', 'es': 'Esc. VRU', 'fr': 'Esc. VRU', 'pl': 'Esk. VRU',
                              'pt': 'Esc. VRU'},
    'Escort MMO':            {'ru': 'Конв. MMO', 'tr': 'Esk. MMO', 'de': 'Begl. MMO', 'es': 'Esc. MMO', 'fr': 'Esc. MMO', 'pl': 'Esk. MMO',
                              'pt': 'Esc. MMO'},
    'Escort EIC':            {'ru': 'Конв. EIC', 'tr': 'Esk. EIC', 'de': 'Begl. EIC', 'es': 'Esc. EIC', 'fr': 'Esc. EIC', 'pl': 'Esk. EIC',
                              'pt': 'Esc. EIC'},
    'Experiment Zone':       {'ru': 'Эксп.', 'tr': 'Deney', 'de': 'Exp.-Z.', 'es': 'Z. exp.', 'fr': 'Z. exp.', 'pl': 'Eksp.', 'pt': 'Z. Exp.'},
    'Demaner Escort':        {'ru': 'Demaner', 'tr': 'Demaner', 'de': 'Demaner', 'es': 'Demaner', 'fr': 'Demaner', 'pl': 'Demaner', 'pt': 'Demaner'},
    'Pirate Raid':           {'ru': 'Пират. налёт', 'tr': 'Korsan B.', 'de': 'Piraten', 'es': 'Piratas', 'fr': 'Raid pirate', 'pl': 'Napad pir.',
                              'pt': 'Ataque pir.'},
    'Hermes Gate':           {'ru': 'GG Hermes', 'tr': 'GG Hermes', 'de': 'GG Hermes', 'es': 'GG Hermes', 'fr': 'GG Hermes', 'pl': 'GG Hermes',
                              'pt': 'GG Hermes'},
    'Birthday Gate':         {'ru': 'День рожд.', 'tr': 'Doğum Günü', 'de': 'Geburtstag', 'es': 'Cumpleaños', 'fr': 'Anniversaire',
                              'pl': 'Urodziny', 'pt': 'Aniversário'},
    'Invasion':              {'ru': 'Интерв. {c}', 'tr': '{c} İstila', 'de': '{c}-Inv.', 'es': 'Invasión {c}', 'fr': 'Invasion {c}',
                              'pl': 'Inwazja {c}', 'pt': 'Invasão {c}'},
}
# the difficulty letter in the short forms (Easy / Normal / Hard, Low / High of the Tiered Arena)
LETTERS = {
    'ru': {'easy': 'Л', 'normal': 'Н', 'hard': 'С', 'low': 'Н', 'high': 'В'},
    'tr': {'easy': 'K', 'normal': 'N', 'hard': 'Z', 'low': 'D', 'high': 'Y'},
    'de': {'easy': 'E', 'normal': 'N', 'hard': 'S', 'low': 'N', 'high': 'H'},
    'es': {'easy': 'F', 'normal': 'N', 'hard': 'D', 'low': 'B', 'high': 'A'},
    'fr': {'easy': 'F', 'normal': 'N', 'hard': 'D', 'low': 'B', 'high': 'H'},
    'pl': {'easy': 'Ł', 'normal': 'N', 'hard': 'T', 'low': 'N', 'high': 'W'},
    'pt': {'easy': 'F', 'normal': 'N', 'hard': 'D', 'low': 'I', 'high': 'S'},
}


def main(loc):
    L = {}
    for lang in LANGS:
        flat = {}
        for d in json.load(open(os.path.join(loc, lang + '.json'), encoding='utf8')).values():
            for k, v in d.items():
                flat.setdefault(k, v)
        L[lang] = flat
    plugin = json.load(open(PLUGIN_TEXTS, encoding='utf8'))

    def text(lang, key, base=False):
        v = (L[lang].get(key) or '').strip().rstrip('.').strip()
        if base and v.endswith(')') and '(' in v:
            v = v[:v.rindex('(')].strip()
        if not v:
            raise SystemExit('no %s text %s' % (lang, key))
        return v

    names = {}
    for en, key in CLIENT.items():
        names[en] = dict({lang: text(lang, key, base=en == 'The Breach') for lang in LANGS[1:]}, key=key)
    for en in OWN_PLUGIN:
        names[en] = dict({lang: plugin[en][lang] for lang in LANGS[1:]}, source='plugin_texts.json')
    for en, tr in OWN.items():
        names[en] = dict(tr, source='own')
    word = {lang: text(lang, 'title_invasion') for lang in LANGS[1:]}
    for c in ('MMO', 'EIC', 'VRU'):
        names[c + ' Invasion'] = dict({lang: INVASION[lang].format(w=word[lang], c=c) for lang in LANGS[1:]}, key='title_invasion')
    full = {en: dict({lang: text(lang, key) for lang in LANGS[1:]}, key=key) for en, key in CLIENT_FULL.items()}
    levels = {lv: dict({lang: text(lang, key) for lang in LANGS[1:]}, key=key) for lv, key in LEVEL_KEYS.items()}
    short = {}
    for en, tr in SHORT.items():
        if en == 'Invasion':
            for c in ('MMO', 'EIC', 'VRU'):
                short[c + ' Invasion'] = {lang: v.format(c=c) for lang, v in tr.items()}
        else:
            short[en] = dict(tr)
    missing = [en for en in names if en not in short]
    if missing:
        raise SystemExit('no short form: %s' % missing)
    out = {'_description': "Event and mode map names in the panel's eight languages for map_links.label / short_label (2026-12-19): the "
                           "client's own texts (key: the client's text key; tools/client_loc/map_names.py writes this file from the "
                           "client's localizations bundle), this build's own maps (source), the short forms of the Map columns (short; "
                           "letters: the difficulty). English keeps the server's names.",
           'names': names, 'prefixes': PREFIXES, 'full': full, 'levels': levels, 'short': short, 'letters': LETTERS}
    with open(OUT, 'w', encoding='utf8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
        f.write('\n')
    return out


if __name__ == '__main__':
    o = main(sys.argv[1])
    print(len(o['names']), 'names', len(o['full']), 'full', len(o['short']), 'short ->', os.path.normpath(OUT))
