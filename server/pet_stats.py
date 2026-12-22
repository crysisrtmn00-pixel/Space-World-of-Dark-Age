"""The characteristics of a P.E.T. gear or protocol at a level, one line each, in the client's language (user 2026-12-21: "в описании
механизмов не видно моих изменений": the client's own descriptions show its built-in numbers). Used by the hangar tooltip (shop.item_stats)
and the shop's level text (panel: BepInEx/openorbit/pet_stats.json, plugin PetStats.cs). Values come from the world (items.json pet gears and
protocols, game_data.gear_level4 adds the 3X)."""
LANGS = ('en', 'ru', 'tr', 'de', 'es', 'fr', 'pl', 'pt', 'ro')

# key -> (format kind, {lang: label}); kinds: n = number, s = seconds, p = percent of a share, pp = +percent of a share, hp = HP per second
TEXT = {
    'damage': ('n', {'en': 'Damage', 'ru': 'Урон', 'tr': 'Hasar', 'de': 'Schaden', 'es': 'Daño', 'fr': 'Dégâts', 'pl': 'Obrażenia', 'pt': 'Dano', 'ro': 'Daune'}),
    'damage_per_sec': ('n', {'en': 'Damage per second', 'ru': 'Урон в секунду', 'tr': 'Saniye başına hasar', 'de': 'Schaden pro Sekunde',
                             'es': 'Daño por segundo', 'fr': 'Dégâts par seconde', 'pl': 'Obrażenia na sekundę', 'pt': 'Dano por segundo',
                             'ro': 'Daune pe secundă'}),
    'range': ('n', {'en': 'Range', 'ru': 'Дальность', 'tr': 'Menzil', 'de': 'Reichweite', 'es': 'Alcance', 'fr': 'Portée', 'pl': 'Zasięg',
                    'pt': 'Alcance', 'ro': 'Rază'}),
    'heat_range': ('n+', {'en': 'Range per HEAT level', 'ru': 'Дальность за уровень HEAT', 'tr': 'HEAT seviyesi başına menzil',
                          'de': 'Reichweite pro HEAT-Stufe', 'es': 'Alcance por nivel de HEAT', 'fr': 'Portée par niveau HEAT',
                          'pl': 'Zasięg na poziom HEAT', 'pt': 'Alcance por nível de HEAT', 'ro': 'Rază pe nivel HEAT'}),
    'cooldown_sec': ('s', {'en': 'Cooldown', 'ru': 'Перезарядка', 'tr': 'Bekleme süresi', 'de': 'Abklingzeit', 'es': 'Recarga', 'fr': 'Recharge',
                           'pl': 'Odnowienie', 'pt': 'Recarga', 'ro': 'Reîncărcare'}),
    'duration_sec': ('s', {'en': 'Duration', 'ru': 'Длительность', 'tr': 'Süre', 'de': 'Dauer', 'es': 'Duración', 'fr': 'Durée', 'pl': 'Czas trwania',
                           'pt': 'Duração', 'ro': 'Durată'}),
    'hp_sec': ('hp', {'en': 'Repair', 'ru': 'Ремонт', 'tr': 'Onarım', 'de': 'Reparatur', 'es': 'Reparación', 'fr': 'Réparation', 'pl': 'Naprawa',
                      'pt': 'Reparo', 'ro': 'Reparare'}),
    'trade_bonus': ('pp', {'en': 'Trade bonus', 'ru': 'Бонус торговли', 'tr': 'Ticaret bonusu', 'de': 'Handelsbonus', 'es': 'Bonificación de comercio',
                           'fr': 'Bonus de commerce', 'pl': 'Premia handlowa', 'pt': 'Bônus de comércio', 'ro': 'Bonus de comerț'}),
    'transfer': ('p', {'en': 'Shield transfer', 'ru': 'Передача щита', 'tr': 'Kalkan aktarımı', 'de': 'Schildübertragung', 'es': 'Transferencia de escudo',
                       'fr': 'Transfert de bouclier', 'pl': 'Przekazanie osłony', 'pt': 'Transferência de escudo', 'ro': 'Transfer de scut'}),
    'spread': ('p', {'en': 'Spread', 'ru': 'Охват', 'tr': 'Yayılım', 'de': 'Streuung', 'es': 'Alcance del efecto', 'fr': 'Diffusion', 'pl': 'Zasięg efektu',
                     'pt': 'Abrangência', 'ro': 'Acoperire'}),
    'extra_fuel': ('n', {'en': 'Extra fuel', 'ru': 'Доп. топливо', 'tr': 'Ek yakıt', 'de': 'Zusätzlicher Treibstoff', 'es': 'Combustible extra',
                         'fr': 'Carburant en plus', 'pl': 'Dodatkowe paliwo', 'pt': 'Combustível extra', 'ro': 'Combustibil suplimentar'}),
    # protocols: shares
    'cargo': ('pp', {'en': 'Cargo', 'ru': 'Груз', 'tr': 'Kargo', 'de': 'Fracht', 'es': 'Carga', 'fr': 'Cargaison', 'pl': 'Ładownia', 'pt': 'Carga', 'ro': 'Cală'}),
    'box': ('pp', {'en': 'Box chance', 'ru': 'Шанс ящиков', 'tr': 'Kutu şansı', 'de': 'Kistenchance', 'es': 'Probabilidad de cajas', 'fr': 'Chance de caisses',
                   'pl': 'Szansa na skrzynie', 'pt': 'Chance de caixas', 'ro': 'Șansă de cutii'}),
    'shield': ('pp', {'en': 'Shield', 'ru': 'Щит', 'tr': 'Kalkan', 'de': 'Schild', 'es': 'Escudo', 'fr': 'Bouclier', 'pl': 'Osłona', 'pt': 'Escudo', 'ro': 'Scut'}),
    'laser': ('pp', {'en': 'Laser damage', 'ru': 'Урон лазеров', 'tr': 'Lazer hasarı', 'de': 'Laserschaden', 'es': 'Daño láser', 'fr': 'Dégâts laser',
                     'pl': 'Obrażenia laserów', 'pt': 'Dano de laser', 'ro': 'Daune laser'}),
    'hit': ('pp', {'en': 'Hit chance', 'ru': 'Точность', 'tr': 'İsabet', 'de': 'Trefferchance', 'es': 'Precisión', 'fr': 'Précision', 'pl': 'Celność',
                   'pt': 'Precisão', 'ro': 'Precizie'}),
    'evasion': ('pp', {'en': 'Evasion', 'ru': 'Уклонение', 'tr': 'Kaçınma', 'de': 'Ausweichen', 'es': 'Evasión', 'fr': 'Esquive', 'pl': 'Unik',
                       'pt': 'Evasão', 'ro': 'Eschivare'}),
    'hp': ('pp', {'en': 'HP', 'ru': 'HP', 'tr': 'HP', 'de': 'HP', 'es': 'PV', 'fr': 'PV', 'pl': 'HP', 'pt': 'HP', 'ro': 'HP'}),
    'alien': ('pp', {'en': 'Damage to aliens', 'ru': 'Урон по пришельцам', 'tr': 'Uzaylılara hasar', 'de': 'Schaden an Aliens', 'es': 'Daño a alienígenas',
                     'fr': 'Dégâts aux aliens', 'pl': 'Obrażenia obcym', 'pt': 'Dano a alienígenas', 'ro': 'Daune asupra extratereștrilor'}),
    'fuel': ('pp', {'en': 'Fuel use', 'ru': 'Расход топлива', 'tr': 'Yakıt tüketimi', 'de': 'Treibstoffverbrauch', 'es': 'Consumo de combustible',
                    'fr': 'Consommation de carburant', 'pl': 'Zużycie paliwa', 'pt': 'Consumo de combustível', 'ro': 'Consum de combustibil'}),
    'heat': ('pp', {'en': 'HEAT', 'ru': 'HEAT', 'tr': 'HEAT', 'de': 'HEAT', 'es': 'HEAT', 'fr': 'HEAT', 'pl': 'HEAT', 'pt': 'HEAT', 'ro': 'HEAT'}),
}
UNIT_S = {'en': 's', 'ru': 'с', 'tr': 'sn', 'de': 's', 'es': 's', 'fr': 's', 'pl': 's', 'pt': 's', 'ro': 's'}
UNIT_HP = {'en': 'HP/s', 'ru': 'HP/с', 'tr': 'HP/sn', 'de': 'HP/s', 'es': 'PV/s', 'fr': 'PV/s', 'pl': 'HP/s', 'pt': 'HP/s', 'ro': 'HP/s'}


def _code(lang):
    c = str(lang or '')[:2].lower()
    return c if c in LANGS else 'en'


def _num(v):
    return '{:,}'.format(int(round(v))) if abs(v - round(v)) < 1e-9 or abs(v) >= 100 else ('%g' % round(v, 2))


def at(info, level):
    """The values at a level (1..4): a list gives the level's entry (the last one past its end), a single value stays."""
    out = {}
    for k, v in (info or {}).items():
        if isinstance(v, list):
            if v and all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in v):
                out[k] = v[min(max(int(level), 1), len(v)) - 1]
        elif isinstance(v, (int, float)) and not isinstance(v, bool):
            out[k] = v
    return out


def lines(info, level, lang):
    """['Damage: 250,000', 'Range: 850', 'Cooldown: 1 s'] for the gear/protocol data `info` at `level` in `lang`."""
    c, vals, out = _code(lang), at(info, level), []
    for k, (kind, label) in TEXT.items():
        v = vals.get(k)
        if v is None or (kind == 'n+' and not v):
            continue
        name = label.get(c) or label['en']
        if kind == 'n':
            t = _num(v) if not (isinstance(v, float) and abs(v) < 1) else '+%g%%' % round(v * 100, 2)
        elif kind == 'n+':
            t = '+' + _num(v)
        elif kind == 's':
            t = '%s %s' % (_num(v), UNIT_S[c])
        elif kind == 'hp':
            t = '%s %s' % (_num(v), UNIT_HP[c])
        elif kind == 'p':
            t = '%g%%' % round(v * 100, 2)
        else:                                       # pp: a share as +N% (a negative one, the fuel use, as -N%)
            t = ('%+g%%' % round(v * 100, 2))
        sep = ' : ' if c == 'fr' else ': '
        out.append(name + sep + t)
    return out


def table(gears, protocols):
    """{lootId: {level: {lang: [lines]}}} for every gear/protocol with levels (the panel writes it for the plugin)."""
    out = {}
    for src in (gears or {}, protocols or {}):
        for loot, info in src.items():
            if not isinstance(info, dict) or not isinstance(info.get('price'), list):
                continue
            n = len(info['price'])
            out[loot] = {str(lv): {c: lines(info, lv, c) for c in LANGS} for lv in range(1, n + 1)}
    return out
