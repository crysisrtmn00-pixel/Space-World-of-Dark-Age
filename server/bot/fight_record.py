"""The fight record between a bot and a pilot, so that what a bot says about their fights follows what really happened.

User report 2026-12-18 (screenshots 13/14): the player shot Es2_λþØ down on 2-4; the bot whispered "ну ты и попал, в следующий раз
отыграюсь" and "в следующий раз я тебя на 2-4 вообще не пущу", then "ржёшь как конь, после того как я тебя на 2-4 вынес?". The model had
been given only "he killed you 1 times" among other counts and invented a win; the harsh banter template "says the guy i farm every
day" is said to anyone, whatever the record.

The record: personality.Memory counts killed_me / i_killed per person and keeps the last fight (Memory.event: e['f'] = [won, time,
map]). note() states it plainly for the language model's prompts (llm.shared_history, the room reply, the agent's memory look-up);
claim() spots a line in which the bot says it shot the other one down, beat or farms him (the 8 chat languages); honest() lets such a
line through only when the record allows it, otherwise the bot says one of its own lines for that situation instead (a loss: the
'died' lines such as "rematch?", "lucky"; no fight at all: the 'reply_insult' lines).
"""
import re
import time
import unicodedata

from . import memories as MEM
from . import speech as SPC

RECENT_SEC = 3600          # a win is not claimed within this long after losing to the same pilot (the conversation is about that fight)


def _normalize(s):
    """As llm._normalize (lowercase, accents dropped: players often type without them); a copy, llm imports this module."""
    s = str(s or '').lower().replace('ı', 'i').replace('ß', 'ss').replace('ł', 'l')
    return ''.join(c for c in unicodedata.normalize('NFKD', s) if not unicodedata.combining(c))


def record(b, name):
    """-> {'name', 'won', 'lost', 'last': [won, time, map] or None} or None when the two never fought (as far as the bot remembers)."""
    e = b.memory.d.get(str(name or '').lower()) if name else None
    if not e:
        return None
    n = e.get('n') or {}
    won, lost = int(n.get('i_killed', 0)), int(n.get('killed_me', 0))
    if not won and not lost:
        return None
    return {'name': e.get('name') or str(name), 'won': won, 'lost': lost, 'last': e.get('f')}


def _times(k):
    return 'once' if k == 1 else 'twice' if k == 2 else '%d times' % k


def note(b, name, now=None, always=True):
    """The record as a prompt sentence ('' when they never fought and always is False)."""
    now = time.time() if now is None else now
    r = record(b, name)
    if r is None:
        return (' You have never fought %s: never claim you beat him or that he beat you.' % name) if always and name else ''
    who = r['name']
    text = ' FIGHT RECORD with %s (the truth, never contradict it): %s, %s.' % (
        who, '%s shot you down %s' % (who, _times(r['lost'])) if r['lost'] else '%s never shot you down' % who,
        'you shot him down %s' % _times(r['won']) if r['won'] else 'you never shot him down')
    last = r['last']
    if last:
        text += ' The last fight was %s%s and %s.' % ('on %s, ' % last[2] if last[2] else '', MEM.time_ago(now - last[1]),
                                                     'YOU won it' if last[0] else 'HE won it (you lost)')
    if not r['won']:
        text += ' So never say or hint that you beat, killed, farmed or took him out.'
    elif last and not last[0]:
        text += ' Own that you lost the last one (an excuse, revenge talk); never claim you won it.'
    return text


# a line in which the speaker says he shot the other one down / beat him / farms him; written plainly, normalized like the text (_normalize).
# A negation before the verb ("я тебя не убил", "no te mate") is not a claim; a threat about the future ("i'll kill you") is not one either.
# Nor are the lines a lost fight brings (review 2026-12-19: honest() swapped them for a template): a would-have ("я бы тебя вынес", "hätte
# ich dich zerlegt"), an almost ("я тебя почти вынес", "casi te maté", "prawie cię zabiłem"), the other one as the winner ("я тебя
# запомнил, ты меня слил"), a present-tense threat ("next time i kill you", "je te tue"), aliens or a third pilot ("die aliens die ich
# farme", "os aliens que eu mato", "the bot i killed"), a race for a box ("i beat you to that box")
def _words(*w):
    return '|'.join(sorted({re.escape(_normalize(x)) for x in w}, key=len, reverse=True))


# an intervening word that is not a negation, a would-have / almost word or a pronoun that makes someone else the subject or the victim
_ANY = (r'(?:\s+(?!(?:не|ни|бы|б|почти|чуть|ты|вы|он|она|они|меня|мне|кто|nie|nicht|no|nao|pas|never|not|fast|beinahe|hatte|haette|hatt|'
        r'wurde|wuerde|du|mich|mir|wer|prawie|ty|mnie|kalsin)\b)\S+)')
_EN = _words('killed', 'destroyed', 'smoked', 'wrecked', 'rekt', 'owned', 'own', 'farmed', 'farm', 'beat',
             'beaten', 'pwned', 'clapped', 'demolished', 'erased', 'deleted', 'popped', 'crushed', 'smashed', 'outplayed', 'nuked',
             'melted', 'ended', 'bodied', 'obliterated', 'annihilated', 'flattened', 'humiliated', 'wiped', 'one shot', 'oneshot')
_RU = _words('вынес', 'вынесла', 'убил', 'убила', 'слил', 'слила', 'разнёс', 'разнесла', 'уничтожил', 'уничтожила', 'завалил',
             'завалила', 'сбил', 'сбила', 'порвал', 'порвала', 'нагнул', 'нагнула', 'раскатал', 'раскатала', 'положил', 'уложил',
             'грохнул', 'взорвал', 'размотал', 'разобрал', 'уделал', 'уделала', 'снёс', 'снесла', 'победил', 'победила', 'отлупил',
             'раздавил', 'фармлю', 'фармил', 'зафармил', 'нафармил', 'отфармил', 'пристрелил', 'подбил', 'сжёг', 'выношу', 'убиваю',
             'сливаю', 'разношу', 'нагибаю', 'раскатываю', 'уничтожаю', 'отправил на базу', 'отправила на базу')
_RU_NOW = _words('фармлю', 'убиваю', 'сливаю', 'выношу', 'разношу', 'нагибаю', 'валю')
_TR = _words('öldürdüm', 'öldürüyorum', 'patlattım', 'patlatıyorum', 'indirdim', 'yok ettim', 'yendim', 'dövdüm', 'farmladım',
             'farmlıyorum', 'kestim', 'kesiyorum', 'uçurdum', 'harcadım', 'ezdim', 'gömdüm', 'bitirdim', 'parçaladım', 'dağıttım',
             'düşürdüm', 'yaktım', 'sildim', 'temizledim', 'üsse yolladım', 'üsse gönderdim')
_TR_REL = _words('kestiğim', 'öldürdüğüm', 'farmladığım', 'yendiğim', 'dövdüğüm', 'patlattığım', 'ezdiğim')
_DE = _words('gekillt', 'zerlegt', 'abgeschossen', 'vernichtet', 'plattgemacht', 'weggeballert', 'gefarmt', 'abgefarmt', 'besiegt',
             'zerstört', 'umgehauen', 'weggeputzt', 'getötet', 'erledigt', 'weggehauen', 'ausgeschaltet', 'geschlagen', 'weggeklatscht',
             'weggeknallt', 'umgenietet', 'geownt', 'gebasht')
_DE_NOW = _words('farme', 'farm', 'kille', 'zerlege', 'besiege', 'owne', 'boxe')
_ES = _words('maté', 'matado', 'destruí', 'destruido', 'reventé', 'reventado', 'eliminé', 'eliminado', 'derribé', 'derribado',
             'farmeé', 'farmeado', 'farmeo', 'gané', 'ganado', 'vencí', 'vencido', 'aplasté', 'aplastado', 'liquidé', 'liquidado',
             'bajé', 'tumbé', 'tumbado', 'volé', 'volado', 'humillé', 'humillado', 'borré', 'borrado', 'destrocé', 'destrozado',
             'mandé a la base')
_ES_NOW = _words('farmeo', 'mato', 'reviento', 'destrozo', 'aplasto', 'gano')
_FR = _words('tué', 'détruit', 'explosé', 'démoli', 'farmé', 'battu', 'abattu', 'éclaté', 'défoncé', 'massacré', 'descendu', 'dégommé',
             'atomisé', 'plié', 'fumé', 'écrasé', 'rasé', 'pulvérisé', 'humilié', 'ratatiné', 'renvoyé à la base', 'eu')
_FR_NOW = _words('farme', 'farm', 'tue', 'détruis', 'éclate', 'défonce', 'démolis', 'écrase', 'massacre', 'dégomme')
_PL = _words('zabiłem', 'zabiłam', 'rozwaliłem', 'rozwaliłam', 'zniszczyłem', 'zniszczyłam', 'zestrzeliłem', 'zestrzeliłam',
             'pokonałem', 'pokonałam', 'sfarmiłem', 'zaorałem', 'zaorałam', 'zmiażdżyłem', 'wyjaśniłem', 'rozjechałem', 'rozniosłem',
             'załatwiłem', 'załatwiłam', 'ubiłem', 'zgasiłem', 'odstrzeliłem', 'wysadziłem', 'ograłem', 'zjechałem', 'farmiłem',
             'posłałem do bazy')
_PL_NOW = _words('farmię', 'zabijam', 'rozwalam', 'ogrywam', 'niszczę')
_PT = _words('matei', 'destruí', 'explodi', 'derrubei', 'farmei', 'venci', 'amassei', 'detonei', 'arrebentei', 'humilhei', 'eliminei',
             'abati', 'esmaguei', 'quebrei', 'apaguei', 'mandei pra base', 'mandei pra base')
_PT_NOW = _words('farmo', 'mato', 'destruo', 'amasso', 'detono')

_CLAIMS = [re.compile(p) for p in (
    # English: "i took you out", "i've farmed you", "after i killed u", "the guy i farm every day", "you got rekt by me"
    r"(?<!\bif )(?<!\bdid )\bi(?:'?ve| have| just| already| totally| literally| so| easily| fully)*\s+(?:%s)\s+"
    r"(?:you|u|ya|yo|your\s+(?:ship|ass|butt))\b(?!\s+to\b)" % _EN,
    r"\bi(?:'?ve| have| just| already)*\s+(?:took|taken)\s+(?:you|u|ya)\s+(?:out|down)\b",
    r"\bi(?:'?ve| have| just| already)*\s+(?:shot|blew)\s+(?:you|u|ya)\s+(?:down|up)\b",
    r"\bi(?:'?ve| have| just| already)*\s+sent\s+(?:you|u|ya)\s+(?:back|home|to\s+(?:base|the\s+station|repair))",
    r"\b(?:guy|noob|kid|dude|clown|man|loser)\s+(?:that\s+|who\s+)?i\s+(?:farm|farmed|kill|killed|own|owned|beat|wreck|wrecked|destroy|destroyed)\b",
    r"\b(?:you|u)\s+(?:got|were|was|get)\s+(?:killed|destroyed|farmed|owned|rekt|wrecked|beaten|smoked|clapped|deleted|popped|shot down|taken out)\s+by\s+me\b",
    # Russian: "я тебя на 2-4 вынес", "я вынес тебя", "кого я фармлю каждый день"
    r"(?<!\w)я%s{0,3}?\s+(?:тебя|тя)%s{0,3}?\s+(?:%s)(?!\w)" % (_ANY, _ANY, _RU),
    r"(?<!\w)я%s{0,2}?\s+(?:%s)\s+(?:тебя|тя)(?!\w)" % (_ANY, _RU),
    r"(?<!\w)(?:кого|которого)\s+я\s+(?:%s)(?!\w)" % _RU_NOW,
    # Turkish: "seni 2-4'te patlattım", "her gün kestiğim adam"
    r"\bseni%s{0,3}?\s+(?:%s)\b" % (_ANY, _TR),
    r"\b(?:%s)\s+(?:adam|eleman|cocuk|noob|kisi|biri|tip)\b" % _TR_REL,
    # German: "ich hab dich auf 2-4 zerlegt", "der den ich jeden tag farme", "ich farme dich"
    r"(?<!\bhatte )(?<!\bhaette )(?<!\bhatt )\b(?:ich|hab|habe)\b%s{0,2}?\s+dich%s{0,3}?\s+(?:%s)\b(?!\s+(?:hatte|haette|hatt)\b)" % (
        _ANY, _ANY, _DE),
    r"\b(?:den|dem)\s+ich%s{0,3}?\s+(?:%s)\b" % (_ANY, _DE_NOW),
    r"\bich\s+(?:farme|farm|owne)\s+dich\b",                    # ("ich zerlege dich", "ich kille dich": a threat)
    # Spanish: "te maté", "te he reventado", "al que farmeo cada dia"
    r"(?<!\bno )(?<!\bcasi )(?<!\bpoco )\bte\s+(?:he\s+|e\s+)?(?:%s)\b" % _ES,
    r"\bal\s+que\s+(?:%s)\b" % _ES_NOW,
    # French: "je t'ai explosé", "celui que je farm tous les jours", "je te farme"
    r"\bt'?\s?ai\s+(?:bien\s+|deja\s+|encore\s+)?(?:%s)\b" % _FR,
    r"\bcelui\s+que\s+je\s+(?:%s)\b" % _FR_NOW,
    r"\bje\s+te\s+(?:farme|farm)\b",                            # ("je te tue": a threat)
    # Polish: "zabiłem cię", "cię rozwaliłem na 2-4", "ten którego farmię codziennie"
    r"(?<!\bnie )(?<!\bprawie )\b(?:%s)%s{0,2}?\s+(?:cie|ciebie)\b" % (_PL, _ANY),
    r"(?<!\bprawie )\b(?:cie|ciebie)%s{0,2}?\s+(?:%s)\b" % (_ANY, _PL),
    r"\b(?:ktorego|kogo)%s{0,2}?\s+(?:%s)\b" % (_ANY, _PL_NOW),
    # Portuguese: "te matei", "matei você", "o cara que eu farmo todo dia"
    r"(?<!\bnao )(?<!\bquase )\bte\s+(?:%s)\b" % _PT,
    r"(?<!\bnao )(?<!\bquase )\b(?:%s)\s+(?:voce|vc|tu|ce)\b" % _PT,
    r"\b(?:cara|mano|noob|moleque|piloto|player|jogador|tipo|otario)\s+que\s+eu\s+(?:%s)\b" % _PT_NOW,
)]


def claim(text):
    """Does the line say that the speaker shot the other one down, beat him or farms him?"""
    s = _normalize(text)
    return bool(s) and any(p.search(s) for p in _CLAIMS)


def contradicts(b, name, text, now=None):
    """The line claims a win over name that the record does not have: the bot never shot him down, or he won their last fight
    less than RECENT_SEC ago."""
    if not text or not name or not claim(text):
        return False
    now = time.time() if now is None else now
    r = record(b, name)
    if r is None or not r['won']:
        return True
    last = r['last']
    return bool(last) and not last[0] and now - last[1] < RECENT_SEC


def honest(b, name, text, now=None):
    """The line, or when it contradicts the record one of the bot's own lines for the situation ('' only when there is none)."""
    if not contradicts(b, name, text, now):
        return text
    r = record(b, name)
    return SPC.template(b, 'died' if r is not None and r['lost'] else 'reply_insult') or ''
