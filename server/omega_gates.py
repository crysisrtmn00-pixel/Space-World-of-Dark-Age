"""Omega AutoTactic through the gates (user request 2026-12-19, screenshot 37: «и возможность проходить все GG»): the client's own
autopilot (HangUpAI, autopilot.py) plays a Galaxy Gate or an event gate to the end, lives and repairs included.

What the client does by itself (1.1.120 disassembly, round 2026-12-19 r_omega_gg):
  - on a map of its gate list (XMLComponent.GateMapIDs, from maps-config.xml: a map whose missionName / name holds "GG") Omega fights every
    alien of the map that has no Insta-Shield (the selection lists do not count there), and with nothing left it flies to the first portal of
    the map that is not a "Standard portal" (design 1) and jumps (MapAssetActivationRequest + JumpRequest): our next wave's portal, never the
    exit (design 1);
  - a map load keeps Omega on only between two maps of that list (MapInfo.IsGalaxyGateFight: the map and the one before it); any other
    map load switches it off, and so does the ship's destruction (ShipDestroyedCommandHandler -> UnitHelper.RefreshAutoState).
What stopped it, per gate:
  - Kuiper (300-304: missionName "Kuiper Gate") and the event gates on maps without "GG" in their names (Gauntlet of Plutus 410-415 /
    450-455, Quarantine Zone 229, Permafrost Fissure 228, Compromising Invasion 305, Devolarium Attack 223) are not on the client's list:
    there Omega fought only the aliens of its selection list, never took the next wave's portal and was switched off by every map change.
    The plugin (OmegaGate.cs) takes the server's list of gate maps ('0|OO|OMEGA|MAPS|...', sent with every ready bundle) as gate maps too.
  - every gate: a death switched Omega off and the ship waited on the kill screen; entering a gate from X-1 (the gate's portal) switched it
    off as well, so a gate started from X-1, or continued after a repair, ran without Omega.
What this module does (an extra-events system of the session, extra_events.py; Game Setting 'omega_gates', on by default):
  - the ship destroyed in a gate while Omega ran (the autopilot's state START at the death: the client's STOP comes after the
    ShipDestroyedCommand): REVIVE_DELAY s later the free repair at the base (the kill screen's only gate option, as Auto Mode's
    pilot/tasks/recover); with lives left the ship then goes back into the gate through the gate's portal by the base (the gate's map of
    the current wave, World.auto_jump) and Omega is switched on again on arrival ('0|OO|OMEGA|ON': the plugin keeps / switches Omega on
    at the next load of a gate map); with no life left (the gate is lost) it stays at the base with Omega off. A move of the pilot's own
    before the jump calls the return off.
  - an event gate completed while Omega runs: home through its exit portal after EXIT_DELAY s (a Galaxy Gate does that by itself,
    galaxy_gates.Run.complete; an event gate leaves the pilot inside, and Omega never takes a "Standard portal").
  - Game Setting 'omega_gate' (the panel's choice of gate): Omega switched on (AutopilotStatus START) on a map where that gate's portal
    stands (the company's X-1) takes the ship into the gate if it is prepared and has lives ('Any prepared gate': the first one, in the
    order of the Galaxy Gates window, then the event gates).
Auto Mode (pilot/) playing the ship has its own revive and gate trip: nothing happens here while it runs."""
import sys, time

import event_gate as EKP
import galaxy_gates as GALAXY
import settings as SET
import texts as TX
import world as W
from legacy_protocol import legacy

TAG = '0|OO|OMEGA|'            # LegacyModule lines for the plugin (OmegaGate.cs)
START = 0                      # AutopilotStatus START (autopilot.py)
REVIVE_DELAY = 5.0             # the kill screen stays a moment (the player sees what happened; as Auto Mode)
ENTER_DELAY = 4.0              # on the map of the gate's portal after the repair: this long before the jump into the gate
RETRY_SEC = 30.0               # a gate entry that did not happen: the next try at the earliest
EXIT_DELAY = 5.0               # an event gate completed while Omega runs: home through its exit portal after this (a Galaxy Gate does it itself)
MOVED = 150                    # the pilot's own move since the repair (Omega is off then): the return into the gate is called off
# the panel's 'omega_gate' (settings.py, same order): None off, '*' any prepared gate, then the Galaxy Gates window's gates
CHOICES = (None, '*', 'alpha', 'beta', 'gamma', 'delta', 'epsilon', 'zeta', 'kappa', 'lambda', 'kronos', 'hades', 'streuner', 'hermes')

RU_GATE = {'alpha': 'Альфа', 'beta': 'Бета', 'gamma': 'Гамма', 'delta': 'Дельта', 'epsilon': 'Эпсилон', 'zeta': 'Зета', 'kappa': 'Каппа',
           'lambda': 'Лямбда', 'kronos': 'Кронос', 'hades': 'Хейдс', 'kuiper': 'Койпер', 'streuner': 'Койпер', 'hermes': 'Гермес'}
OMEGA_BACK = {
    'en': 'Omega: the ship goes back into {name} ({n} lives left).',
    'ru': '«Омега»: корабль возвращается во врата {name} (осталось жизней: {n}).',
    'tr': 'Omega: gemi {name} içine geri dönüyor ({n} can kaldı).',
    'de': 'Omega: Das Schiff kehrt ins {name} zurück (noch {n} Leben).',
    'es': 'Omega: la nave vuelve a {name} (quedan {n} vidas).',
    'fr': 'Omega : le vaisseau retourne dans {name} ({n} vies restantes).',
    'pl': 'Omega: statek wraca do bramy {name} (pozostało żyć: {n}).',
    'pt': 'Omega: a nave volta para {name} (restam {n} vidas).',
    'ro': 'Omega: nava se întoarce în {name} ({n} vieți rămase).',
}
OMEGA_ENTER = {
    'en': 'Omega: the ship enters {name}.',
    'ru': '«Омега»: корабль входит во врата {name}.',
    'tr': 'Omega: gemi {name} içine giriyor.',
    'de': 'Omega: Das Schiff fliegt ins {name}.',
    'es': 'Omega: la nave entra en {name}.',
    'fr': 'Omega : le vaisseau entre dans {name}.',
    'pl': 'Omega: statek wlatuje do bramy {name}.',
    'pt': 'Omega: a nave entra em {name}.',
    'ro': 'Omega: nava intră în {name}.',
}
OMEGA_LOST = {
    'en': 'Omega: {name} has no lives left, so the ship stays at the base.',
    'ru': '«Омега»: у врат {name} не осталось жизней, корабль остаётся на базе.',
    'tr': 'Omega: {name} için can kalmadı, gemi üste kalıyor.',
    'de': 'Omega: {name} hat keine Leben mehr, das Schiff bleibt an der Basis.',
    'es': 'Omega: a {name} no le quedan vidas, así que la nave se queda en la base.',
    'fr': 'Omega : {name} n’a plus de vies, le vaisseau reste à la base.',
    'pl': 'Omega: brama {name} nie ma już żyć, statek zostaje w bazie.',
    'pt': 'Omega: {name} não tem mais vidas, então a nave fica na base.',
    'ro': 'Omega: {name} nu mai are vieți, așa că nava rămâne la bază.',
}
OMEGA_NO_PORTAL = {
    'en': "Omega: {name}'s portal is not on this map. Fly to it and switch Omega on there.",
    'ru': '«Омега»: портала врат {name} нет на этой карте. Долетите до него и включите «Омегу» там.',
    'tr': "Omega: {name} portalı bu haritada değil. Portala uç ve Omega'yı orada aç.",
    'de': 'Omega: Das Portal von {name} ist nicht auf dieser Karte. Flieg hin und schalte Omega dort ein.',
    'es': 'Omega: el portal de {name} no está en este mapa. Vuela hasta él y activa Omega allí.',
    'fr': "Omega : le portail de {name} n'est pas sur cette carte. Vole jusqu'à lui et active Omega là-bas.",
    'pl': 'Omega: portalu bramy {name} nie ma na tej mapie. Leć do niego i tam włącz Omegę.',
    'pt': 'Omega: o portal de {name} não está neste mapa. Voe até ele e ligue o Omega lá.',
    'ro': 'Omega: portalul pentru {name} nu este pe această hartă. Zboară până la el și pornește Omega acolo.',
}


def gate_maps():
    """Every map a Galaxy Gate or an event gate is played on (the plugin's gate map list)."""
    return sorted(set(GALAXY.BY_MAP) | set(EKP.BY_MAP))


def maps_line():
    return legacy(TAG + 'MAPS|' + (','.join(str(m) for m in gate_maps()) if SET.get('omega_gates') else ''))


def on_line():
    return legacy(TAG + 'ON')


def run_of(world):
    """('gg' | 'eg', key) of the gate played on the world's map (a gate run is there), else None."""
    if world is None or not getattr(world, 'gate', None):
        return None
    m = int(world.map_id)
    if m in GALAXY.BY_MAP and isinstance(world.gate, GALAXY.Run) and not isinstance(world.gate, EKP.Run):
        return 'gg', GALAXY.BY_MAP[m]
    if m in EKP.BY_MAP and isinstance(world.gate, EKP.Run):
        return 'eg', EKP.BY_MAP[m]
    return None


class OmegaGates:
    def __init__(self, session, log=print):
        self.s, self.log = session, log
        self.w = None
        self.revive_at = None          # the time of the free repair after a death in a gate while Omega ran
        self.back = None               # the gate to go back into after the repair: {kind, key, lives, at, pos, map}
        self.next_try = 0.0            # Omega's gate choice on the gate's portal map: the next entry try at the earliest
        self.noted = set()             # (gate, map) whose "no portal here" was said
        self.left = None               # the world whose completed event gate Omega has left (once)

    # ------------------------------------------------------------ state
    def running(self):
        """Omega runs (the client's last AutopilotStatus was START)."""
        return ((self.s.profile.d.get('autopilot') or {}).get('state')) == START

    def auto_mode(self):
        """Auto Mode (pilot/) plays this session's ship: it has its own revive and gate trip."""
        ps = sys.modules.get('pilot.system')
        return bool(ps and any(p.running and p.session is self.s for p in list(getattr(ps, 'RUNNING', ()))))

    def name(self, kind, key):
        return (GALAXY.GATES if kind == 'gg' else EKP.GATES)[key]['name']

    def shown(self, kind, key):
        """The gate's name in the pilot's language for the screen lines ('Alpha Gate' stayed English inside the Russian sentence:
        in-game check 2026-12-19): the client's own Russian gate names, other languages through the map names' table."""
        lang = (TX.lang_of(self.w) or '')[:2]
        if kind == 'gg' and lang == 'ru' and key in RU_GATE:
            return '\u00ab%s\u00bb' % RU_GATE[key]
        name = self.name(kind, key)
        try:
            import map_links as H
            return H.localized(name, lang) or name
        except Exception:
            return name

    def lives(self, kind, key):
        """(ready, lives) of the gate (an event gate: a run of the event's current edition)."""
        if kind == 'gg':
            G = self.s.gates.gate(key)
            return bool(G.get('ready')), int(G.get('hp', 0))
        eg = self.s.event_gates
        G = eg.gate(key)
        return bool(eg.running(key)), int(G.get('hp', 0))

    def say(self, table, **kw):
        return GALAXY.screen(TX.say(table, TX.lang_of(self.w), **kw), big=True)

    # ------------------------------------------------------------ hooks (extra_events.ExtraEvents)
    def login_msgs(self):
        return [maps_line()]

    def attach(self, world):
        self.w = world
        self.next_try = time.time() + ENTER_DELAY
        b = self.back
        if b is not None:
            if run_of(world) == (b['kind'], b['key']):
                self.back = None                       # back in the gate (by its portal or by the pilot)
            else:
                b.update(at=time.time() + ENTER_DELAY, pos=world.hero_pos(), map=world.map_id)
        return []

    def event(self, kind, kw):
        if kind == 'death':
            return self.died()
        return []

    def died(self):
        """The ship was destroyed (World.hero_death -> ach 'death'; World.gate_lives is set by then)."""
        w = self.w
        r = run_of(w)
        if r is None or not SET.get('omega_gates') or not self.running() or self.auto_mode():
            return []
        left = getattr(w, 'gate_lives', None)
        if left is None:                               # the gate was over already (void / done): nothing to go back to
            return []
        kind, key = r
        self.revive_at = time.time() + REVIVE_DELAY
        if left > 0:
            self.back = dict(kind=kind, key=key, lives=left, at=None, pos=None, map=None)
            self.log('   Omega in %s: ship destroyed, %d lives left: repair at the base in %.0f s, then back into the gate'
                     % (self.name(kind, key), left, REVIVE_DELAY))
            return []
        self.back = None
        self.log('   Omega in %s: ship destroyed, no life left (the gate is lost): repair at the base in %.0f s, Omega stays off'
                 % (self.name(kind, key), REVIVE_DELAY))
        return [self.say(OMEGA_LOST, name=self.shown(kind, key))]

    def tick(self, now):
        w = self.w
        if w is None or getattr(w, 'stopped', False) or not SET.get('omega_gates'):
            return []
        if self.auto_mode():
            self.revive_at = self.back = None
            return []
        if w.hero_dead:
            if self.revive_at is not None and now >= self.revive_at:
                self.revive_at = None
                self.revive(w)
            return []
        self.revive_at = None                          # repaired (by the pilot's own click too)
        if w.jumping or not w.running:
            return []
        b = self.back
        if b is not None:
            if b['pos'] is None:                       # alive again on the gate map (Hades' respawn there, the pilot's own click):
                if run_of(w) == (b['kind'], b['key']):  # nothing to go back to
                    self.back = None
                return []
            hx, hy = w.hero_pos(now)
            if abs(hx - b['pos'][0]) + abs(hy - b['pos'][1]) > MOVED:
                self.log('   Omega: the pilot flew off after the repair, %s is not entered' % self.name(b['kind'], b['key']))
                self.back = None
            elif now >= b['at']:
                self.back = None
                ready, lives = self.lives(b['kind'], b['key'])
                if ready and lives > 0:
                    return self.enter(b['kind'], b['key'], OMEGA_BACK, n=lives)
                self.log('   Omega: %s is no longer prepared (lives %d), not entered' % (self.name(b['kind'], b['key']), lives))
            return []
        r = run_of(w)
        if r is not None and r[0] == 'eg' and getattr(w.gate, 'phase', '') == 'done' and self.left is not w and self.running():
            self.left = w                              # an event gate has no automatic return (a Galaxy Gate's Run.complete has):
            g = next((x for x in w.gates if x.get('exit')), None)      # Omega takes the exit home, as it finishes a Galaxy Gate
            if g is not None:
                w.auto_jump(g, EXIT_DELAY)
                self.log('   Omega: %s completed, home through its exit portal in %.0f s' % (self.name(*r), EXIT_DELAY))
            return []
        choice = CHOICES[SET.get('omega_gate')] if 0 <= SET.get('omega_gate') < len(CHOICES) else None
        if choice and self.running() and run_of(w) is None and now >= self.next_try:
            self.next_try = now + RETRY_SEC
            pick = self.chosen(w, choice)
            if pick:
                return self.enter(pick[0], pick[1], OMEGA_ENTER)
        return []

    # ------------------------------------------------------------ actions
    def portal(self, w, kind, key):
        """The gate's entry portal on this map (the Galaxy Gate's by the base on X-1, an event gate's on its entry map)."""
        return next((g for g in w.gates if g.get('gate') == key and not g.get('exit')
                     and bool(g.get('event_gate')) == (kind == 'eg')), None)

    def chosen(self, w, choice):
        """Omega's gate choice -> (kind, key) of a prepared gate with lives whose portal is on this map, or None."""
        keys = [('gg', k) for k in GALAXY.GATES] + [('eg', k) for k in EKP.GATES] if choice == '*' else [('gg', choice)]
        for kind, key in keys:
            if (kind == 'gg' and key not in GALAXY.GATES) or (kind == 'eg' and key not in EKP.GATES):
                continue
            ready, lives = self.lives(kind, key)
            if not (ready and lives > 0):
                continue
            if self.portal(w, kind, key) is not None:
                return kind, key
            if choice != '*' and (key, w.map_id) not in self.noted:
                self.noted.add((key, w.map_id))
                w.send([self.say(OMEGA_NO_PORTAL, name=self.shown(kind, key))])
        return None

    def enter(self, kind, key, table, **kw):
        """Into the gate through its portal on this map: the plugin keeps Omega on at the gate map's load, the jump as the gate's own
        automatic return (World.auto_jump: the jump countdown, then the session's map change)."""
        w = self.w
        g = self.portal(w, kind, key)
        if g is None:
            if (key, w.map_id) not in self.noted:
                self.noted.add((key, w.map_id))
                w.send([self.say(OMEGA_NO_PORTAL, name=self.shown(kind, key))])
            self.log('   Omega: no portal of %s on map %s' % (self.name(kind, key), w.map_id))
            return []
        w.send([on_line(), self.say(table, name=self.shown(kind, key), **kw)])
        w.auto_jump(g, 0.5)
        self.log('   Omega: into %s through portal %d (%s -> map %s)' % (self.name(kind, key), g['gateId'], w.map_id, g['target']))
        return []

    def revive(self, w):
        """The kill screen's free repair at the base (World.kill_screen_repair; from a gate map the server sends the ship to the company's
        home map). The gate's portal there is where the return starts (tick)."""
        if W.REPAIR_BASE not in w.repair_offers():
            return
        self.log('   Omega: free repair at the base after the death in the gate')
        w.kill_screen_repair({'selection': {'repairTypeValue': W.REPAIR_BASE}})
