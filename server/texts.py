"""This build's own on-screen messages in the panel's eight languages (user request 2026-12-06: "проверь если все переведено на др языки с
русского"): the euro jackpot, the Hermes Gate (a gate the client has no texts for) and the Dreadfyre box. pick(table, lang) gives the
client's language (World.client_lang(): the chat login's language, cut to two letters), English when the table lacks it. The other new
messages keep their tables next to their code (combat_items.CPU_TEXT, dd_events.TEXT, data/reactors.json, world.TARGET_TEXT / VACUUM_TEXT,
buff_panel.TEXT), all in the same eight languages. The Galaxy Gate and event-gate messages (2026-12-19): GATE_TEXT, gate_msg()."""
LANGS = ('en', 'ru', 'tr', 'de', 'es', 'fr', 'pl', 'pt')


def code(lang):
    return str(lang or '')[:2].lower()


def pick(table, lang):
    return table.get(code(lang)) or table['en']


def say(table, lang, **kw):
    s = pick(table, lang)
    try:
        return s.format(**kw)
    except (KeyError, IndexError, ValueError):
        return table['en'].format(**kw)


def lang_of(world):
    """The client's language of a world (game.py sets World.client_lang); '' without one."""
    f = getattr(world, 'client_lang', None)
    try:
        return code(f() if f else '')
    except Exception:
        return ''


NO_EURO = {
    'en': 'Not enough euro: {have} of {cost}. Euro comes from bonus boxes.',
    'ru': 'Недостаточно евро: {have} из {cost}. Евро выпадает из бонус-боксов.',
    'tr': 'Yeterli euro yok: {have} / {cost}. Euro bonus kutularından gelir.',
    'de': 'Nicht genug Euro: {have} von {cost}. Euro gibt es aus Bonusboxen.',
    'es': 'No tienes suficientes euros: {have} de {cost}. Los euros salen de las cajas de bonificación.',
    'fr': 'Pas assez d’euros : {have} sur {cost}. Les euros viennent des boîtes bonus.',
    'pl': 'Za mało euro: {have} z {cost}. Euro wypada z bonusowych skrzynek.',
    'pt': 'Euros insuficientes: {have} de {cost}. O euro vem das caixas de bônus.',
}
DELUXE_FULL = {             # the shop refuses a Monthly Deluxe Pack once the subscription holds daily_rewards.DELUXE_MAX_MONTHS (2026-12-19)
    'en': 'Your Monthly Deluxe cannot be extended any further: it already runs for the longest time possible ({years} years).',
    'ru': 'VIP-набор месяца больше нельзя продлить: он уже действует максимальный срок ({years} лет).',
    'tr': 'Aylık Deluxe Paketin artık uzatılamaz: zaten olabilecek en uzun süre ({years} yıl) boyunca geçerli.',
    'de': 'Dein monatliches Deluxe-Paket kann nicht weiter verlängert werden: Es läuft bereits so lange wie möglich ({years} Jahre).',
    'es': 'Tu paquete mensual deluxe no se puede ampliar más: ya dura el máximo posible ({years} años).',
    'fr': 'Ton Pack Deluxe mensuel ne peut plus être prolongé : il dure déjà le plus longtemps possible ({years} ans).',
    'pl': 'Twojego miesięcznego pakietu luksusowego nie można już przedłużyć: trwa już najdłużej, jak to możliwe ({years} lat).',
    'pt': 'Seu Pacote de Luxo Mensal não pode mais ser prolongado: ele já dura o máximo possível ({years} anos).',
}
GATE_DONE = {
    'en': '{name} completed!', 'ru': '{name}: врата пройдены!', 'tr': '{name} tamamlandı!', 'de': '{name} abgeschlossen!',
    'es': '¡{name} completada!', 'fr': '{name} terminé !', 'pl': '{name} ukończona!', 'pt': '{name} concluído!',
}
GATE_LIVES = {
    'en': '{name}: {n} lives left', 'ru': '{name}: осталось жизней — {n}', 'tr': '{name}: {n} can kaldı', 'de': '{name}: noch {n} Leben',
    'es': '{name}: quedan {n} vidas', 'fr': '{name} : {n} vies restantes', 'pl': '{name}: pozostało żyć: {n}', 'pt': '{name}: restam {n} vidas',
}
SHIELD_ABSORBS = {          # the first hit of a gate wave on an alien whose Insta-Shield is up (galaxy_gates.Run.absorbed; 2026-12-18)
    'en': '{name}: the Insta-Shield absorbs all damage while its escort is alive. Destroy the escort first!',
    'ru': '{name}: Insta-Shield поглощает весь урон, пока жив эскорт. Сначала уничтожьте эскорт!',
    'tr': '{name}: eskortu hayattayken Insta-Shield tüm hasarı emer. Önce eskortu yok et!',
    'de': '{name}: Der Insta-Shield absorbiert jeden Schaden, solange die Eskorte lebt. Zerstöre zuerst die Eskorte!',
    'es': '{name}: el Insta-Shield absorbe todo el daño mientras su escolta siga viva. ¡Destruye primero la escolta!',
    'fr': '{name} : l’Insta-Shield absorbe tous les dégâts tant que son escorte est en vie. Détruis d’abord l’escorte !',
    'pl': '{name}: Insta-Shield pochłania wszystkie obrażenia, dopóki żyje eskorta. Najpierw zniszcz eskortę!',
    'pt': '{name}: o Insta-Shield absorve todo o dano enquanto a escolta estiver viva. Destrua a escolta primeiro!',
}
GATE_LOST = {
    'en': '{name}: the gate is lost', 'ru': '{name}: врата потеряны', 'tr': '{name}: kapı kaybedildi', 'de': '{name}: das Tor ist verloren',
    'es': '{name}: la puerta se ha perdido', 'fr': '{name} : le portail est perdu', 'pl': '{name}: brama przepadła', 'pt': '{name}: o portal foi perdido',
}
DREADFYRE = {
    'speed': {'en': 'Speed boost!', 'ru': 'Ускорение!', 'tr': 'Hız artışı!', 'de': 'Tempo-Schub!', 'es': '¡Aceleración!', 'fr': 'Accélération !',
              'pl': 'Przyspieszenie!', 'pt': 'Aceleração!'},
    'shield': {'en': 'Shield boost!', 'ru': 'Щит усилен!', 'tr': 'Kalkan güçlendi!', 'de': 'Schild verstärkt!', 'es': '¡Escudo reforzado!',
               'fr': 'Bouclier renforcé !', 'pl': 'Tarcza wzmocniona!', 'pt': 'Escudo reforçado!'},
    'hp': {'en': 'Hull boost!', 'ru': 'Корпус усилен!', 'tr': 'Gövde güçlendi!', 'de': 'Hülle verstärkt!', 'es': '¡Casco reforzado!',
           'fr': 'Coque renforcée !', 'pl': 'Kadłub wzmocniony!', 'pt': 'Casco reforçado!'},
    'repair': {'en': 'Repaired!', 'ru': 'Отремонтировано!', 'tr': 'Onarıldı!', 'de': 'Repariert!', 'es': '¡Reparado!', 'fr': 'Réparé !',
               'pl': 'Naprawiono!', 'pt': 'Reparado!'},
    'box': {'en': 'Dreadfyre Box: {text}', 'ru': 'Ящик Dreadfyre: {text}', 'tr': 'Dreadfyre Kutusu: {text}', 'de': 'Dreadfyre-Box: {text}',
            'es': 'Caja de Dreadfyre: {text}', 'fr': 'Boîte de Dreadfyre : {text}', 'pl': 'Skrzynia Dreadfyre: {text}', 'pt': 'Caixa de Dreadfyre: {text}'},
}

# Galaxy Gate and event-gate messages (in-game check 2026-12-19: data/gates.json's English lines in a Russian client). Each table's 'en' is
# a built-in English text exactly as data/gates.json "messages", data/event_gates.json (a gate's own "messages") or galaxy_gates.py /
# event_gate.py write it; gate_msg() translates only a text equal to one of them, so a text a world changed stays as it was typed.
GATE_ENTRY = {
    'en': 'Galaxy Gate {gate}: {total} attack waves.',
    'ru': 'Галактические врата {gate}: атакующих волн — {total}.',
    'tr': 'Galaksi Kapısı {gate}: {total} saldırı dalgası.',
    'de': 'Galaxietor {gate}: {total} Angriffswellen.',
    'es': 'Puerta Galáctica {gate}: {total} oleadas de ataque.',
    'fr': 'Portail galactique {gate} : {total} vagues d’attaque.',
    'pl': 'Brama Galaktyczna {gate} – liczba fal ataku: {total}.',
    'pt': 'Portal Galáctico {gate}: {total} ondas de ataque.',
}
GATE_ONGOING = {
    'en': 'Welcome back! The gate continues from wave {wave}/{total}.',
    'ru': 'С возвращением! Врата продолжаются с волны {wave}/{total}.',
    'tr': 'Tekrar hoş geldin! Kapı {wave}/{total} numaralı dalgadan devam ediyor.',
    'de': 'Willkommen zurück! Das Tor geht bei Welle {wave}/{total} weiter.',
    'es': '¡Bienvenido de nuevo! La puerta continúa desde la oleada {wave}/{total}.',
    'fr': 'Bon retour ! Le portail reprend à la vague {wave}/{total}.',
    'pl': 'Witaj z powrotem! Kontynuujesz bramę od fali {wave}/{total}.',
    'pt': 'Bem-vindo de volta! O portal continua a partir da onda {wave}/{total}.',
}
GATE_WAVE_STARTED = {
    'en': 'Map {gate} - Wave {wave}',
    'ru': 'Карта {gate} — волна {wave}',
    'tr': 'Harita {gate} - Dalga {wave}',
    'de': 'Karte {gate} – Welle {wave}',
    'es': 'Mapa {gate} - Oleada {wave}',
    'fr': 'Carte {gate} - Vague {wave}',
    'pl': 'Mapa {gate} – fala {wave}',
    'pt': 'Mapa {gate} - Onda {wave}',
}
GATE_GROUP_LEFT = {
    'en': 'Aliens left in this group: {remaining}',
    'ru': 'Пришельцев в этой группе осталось: {remaining}',
    'tr': 'Bu grupta kalan uzaylı: {remaining}',
    'de': 'Verbleibende Aliens in dieser Gruppe: {remaining}',
    'es': 'Alienígenas restantes en este grupo: {remaining}',
    'fr': 'Aliens restants dans ce groupe : {remaining}',
    'pl': 'Pozostali obcy w tej grupie: {remaining}',
    'pt': 'Alienígenas restantes neste grupo: {remaining}',
}
GATE_WAVE_LEFT = {
    'en': 'Aliens left in this wave: {remaining}',
    'ru': 'Пришельцев в этой волне осталось: {remaining}',
    'tr': 'Bu dalgada kalan uzaylı: {remaining}',
    'de': 'Verbleibende Aliens in dieser Welle: {remaining}',
    'es': 'Alienígenas restantes en esta oleada: {remaining}',
    'fr': 'Aliens restants dans cette vague : {remaining}',
    'pl': 'Pozostali obcy w tej fali: {remaining}',
    'pt': 'Alienígenas restantes nesta onda: {remaining}',
}
GATE_WAVE_SURVIVED = {
    'en': 'Attack wave {wave} survived!',
    'ru': 'Атакующая волна {wave} отбита!',
    'tr': '{wave}. saldırı dalgası atlatıldı!',
    'de': 'Angriffswelle {wave} überstanden!',
    'es': '¡Oleada de ataque {wave} superada!',
    'fr': 'Vague d’attaque {wave} repoussée !',
    'pl': 'Fala ataku {wave} przetrwana!',
    'pt': 'Onda de ataque {wave} superada!',
}
GATE_WAVE_FINISHED = {
    'en': 'The portal in the center of the map is open: return home or wait for the next wave ({sec} seconds). Your progress is kept.',
    'ru': 'Портал в центре карты открыт: вернитесь домой или дождитесь следующей волны ({sec} с). Прогресс сохраняется.',
    'tr': 'Haritanın ortasındaki portal açık: eve dön ya da sonraki dalgayı bekle ({sec} saniye). İlerlemen korunur.',
    'de': 'Das Portal in der Kartenmitte ist offen: Kehre heim oder warte auf die nächste Welle ({sec} Sekunden). Dein Fortschritt bleibt '
          'erhalten.',
    'es': 'El portal del centro del mapa está abierto: vuelve a casa o espera la siguiente oleada ({sec} segundos). Tu progreso se '
          'conserva.',
    'fr': 'Le portail au centre de la carte est ouvert : rentre à la base ou attends la vague suivante ({sec} secondes). Ta progression '
          'est conservée.',
    'pl': 'Portal na środku mapy jest otwarty: wróć do bazy albo zaczekaj na następną falę ({sec} s). Twój postęp zostaje zachowany.',
    'pt': 'O portal no centro do mapa está aberto: volte para casa ou espere a próxima onda ({sec} segundos). Seu progresso é mantido.',
}
GATE_NEXT_MAP = {
    'en': 'The way deeper into the gate is open: the left portal in the center of the map leads to the next map, the right one leads home. '
          'Your progress is kept.',
    'ru': 'Путь вглубь врат открыт: левый портал в центре карты ведёт на следующую карту, правый — домой. Прогресс сохраняется.',
    'tr': 'Kapının derinliklerine giden yol açık: haritanın ortasındaki sol portal sonraki haritaya, sağdaki eve götürür. İlerlemen '
          'korunur.',
    'de': 'Der Weg tiefer ins Tor ist offen: Das linke Portal in der Kartenmitte führt zur nächsten Karte, das rechte nach Hause. Dein '
          'Fortschritt bleibt erhalten.',
    'es': 'El camino hacia el interior de la puerta está abierto: el portal izquierdo del centro del mapa lleva al siguiente mapa y el '
          'derecho, a casa. Tu progreso se conserva.',
    'fr': 'La voie vers le cœur du portail est ouverte : le portail de gauche au centre de la carte mène à la carte suivante, celui de '
          'droite à la base. Ta progression est conservée.',
    'pl': 'Droga w głąb bramy jest otwarta: lewy portal na środku mapy prowadzi na następną mapę, prawy do bazy. Twój postęp zostaje '
          'zachowany.',
    'pt': 'O caminho para o interior do portal está aberto: o portal da esquerda no centro do mapa leva ao próximo mapa, o da direita '
          'leva para casa. Seu progresso é mantido.',
}
GATE_NEXT_WAVE = {
    'en': 'Two portals are open in the center of the map: the left one starts the next wave, the right one leads home. Your progress is '
          'kept.',
    'ru': 'В центре карты открыты два портала: левый запускает следующую волну, правый ведёт домой. Прогресс сохраняется.',
    'tr': 'Haritanın ortasında iki portal açık: soldaki sonraki dalgayı başlatır, sağdaki eve götürür. İlerlemen korunur.',
    'de': 'In der Kartenmitte sind zwei Portale offen: Das linke startet die nächste Welle, das rechte führt nach Hause. Dein Fortschritt '
          'bleibt erhalten.',
    'es': 'Hay dos portales abiertos en el centro del mapa: el izquierdo inicia la siguiente oleada y el derecho lleva a casa. Tu progreso '
          'se conserva.',
    'fr': 'Deux portails sont ouverts au centre de la carte : celui de gauche lance la vague suivante, celui de droite mène à la base. Ta '
          'progression est conservée.',
    'pl': 'Na środku mapy otwarte są dwa portale: lewy rozpoczyna następną falę, prawy prowadzi do bazy. Twój postęp zostaje zachowany.',
    'pt': 'Dois portais estão abertos no centro do mapa: o da esquerda inicia a próxima onda, o da direita leva para casa. Seu progresso é '
          'mantido.',
}
GATE_PROTECTION = {
    'en': '{name} cannot be damaged while other aliens are alive. Destroy them first!',
    'ru': '{name} не получает урона, пока живы другие пришельцы. Сначала уничтожьте их!',
    'tr': 'Diğer uzaylılar hayattayken {name} hasar almaz. Önce onları yok et!',
    'de': '{name} kann nicht beschädigt werden, solange andere Aliens leben. Zerstöre sie zuerst!',
    'es': '{name} no puede recibir daño mientras sigan vivos otros alienígenas. ¡Destrúyelos primero!',
    'fr': '{name} ne peut pas être endommagé tant que d’autres aliens sont en vie. Détruis-les d’abord !',
    'pl': '{name} nie otrzymuje obrażeń, dopóki żyją inni obcy. Najpierw ich zniszcz!',
    'pt': '{name} não pode ser danificado enquanto outros alienígenas estiverem vivos. Destrua-os primeiro!',
}
GATE_PROTECTION_ENDED = {
    'en': '{name} is vulnerable now!',
    'ru': '{name} теперь без защиты!',
    'tr': '{name} artık savunmasız!',
    'de': '{name} ist jetzt verwundbar!',
    'es': '¡{name} ya es vulnerable!',
    'fr': '{name} est désormais vulnérable !',
    'pl': '{name} może teraz otrzymywać obrażenia!',
    'pt': '{name} agora está vulnerável!',
}
GATE_LAST_WAVE = {
    'en': 'Final wave! Destroy all aliens to complete the gate.',
    'ru': 'Последняя волна! Уничтожьте всех пришельцев, чтобы пройти врата.',
    'tr': 'Son dalga! Kapıyı tamamlamak için tüm uzaylıları yok et.',
    'de': 'Letzte Welle! Zerstöre alle Aliens, um das Tor abzuschließen.',
    'es': '¡Última oleada! Destruye a todos los alienígenas para completar la puerta.',
    'fr': 'Dernière vague ! Détruis tous les aliens pour terminer le portail.',
    'pl': 'Ostatnia fala! Zniszcz wszystkich obcych, aby ukończyć bramę.',
    'pt': 'Última onda! Destrua todos os alienígenas para concluir o portal.',
}
GATE_SHIELD_GAP = {
    'en': '{name} is vulnerable! Its Insta-Shield returns in {sec} seconds.',
    'ru': '{name} без защиты! Insta-Shield вернётся через {sec} с.',
    'tr': '{name} savunmasız! Insta-Shield {sec} saniye içinde geri gelecek.',
    'de': '{name} ist verwundbar! Sein Insta-Shield kehrt in {sec} Sekunden zurück.',
    'es': '¡{name} es vulnerable! Su Insta-Shield vuelve en {sec} segundos.',
    'fr': '{name} est vulnérable ! Son Insta-Shield revient dans {sec} secondes.',
    'pl': '{name} może otrzymywać obrażenia! Insta-Shield wróci za {sec} s.',
    'pt': '{name} está vulnerável! O Insta-Shield volta em {sec} segundos.',
}
GATE_PLUTUS_ENTRY = {
    'en': 'Gauntlet of Plutus: {total} waves in random order.',
    'ru': 'Gauntlet of Plutus: волн — {total}, порядок случайный.',
    'tr': 'Gauntlet of Plutus: rastgele sırayla {total} dalga.',
    'de': 'Gauntlet of Plutus: {total} Wellen in zufälliger Reihenfolge.',
    'es': 'Gauntlet of Plutus: {total} oleadas en orden aleatorio.',
    'fr': 'Gauntlet of Plutus : {total} vagues dans un ordre aléatoire.',
    'pl': 'Gauntlet of Plutus – liczba fal: {total}, w losowej kolejności.',
    'pt': 'Gauntlet of Plutus: {total} ondas em ordem aleatória.',
}
GATE_PLUTUS_PROTECTION = {
    'en': 'Plutus is protected by his turrets. Destroy the turrets first!',
    'ru': 'Plutus под защитой своих турелей. Сначала уничтожьте турели!',
    'tr': 'Plutus’u taretleri koruyor. Önce taretleri yok et!',
    'de': 'Plutus wird von seinen Geschütztürmen geschützt. Zerstöre zuerst die Geschütztürme!',
    'es': 'Plutus está protegido por sus torretas. ¡Destruye primero las torretas!',
    'fr': 'Plutus est protégé par ses tourelles. Détruis d’abord les tourelles !',
    'pl': 'Plutusa chronią jego wieżyczki. Najpierw zniszcz wieżyczki!',
    'pt': 'Plutus está protegido por suas torres. Destrua as torres primeiro!',
}
GATE_OVERLORD_PROTECTION = {
    'en': 'The Gygerim Overlord is shielded while its minions live.',
    'ru': 'Gygerim Overlord под защитой, пока живы его приспешники.',
    'tr': 'Gygerim Overlord, yardakçıları hayattayken kalkanla korunur.',
    'de': 'Der Gygerim Overlord ist geschützt, solange seine Diener leben.',
    'es': 'El Gygerim Overlord está protegido mientras vivan sus esbirros.',
    'fr': 'Le Gygerim Overlord est protégé tant que ses sbires sont en vie.',
    'pl': 'Gygerim Overlord jest osłonięty, dopóki żyją jego sługi.',
    'pt': 'O Gygerim Overlord fica protegido enquanto seus lacaios estiverem vivos.',
}
GATE_NO_MORE_LIVES = {
    'en': 'You cannot buy more lives for this gate.',
    'ru': 'Для этих врат больше нельзя купить жизни.',
    'tr': 'Bu kapı için daha fazla can satın alamazsın.',
    'de': 'Für dieses Tor kannst du keine weiteren Leben kaufen.',
    'es': 'No puedes comprar más vidas para esta puerta.',
    'fr': 'Tu ne peux plus acheter de vies pour ce portail.',
    'pl': 'Nie możesz kupić więcej żyć dla tej bramy.',
    'pt': 'Você não pode comprar mais vidas para este portal.',
}
GATE_DAILY_RESET = {
    'en': '{name}: the daily reset closed the gate.',
    'ru': '{name}: ежедневный сброс закрыл врата.',
    'tr': '{name}: günlük sıfırlama kapıyı kapattı.',
    'de': '{name}: Der tägliche Reset hat das Tor geschlossen.',
    'es': '{name}: el reinicio diario ha cerrado la puerta.',
    'fr': '{name} : la réinitialisation quotidienne a fermé le portail.',
    'pl': '{name}: dzienny reset zamknął bramę.',
    'pt': '{name}: o reinício diário fechou o portal.',
}
GATE_SPACE_UNCERTAINTY = {
    'en': 'Plutus: Space Uncertainty! Get into a green circle!',
    'ru': 'Plutus: Space Uncertainty! Скорее в зелёный круг!',
    'tr': 'Plutus: Space Uncertainty! Yeşil bir çembere gir!',
    'de': 'Plutus: Space Uncertainty! Ab in einen grünen Kreis!',
    'es': 'Plutus: ¡Space Uncertainty! ¡Métete en un círculo verde!',
    'fr': 'Plutus : Space Uncertainty ! Entre dans un cercle vert !',
    'pl': 'Plutus: Space Uncertainty! Wleć do zielonego kręgu!',
    'pt': 'Plutus: Space Uncertainty! Entre em um círculo verde!',
}
GATE_LIFE_LOST = {
    'en': '{name}: you lost a life.',
    'ru': '{name}: вы потеряли жизнь.',
    'tr': '{name}: bir can kaybettin.',
    'de': '{name}: Du hast ein Leben verloren.',
    'es': '{name}: has perdido una vida.',
    'fr': '{name} : tu as perdu une vie.',
    'pl': '{name}: tracisz jedno życie.',
    'pt': '{name}: você perdeu uma vida.',
}
GATE_TEXT = {t['en']: t for t in (GATE_ENTRY, GATE_ONGOING, GATE_WAVE_STARTED, GATE_GROUP_LEFT, GATE_WAVE_LEFT, GATE_WAVE_SURVIVED,
                                  GATE_WAVE_FINISHED, GATE_NEXT_MAP, GATE_NEXT_WAVE, GATE_PROTECTION, GATE_PROTECTION_ENDED, GATE_LAST_WAVE,
                                  GATE_SHIELD_GAP, GATE_PLUTUS_ENTRY, GATE_PLUTUS_PROTECTION, GATE_OVERLORD_PROTECTION, GATE_NO_MORE_LIVES,
                                  GATE_DAILY_RESET, GATE_SPACE_UNCERTAINTY, GATE_LIFE_LOST)}


def gate_msg(text, lang, **kw):
    """A gate message (galaxy_gates.Run.say, event_gate.Run.say and the gate modules' own lines) in the client's language: only a text
    equal to a built-in English one (GATE_TEXT) has translations; any other text (a world's own, the client's "key:" lines, "-=- {sec} -=-")
    is formatted as it is, as before. A translation that does not fit the values falls back to the English text."""
    t = GATE_TEXT.get(text)
    s = t.get(code(lang)) if t else None
    if s:
        try:
            return s.format(**kw)
        except (KeyError, IndexError, ValueError):
            pass
    return text.format(**kw)
