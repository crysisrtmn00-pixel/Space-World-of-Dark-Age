// Background ships and battles (user request 2026-12-12: "найди на моем пк клиент и извлечь из него таргет и лог и бэкграунд бои и
// бэкграунд корабли и добавь комне в space world с возможностью отключение"; this file is the "background battles" and "background ships"
// part). The reference client, another DarkOrbit-style client on the user's PC, shows far-away life behind the play plane: the map's aliens drifting
// slowly, pilot groups flying past, two-company skirmishes, squads attacking an alien, now and then a dimmed explosion. Nothing of the reference client is
// used here: the numbers of its MapAmbienceConfig (counts, speeds, intervals, radii, kill chances) and its per-map alien lists (DarkOrbit npc
// ids) were the specification only. Everything drawn is this client's own: the ships' 2D direction atlases (IconHelper
// .LoadSequenceFrameIconSprite, the frames the client's ShipComponentSystem.UpdateShipSprite shows), the laser sprites (laser0 red / laser1
// blue / laser2 green for MMO / EIC / VRU; the aliens their own shot from game.xml's laserClassID) and the explosion prefabs explosion<N>_2D.
// How:
//   - three pooled layers of plain SpriteRenderers (no collider, not under ShipRoot, no unit: nothing to click, no label, no minimap mark, no
//     selection): far (parallax p 6.5: drifting aliens, assaults on them, bursts), mid (p 5: skirmishes), near (p 3.8: flybys). Their roots
//     are placed on every drawing of the world camera (Zoom.PreCull) at C*(1-q) with scale q = S0*f / (S0*f + (p-1)*560) (C the camera, S0
//     its orthographic size, f the zoom factor): at the normal zoom q = 1/p, the client's own 1/pFactor parallax, and zooming changes them
//     like things at that depth. Their children live in "layer space": world-sized units, the view's centre = the camera's x, y.
//   - sorting layer Background (the map pictures' layer), orders 100 / 110 / 120 (+1 bolts, +2 explosions): over the map's pictures and
//     planets (orders 0..9), under everything on HeadInfo and Default (asteroid tiles, dust, ships). MapLooks' backdrop went to Background
//     -32767 to stay behind them. Tints far (0.55, 0.6, 0.7) a 0.9, mid (0.72, 0.76, 0.84), near 0.9 grey: the haze of distance.
//   - who flies: the map's alien kinds (the reference client's 35 rosters turned into this client's ship<type> atlas keys, every key checked against
//     the client's ShipsNew list; plus kinds learned from the map's own aliens) and company traffic (Goliath, Vengeance, ..., Aegis /
//     Citadel / Spearhead in each company's version). 4-1..4-4: pilots only (the user's no-aliens rule). Gates and instances: nothing.
//   - frame of a direction: the client's own formula (SetAngleSprite / UpdateShipSprite, 1.1.120 disassembly): angle = Repeat(-SignedAngle(
//     Vector2.left, d), 360) in world space (y up), 0 counts as 1, frame = ceil(angle / (360 / n)), sprite "<frame>" (checked against a
//     literal copy of the client's math on 800,000 directions). Atlases of more than 40 frames (Kristallin: 83) and the Kristallin family are
//     animation loops (game.xml rotatable="false" loopPlay="true"); one frame (Cubikon): static.
//   - performance first (the client is main-thread bound in crowds). In this interop every Unity call, Vector operator, Mathf function and
//     even Time.time goes through il2cpp_runtime_invoke and boxes its result on the IL2CPP heap, so: own math (System.Numerics, MathF), own
//     clock (Stopwatch), Unity structs filled field by field, every wrapper cached, transforms set only when they moved by about half a pixel
//     (the layer roots carry the parallax), logic at 10 Hz, pools with caps (40 ships, 48 bolts, 4 explosions), at most one new atlas load
//     every 3 s (atlases the client already holds come first; since 2026-12-13 every load asynchronous, see below), halved with 60+ ships
//     under ShipRoot or frames slower than 25 ms, no new spawns at 150+.
// Panel settings (group Interface, read live through PanelSettings; the defaults here = settings.py's): bg_ships (drifters, flybys),
// bg_battles (skirmishes, assaults, bursts), bg_density (Calm / Normal / Busy = 0.5 / 1 / 1.5). Off clears at once, on brings them back, in
// the running game. Also off: 3D mode (perspective camera), no hero, a map outside the list, the map's background not drawn, Paused
// (FpsProbe "noamb", LiveCheck "bg" screenshots of the map art). Everything starts over on a map change (MapLooks.CurrentMap).
// Live check part "amb" (LiveCheck.cs): Report, Force, FrameCheck.
// Fix 2026-12-13 (review of the first live run: everything ran, nothing was seen): the layers' depth came from the camera's far plane read
// once, on the launch screen (80000, the scene's 3D value); the 2D view's far plane is 1000. It is read again at every look (Place).
// Crash guards 2026-12-13 (review of the client crash of 2026-12-12 in Dictionary.FindEntry on a dangling key; the same crash came on
// 2026-11-14, before this file existed, so it is most likely the client's own use-after-free, and this file must stay out of its way):
//   - a map's (or a login's) build: its first MAP_QUIET s the background life is off at once and nothing of the client is called (the
//     camera, ShipRoot and ResourcesComponent wrappers of the last map are dropped and found again afterwards); then it stays off while the
//     client's own asynchronous loads run (ResourcesComponent.ProcessingAddressablesAsyncLoaderCount), LOADS_WAIT s into the map at most
//     (a load after the life began on the map holds it: nothing runs or is drawn, its ships wait where they are instead of popping out).
//   - our own new loads (an atlas the client does not hold, a laser sprite, an explosion prefab and its Instantiate: Addressables
//     WaitForCompletion also runs the client's pending loads' callbacks inside our Update) only from MAP_QUIET + LOAD_DELAY s into a map and
//     only while the client loads nothing itself; each atlas, laser and prefab we load is logged (30 lines, "... loaded by us (map M, N s
//     old)").
//   - what the client released (Unity reports it destroyed: an atlas, a laser sprite, an explosion prefab) is forgotten, checked on every
//     start and once a second while running: ships showing a released atlas leave, a pooled explosion copied from a released prefab is
//     destroyed; all of it is asked again (loaded when allowed) the next time it is wanted.
// Freeze fix 2026-12-13 (round 3; the freeze audit: Frames, Shot and MakeBlast loaded synchronously, 10-22 ms per atlas measured, an
// explosion's prefab load and copy estimated 10-40 ms, each one frame): no synchronous Addressables load of ours during play at all.
//   - The client has no asynchronous loader for a ship's atlas or a sprite (1.1.120 disassembly): IconHelper
//     .LoadSequenceFrameIconSpriteAsync is an async method without an await (its MoveNext calls the synchronous ResourcesComponentSystem
//     .LoadSequenceFrameSpriteAtlas, which on a miss runs Addressables.LoadAssetAsync(..).WaitForCompletion()), and ResourcesComponentSystem
//     .LoadSprite always ends in WaitForCompletion, also for a sprite it holds. So: what the client holds is read from what it holds; what it
//     does not hold is loaded by us through Addressables.LoadAssetAsync<T> itself (found by reflection once, at the plugin's first frame on the
//     launch screen: the plugin is built without the Addressables interop assemblies), at most one load of ours in flight (an atlas, a laser
//     or an explosion), started only when MayLoad and HudKit.LoadsAllowed() allow it, polled at the 10 Hz tick; once complete, the client's
//     own call takes it into its ResDic (the operation is complete then: Addressables hands back the cached result, nothing is read or
//     decompressed) and our handle is released, so the client owns and releases it as before.
//   - Atlas frames: READS_PER_TICK a tick through IconHelper.LoadSequenceFrameIconSprite (a held atlas: a dictionary read), the hold checked
//     right before each batch (an atlas released in between would make the next read a synchronous load).
//   - Lasers: a sprite the client holds is read straight from its ResDic (AddressablesInfo.Handle.Result: no Addressables call).
//   - Explosions: the client's asynchronous prefab loader (ResourcesComponentSystem.LoadAsyncGameObject with a callback) and at most one copy
//     (Instantiate) a tick while the client is idle; until then the drawn flash stands in for the explosion.
//   - Every main-thread step of a load is timed: one line per load (its start, how long until ready, the hand-over, the frame reads, the
//     copy) and a warning for any step over SLOW_STEP_MS (the freeze catcher tags "background life: atlas / laser / explosion" lines).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using DarkOrbit;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using V2 = System.Numerics.Vector2;

namespace OpenOrbit;

public class BgAmbience : MonoBehaviour
{
    public BgAmbience(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal static bool Paused;                 // FpsProbe "noamb", LiveCheck "bg": everything hidden, nothing runs

    // ------------------------------------------------------------------ layers
    const int FAR = 0, MID = 1, NEAR = 2, LAYERS = 3;
    static readonly string[] LAYER_NAMES = { "far", "mid", "near" };
    static readonly float[] DEPTH_P = { 6.5f, 5f, 3.8f };            // parallax factor: 1/p of the camera's motion at the normal zoom
    static readonly int[] ORDER = { 100, 110, 120 };                  // sorting orders on Background (bolts +1, explosions +2); a client
                                                                      // without that layer: Default -31900.. (behind everything there)
    static readonly Color[] TINT = { Col(0.55f, 0.6f, 0.7f, 0.9f), Col(0.72f, 0.76f, 0.84f, 1f), Col(0.9f, 0.9f, 0.9f, 1f) };
    static readonly Color[] BOLT_TINT = { Col(0.72f, 0.74f, 0.8f, 0.85f), Col(0.82f, 0.84f, 0.88f, 0.9f), Col(0.9f, 0.9f, 0.9f, 0.95f) };
    static readonly Color[] BLAST_TINT = { Col(0.62f, 0.62f, 0.66f, 0.9f), Col(0.7f, 0.7f, 0.72f, 0.95f), Col(0.8f, 0.8f, 0.8f, 1f) };
    const float NORMAL_SIZE = 560f;              // the client's 2D orthographic size (MapViewComponentSystem.RefreshCamera)
    const float EDGE = 420f;                     // layer units beyond the view's edge that still count as on the screen (the largest sprites)
    const float STILL_PX = 0.4f;                 // a ship's transform is set again once it moved this many screen pixels
    const float PI = MathF.PI, TAU = 2f * MathF.PI, DEG = MathF.PI / 180f;

    // ------------------------------------------------------------------ the reference client's MapAmbienceConfig numbers (the specification), Normal density
    const int DRIFTERS = 6;
    const float DRIFT_SPEED0 = 10f, DRIFT_SPEED1 = 24f, DRIFT_SCALE0 = 1f, DRIFT_SCALE1 = 1.25f, DRIFT_SHARE = 0.7f, DRIFT_MARGIN = 0.35f,
        DRIFT_TURN = 50f;
    const float FLY_GAP0 = 8f, FLY_GAP1 = 18f, FLY_SPEED0 = 900f, FLY_SPEED1 = 1500f, FLY_SPACING = 260f, FLY_LANE = 0.6f, FLY_MARGIN = 0.25f,
        FLY_SCALE0 = 1f, FLY_SCALE1 = 1.15f;
    const int FLY_GROUP0 = 1, FLY_GROUP1 = 3, FLY_MAX = 6;
    const float BURST_GAP0 = 30f, BURST_GAP1 = 60f, BURST_DELAY0 = 0.12f, BURST_DELAY1 = 0.45f, BURST_SPREAD = 180f, BURST_SHARE = 0.8f,
        BURST_SCALE0 = 1f, BURST_SCALE1 = 1.5f, KILL_SCALE = 0.85f;
    const int BURST_CHAIN0 = 1, BURST_CHAIN1 = 3;
    const int SQUAD0 = 3, SQUAD1 = 6, RAIDERS = 16;
    const float ENGAGE0 = 18f, ENGAGE1 = 32f, SKIRMISH0 = 22f, SKIRMISH1 = 36f, BATTLE_GAP0 = 20f, BATTLE_GAP1 = 40f, SKIRMISH_CHANCE = 0.5f;
    // raiders orbit at the reference client's pace; they come in at twice its speed 360 (ours: the fight reaches the screen in ~10 s, not ~20) and leave at 1.5x
    const float ENTER_SPEED = 720f, LEAVE_SPEED = 540f, TURN = 160f, ORBIT0 = 380f, ORBIT1 = 620f, ORBIT_W = 16f, RAID_MARGIN = 0.2f;
    const float GUN0 = 0.8f, GUN1 = 1.6f, GUN_IDLE = 0.5f, RANGE = 1300f, BOLT0 = 0.3f, BOLT1 = 0.45f, KILL_ALIEN = 0.07f, KILL_PILOT = 0.035f,
        NEWCOMER0 = 3f, NEWCOMER1 = 8f;
    // ours: the reference client's drifting aliens never die; here they may (7% a salvo), but only after ALIEN_GRACE s under fire, else a squad of 3..6
    // killed its alien within ~3 s of arriving (simulated) and the assault was over before it was seen
    const float ALIEN_GRACE = 10f;
    const int SHIP_CAP = 40, BOLT_CAP = 48, BLAST_CAP = 4;
    const int CROWD_HALF = 60, CROWD_STOP = 150;
    const float SLOW_FRAME = 0.025f, ATLAS_GAP = 3f, LOOP_FPS = 24f;
    // crash guards (2026-12-13): a map's (or a login's) first MAP_QUIET s nothing of the client is touched; then the background life waits
    // while the client's own asynchronous loads run, LOADS_WAIT s into the map at most; our own new loads only from MAP_QUIET + LOAD_DELAY s
    // into the map and only while the client loads nothing (no time limit there: meanwhile only what the client holds is shown)
    const float MAP_QUIET = 4f, LOADS_WAIT = 20f, LOAD_DELAY = 4f;
    const string LOADING = "the map is loading";
    // freeze fix (2026-12-13): an atlas's frames read this many a tick (a read of a held atlas ~5-20 us); a main-thread step of a load over
    // SLOW_STEP_MS is logged at once; an asynchronous load of ours not done after LOAD_TIMEOUT s is given up (the one-load slot is freed)
    const int READS_PER_TICK = 8;
    const float SLOW_STEP_MS = 2f, LOAD_TIMEOUT = 60f;

    // ------------------------------------------------------------------ who flies
    sealed class Roster
    {
        public string[] drift, fly;
    }

    // map id -> drifting kinds | all alien kinds for flybys: the reference client's rosters (DarkOrbit npc ids) as this client's 2D atlas keys (ship<type>;
    // every key is in the client's ShipsNew list). 4-5: UberLordakium has no 2D atlas here, Boss Lordakium drifts instead. 5-4 is ours (the reference client
    // has none): its own spawn list (npc.json 330..334). Black Light (306..308): its aliens exist only as 3D models, learned kinds only.
    static readonly Dictionary<int, Roster> ROSTERS = Rosters();

    static Dictionary<int, Roster> Rosters()
    {
        var d = new Dictionary<int, Roster>();
        void Add(int[] maps, string[] drift, string[] fly)
        {
            var r = new Roster { drift = drift, fly = fly };
            foreach (int m in maps)
                d[m] = r;
        }
        Add(new[] { 1, 5, 9 }, new[] { "ship23", "ship84" }, new[] { "ship23", "ship84" });
        Add(new[] { 2, 6, 10 }, new[] { "ship24", "ship23" }, new[] { "ship24", "ship23", "ship71", "ship84" });
        Add(new[] { 3, 7, 11 }, new[] { "ship26", "ship72" }, new[] { "ship26", "ship72", "ship31", "ship25", "ship73", "ship75", "ship71" });
        Add(new[] { 4, 8, 12 }, new[] { "ship46", "ship74" }, new[] { "ship46", "ship74", "ship25", "ship73", "ship24", "ship75", "ship71" });
        Add(new[] { 17, 21, 25 }, new[] { "ship28", "ship77" }, new[] { "ship28", "ship77", "ship27", "ship76", "ship24", "ship71" });
        Add(new[] { 18, 22, 26 }, new[] { "ship80", "ship35" }, new[] { "ship35", "ship79", "ship29", "ship78" });
        Add(new[] { 19, 23, 27 }, new[] { "ship79", "ship_kristallin_pink" }, new[] { "ship79", "ship_kristallin_pink", "ship78" });
        Add(new[] { 20, 24, 28 }, new[] { "ship34", "ship85" }, new[] { "ship34", "ship85" });
        Add(new[] { 29, 42 }, new[] { "ship28", "ship45" }, new[] { "ship45", "ship46", "ship26", "ship42", "ship31", "ship25", "ship23" });
        Add(new[] { 91, 92, 93 }, new[] { "ship114", "ship113" }, new[] { "ship114", "ship113", "ship112", "ship111" });
        Add(new[] { 94 }, new[] { "npc_pike", "npc_barb" }, new[] { "npc_pike", "npc_barb", "npc_stinger", "npc_laternfish", "npc_spookfish" });
        return d;
    }

    // company traffic (the reference client's traffic list; every key is in this client): any company, then each company's own versions (1 MMO, 2 EIC, 3 VRU)
    static readonly string[] TRAFFIC = { "ship_goliath", "ship_vengeance", "ship_leonov", "ship_phoenix", "ship_solace", "ship_sentinel",
        "ship_spectrum", "ship_diminisher", "ship_venom", "ship_paladin" };
    static readonly string[][] TRAFFIC_OWN = { null, new[] { "ship_aegis-mmo", "ship_citadel-mmo", "ship_spearhead-mmo" },
        new[] { "ship_aegis-eic", "ship_citadel-eic", "ship_spearhead-eic" }, new[] { "ship_aegis-vru", "ship_citadel-vru", "ship_spearhead-vru" } };
    static readonly string[] COMPANY_LASER = { "laser3", "laser0", "laser1", "laser2" };     // the user's colours: MMO red, EIC blue, VRU green
    static readonly string[] COMPANY = { "alien", "MMO", "EIC", "VRU" };

    // the aliens' own shots (game.xml <ship laserClassID> -> <laserDefinitions>; an animated or particle shot -> laser3); null: never fires
    static readonly Dictionary<string, string> ALIEN_SHOT = new()
    {
        ["ship23"] = "laser0", ["ship84"] = "laser0", ["ship34"] = "laser0", ["ship85"] = "laser0",
        ["ship24"] = "laser1", ["ship71"] = "laser1", ["ship27"] = "laser1", ["ship76"] = "laser1",
        ["ship25"] = "lordakiumShot", ["ship75"] = "lordakiumShot",
        ["ship28"] = "laser5", ["ship77"] = "laser5", ["ship107"] = "laser5",
        ["ship26"] = "laser3", ["ship72"] = "laser3", ["ship29"] = "laser3", ["ship35"] = "laser3",
        ["ship42"] = "laser6", ["ship45"] = "laser6",
        ["ship46"] = "nettel", ["ship74"] = "nettel",
        ["ship78"] = "protegitShot", ["ship79"] = "protegitShot", ["ship_kristallin_pink"] = "protegitShot",
        ["ship31"] = null, ["ship73"] = null, ["ship80"] = null,
    };
    static readonly HashSet<string> LOOPS = new() { "ship78", "ship79", "ship29", "ship35", "ship42", "ship45", "ship_kristallin_pink" };
    // learned kinds: never these (event objects, not ships)
    static readonly string[] NOT_SHIPS = { "spaceball", "box", "beacon", "mine", "rocket", "turret", "portal", "station", "warhead", "asteroid",
        "meteor", "_3d", "reactor" };
    static readonly string[] BLAST_KINDS = { "explosion0_2D", "explosion1_2D", "explosion0_2D", "explosion4_2D" };

    // maps with background life: the normal and pirate maps (maps-config spacemapInfo), Black Light, and the Dark Age custom maps (MapLooks)
    // unless one sits on a gate's map; never gates, instances, arenas
    static readonly HashSet<int> GATES = new() { 51, 52, 53, 54, 55, 56, 57, 70, 71, 72, 73, 74, 75, 76, 77, 78, 203, 225, 226, 227, 230, 231, 232,
        233, 234, 235, 236, 300, 301, 302, 303, 304 };

    static bool Allowed(int map)
    {
        if (map <= 0 || GATES.Contains(map))
            return false;
        if (map <= 29 || map == 42 || (map >= 91 && map <= 94) || (map >= 306 && map <= 308))
            return true;
        return MapLooks.IsCustom(map);
    }

    static bool NoAliens(int map) => map >= 13 && map <= 16;          // 4-1..4-4: the user's rule (world.NO_ALIEN_MAPS)

    // ------------------------------------------------------------------ objects
    const int DRIFTER = 0, FLYBY = 1, RAIDER = 2;
    const int ENTER = 0, ENGAGE = 1, LEAVE = 2;
    const int DIR = 0, LOOP = 1, STATIC = 2;

    sealed class Ship
    {
        public GameObject go;
        public Transform t;
        public SpriteRenderer sr;
        public bool used, shown, dying;
        public int layer = -1, role, faction, state, mode, frame = -1, side;
        public string key, laser;
        public Sprite[] frames;
        public V2 pos, vel, setPos;              // setPos: where its transform was put last
        public float speed, heading, wantHeading, nextTurn, scale, loopT, lifeUntil;
        public Battle battle;
        public Ship target;
        public float orbitR, orbitRT, orbitW, orbitA, engageUntil, nextShot;
    }

    sealed class Bolt
    {
        public GameObject go;
        public Transform t;
        public SpriteRenderer sr;
        public bool used, kill, lit;
        public int layer = -1;
        public V2 from, to, off;
        public Ship target;
        public float t0, dur;
    }

    sealed class Blast
    {
        public GameObject go;
        public Transform t;
        public Animator anim;
        public SpriteRenderer flash;                   // the drawn fallback when the client's prefab did not load
        public GameObject prefab;                      // the client's prefab it was copied from (released with a map: the copy goes, 2026-12-13)
        public Renderer[] rends;
        public bool used;
        public bool standIn;                           // (2026-12-13) a drawn flash standing in while the prefab is loaded or copied (own pool)
        public int layer = -1;
        public float t0, until, size;
        public string kind;
    }

    sealed class Battle
    {
        public bool on, skirmish;
        public int layer;
        public V2 rally;
        public Ship anchor;                            // an assault's alien
        public readonly int[] faction = new int[2];
        public readonly string[] model = new string[2];
        public readonly int[] want = new int[2];
        public readonly float[] heading = new float[2];
        public float startedAt, endsAt, awaySince, engagedAt = -1f;

        public V2 Center() => skirmish || anchor == null ? rally : anchor.pos;
    }

    struct Later
    {
        public float at;
        public int what;                               // 0 explosion, 1 a newcomer for a battle side
        public int layer, side;
        public V2 pos;
        public float size;
        public Battle battle;
    }

    static readonly List<Ship> ships = new(SHIP_CAP);
    static readonly List<Bolt> bolts = new(BOLT_CAP);
    static readonly List<Blast> blasts = new(BLAST_CAP);
    static readonly List<Later> later = new(24);
    static readonly Battle skirmishB = new() { skirmish = true, layer = MID }, assaultB = new() { skirmish = false, layer = FAR };

    // ------------------------------------------------------------------ state
    static GameObject root;
    static readonly Transform[] layerT = new Transform[LAYERS];
    static readonly float[] layerQ = { 1f / 6.5f, 0.2f, 1f / 3.8f };
    static readonly V2[] half = { new(6470f, 3640f), new(4980f, 2800f), new(3810f, 2140f) };    // the view's half size in layer space
    static readonly float[] still2 = { 16f, 16f, 16f };                // (layer units moved before a transform is set again)^2
    static readonly V2[] rootSet = new V2[LAYERS];
    static readonly float[] rootQ = new float[LAYERS];
    static V2 eye;                               // the camera's x, y: the view's centre in every layer's space
    static int curMap = int.MinValue, bgLayerId, objLayer, warned, crowd, drifters, flybys, raiders, softFails, said, screenH = 1080, places;
    static int placed, placedSeen, mainSeen;     // drawings of the world camera / of the map's background (Zoom), counted
    static bool built, running, ortho = true, fresh, ships_, battles_, fill, noSpawn, slow, placedRunning;
    static bool onHold;                          // running but held for a client load in a map's first LOADS_WAIT s (crash guards 2026-12-13)
    static bool settingShips = true, settingBattles = true;
    static float density = 1f, throttle = 1f, ema = 1f / 60f, tickAcc, nextState, nextThrottle, nextFind, nextLearn, nextLoad, nextDrift, lastNow;
    static float untilFly, untilBattle, untilBurst, camFar = 1000f, mapSince, aspect = 16f / 9f;
    static float placedZ = float.NaN, camZ;      // the layers' depth (world z) as last placed, the camera's (Report)
    // crash guards (2026-12-13): HudKit.Logins at the last NewMap (a new login starts the map over); counted for the Report: looks that found
    // the client loading during a map's build, own loads put off while it loaded, stops for a map's build, holds for a client load after the
    // life began on a map, own loads logged, released things forgotten
    static int curLogins = int.MinValue, buildWaits, loadWaits, buildStops, holds, loadSaid, dropped;
    static IntPtr camPtr;
    static Transform camT, shipRoot;
    static Material spriteMat;
    static Sprite flashSprite;
    static ResourcesComponent rc;
    static string reason = "not started", lastError = "none";
    static readonly System.Random rng = new(Environment.TickCount);
    static readonly List<string> driftKeys = new(), flyKeys = new(), learned = new();
    static readonly Dictionary<string, Sprite[]> atlas = new();
    static readonly Dictionary<string, int> atlasMode = new();
    static readonly HashSet<string> bad = new(), noShot = new();
    static readonly Dictionary<string, Sprite> shots = new();
    static readonly Dictionary<string, GameObject> prefabs = new();
    static int started;
    // ---- the loads (freeze fix 2026-12-13): nothing synchronous; one load of ours in flight at a time (an atlas, a laser or a prefab)
    const int ATLAS = 0, LASER = 1;
    static readonly HashSet<string> missingShot = new();   // lasers the client's catalogue does not have: laser3's sprite instead (Shot)
    static string loadKey;                       // our asynchronous Addressables load in flight (an atlas or a laser), null = none
    static int loadKind;                         // ATLAS / LASER
    static object loadHandle;                    // its AsyncOperationHandle<T> (an interop object, reached by reflection)
    static float loadStarted, loadDoneAt = -1f, loadStartAge;   // Now() at its start, when it was seen done (-1: not yet), the map's age then
    static int loadStartMap;
    static bool loadOk;
    static double loadStartMs;                   // its start's main-thread time
    static string readKey;                       // the held atlas whose frames are read now (READS_PER_TICK a tick), null = none
    static Sprite[] readFrames;
    static int readNext, readTicks;
    static double readMs, readMax, readHandOverMs = -1;      // its reads' main-thread time, the longest tick, the hand-over (-1: held)
    static float readReady = -1f, readStartAge = -1f;            // for our own load: how long it took, the map's age at its start and
    static double readStartMs;                                   //   its start's main-thread time
    static int readStartMap;
    static string prefabLoading;                 // the explosion prefab asked from the client's LoadAsyncGameObject, null = none
    static bool prefabArrived, prefabInFlight;   // its callback came / the client's load counter counts it (ClientLoading leaves it out)
    static bool prefabHeld;                      // it answered inside the call (the client held it: no load)
    static GameObject prefabResult;
    static IntPtr prefabRc;                      // the ResourcesComponent whose counter it is in
    static float prefabStarted, prefabArrivedAt, prefabStartAge;
    static int prefabStartMap;
    static double prefabStartMs;
    static Il2CppSystem.Action<GameObject> prefabCb;   // our callback as the client's delegate (kept while its request is in flight)
    static int prefabReq;                        // the request the callback belongs to (a late answer to a given-up one is ignored)
    static int ticks, lastHeavy = -1;            // the 10 Hz ticks; the tick of the last heavy step (a load's start, a hand-over, a copy)
    // counted for the Report: atlases read (all, held by the client), own loads (atlases, lasers, prefabs), copies, stand-in flashes, the
    // main-thread steps (count, sum, longest and what it was, over SLOW_STEP_MS), log lines of loads
    static int atlasReads, heldReads, ownAtlases, ownLasers, ownPrefabs, copies, standIns, steps, slowSteps, slowSaid;
    static double stepMs, stepMax;
    static string stepMaxWhat = "-";
    // our asynchronous loads through Addressables (set up once, at the first Update): LoadAssetAsync<DicedSpriteAtlas / Sprite>(key), the
    // handles' IsDone / Status / Release, AddressablesInfo.Handle.Result (a held sprite), the types for AddressableResourceExists
    static bool asyncTried, asyncOk;
    static string asyncWhy = "not set up yet";
    static MethodInfo loadAtlasM, loadSpriteM, atlasReleaseM, spriteReleaseM;
    static PropertyInfo atlasDoneP, atlasStatusP, spriteDoneP, spriteStatusP, infoHandleP, handleResultP;
    static Il2CppSystem.Type atlasIl2T, spriteIl2T;
    static readonly string[] NAMES = Names(256);
    static readonly long T0 = Stopwatch.GetTimestamp();

    static string[] Names(int n)
    {
        var a = new string[n + 1];
        for (int i = 0; i <= n; i++)
            a[i] = i.ToString();
        return a;
    }

    // seconds since the plugin started, from the managed clock (Time.time costs an il2cpp_runtime_invoke and a boxed float)
    static float Now() => (float)((Stopwatch.GetTimestamp() - T0) / (double)Stopwatch.Frequency);

    static float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
    static int RI(int a, int b) => rng.Next(a, b + 1);
    static V2 Dir(float a) => new(MathF.Cos(a), MathF.Sin(a));

    // a Unity Vector3 without its constructor (the constructor is an il2cpp_runtime_invoke here)
    static Vector3 P3(float x, float y, float z)
    {
        var v = default(Vector3);
        v.x = x;
        v.y = y;
        v.z = z;
        return v;
    }

    // a Unity Color the same way (also safe in a static initializer, which may run at the plugin's load)
    static Color Col(float r, float g, float b, float a)
    {
        var c = default(Color);
        c.r = r;
        c.g = g;
        c.b = b;
        c.a = a;
        return c;
    }

    static float Wrap(float a) => a - MathF.Floor((a + PI) / TAU) * TAU;       // to -pi..pi

    static float TurnTo(float cur, float want, float max)
    {
        float d = Wrap(want - cur);
        return MathF.Abs(d) <= max ? cur + d : cur + MathF.Sign(d) * max;
    }

    // ------------------------------------------------------------------ the per-frame part
    void Update()
    {
        try
        {
            if (!asyncTried)
                SetUpAsync();                            // (freeze fix 2026-12-13) once, at the plugin's first frame (the launch screen)
            float now = Now(), raw = now - lastNow;
            lastNow = now;
            if (raw > 0f)
                ema += (MathF.Min(raw, 0.1f) - ema) * 0.05f;
            // a map or login change is acted on in the same frame, not up to 0.2 s later (crash guards 2026-12-13): no tick of the last map's
            // life (atlas loads, the map's units) runs into the new map's build
            if (now >= nextState || now < nextState - 5f || MapLooks.CurrentMap != curMap || HudKit.Logins != curLogins)
            {
                nextState = now + 0.2f;
                State(now);
            }
            if (!running || onHold || !placedRunning)
                return;                                  // not before the first placing of the layers (the view is known then); held: a load
            float dt = MathF.Min(MathF.Max(raw, 0f), 0.1f);
            tickAcc += dt;
            if (tickAcc >= 0.1f)
            {
                Tick(now, tickAcc);
                tickAcc = 0f;
            }
            Move(now, dt);
        }
        catch (Exception e)
        {
            Warn("frame", e);
        }
    }

    // every drawing of the world camera (Zoom.PreCull, after the map's background and MapLooks' backdrop): the layer roots for this view
    internal static void Place(Camera c, float f)
    {
        try
        {
            placed++;
            if (onHold || (!running && Now() - mapSince < MAP_QUIET))
                return;                                  // (crash guards 2026-12-13) a map being built (or the life held for a client load):
                                                         // the camera is looked at again afterwards
            bool look = (places++ % 30) == 0 || c.Pointer != camPtr || (object)camT == null;
            if (!running && !look)
                return;                                  // off: only whether the camera is 2D, now and then
            if (look)
            {
                if (c.Pointer != camPtr || (object)camT == null)
                {
                    camT = c.transform;
                    camPtr = c.Pointer;
                }
                // the far plane is read again at every look, not only for a new camera (fix 2026-12-13: nothing was drawn). The client keeps one
                // Main Camera for the session: it starts with the scene's 3D far plane 80000 (level0) and MapViewComponentSystem.RefreshCamera
                // sets 1000 in 2D (80000 in 3D); read once on the launch screen, the layers stood at 0.9 x 80000, far behind the 2D far plane
                camFar = c.farClipPlane;
                ortho = c.orthographic;
                aspect = c.aspect;
                screenH = Math.Max(1, Screen.height);
            }
            if (!running || !ortho)
                return;
            Vector3 cp = camT.position;
            float h = c.orthographicSize * f;
            if (!(h > 0f) || !(aspect > 0f))
                return;
            eye = new V2(cp.x, cp.y);
            float z = cp.z + camFar * 0.9f;              // far behind: anything solid in front of it hides it, as with the map pictures
            bool zMoved = z != placedZ;                  // a new far plane (or camera depth): the layers go to the new depth at once
            placedZ = z;
            camZ = cp.z;
            for (int i = 0; i < LAYERS; i++)
            {
                float q = h / (h + (DEPTH_P[i] - 1f) * NORMAL_SIZE);
                layerQ[i] = q;
                half[i] = new V2(h * aspect / q, h / q);
                float perPixel = 2f * h / screenH / q;   // layer units per screen pixel
                still2[i] = STILL_PX * STILL_PX * perPixel * perPixel;
                var t = layerT[i];
                var at = new V2(cp.x * (1f - q), cp.y * (1f - q));
                if (at != rootSet[i] || zMoved || !placedRunning)
                {
                    t.localPosition = P3(at.X, at.Y, z);
                    rootSet[i] = at;
                }
                if (q != rootQ[i] || !placedRunning)
                {
                    t.localScale = P3(q, q, 1f);
                    rootQ[i] = q;
                }
            }
            placedRunning = true;
        }
        catch (Exception e)
        {
            camPtr = IntPtr.Zero;
            camT = null;
            Warn("place", e);
        }
    }

    // ------------------------------------------------------------------ on / off (5 times a second)
    static void State(float now)
    {
        settingShips = PanelSettings.Flag("bg_ships", true);
        settingBattles = PanelSettings.Flag("bg_battles", true);
        int lv = PanelSettings.Level("bg_density", 1);
        density = lv <= 0 ? 0.5f : lv >= 2 ? 1.5f : 1f;
        int map = MapLooks.CurrentMap;
        if (map != curMap || HudKit.Logins != curLogins)
            NewMap(map, now);                            // a new login (a reconnect) builds the map anew too (crash guards 2026-12-13)
        bool drawing = placed != placedSeen, background = Zoom.MainSeen != mainSeen || MapLooks.BackdropShown;
        placedSeen = placed;
        mainSeen = Zoom.MainSeen;
        string why = null;
        bool soft = false;                               // a passing state (a jump, a loading picture): off only when seen twice in a row
        if (Paused)
            why = "paused";
        else if (!settingShips && !settingBattles)
            why = "bg_ships and bg_battles off";
        else if (!Allowed(map))
            why = "no background life on this map (gate, instance or not a normal map)";
        else if (Building(now))
            why = LOADING;                               // (crash guards 2026-12-13) off at once, also when it ran on the last map; before
                                                         // the looks below: the hero is not looked for while the map is built
        else if (!drawing)
            (why, soft) = ("the world camera does not draw", true);
        else if (!ortho)
            (why, soft) = ("3D mode (perspective camera)", true);
        else if (!background)
            (why, soft) = ("the map's background is not drawn", true);
        else if (!HeroThere())
            (why, soft) = ("no hero", true);
        if (why != null)
        {
            if (soft && running && ++softFails < 2)
                return;
            if (why == LOADING && running && now - mapSince >= MAP_QUIET)
            {
                // (crash guards 2026-12-13) the life began on this map and the client loads again within LOADS_WAIT s: held, not cleared
                // (nothing runs or is drawn, only the client's load counter is looked at; the ships come back where they were, no popping)
                if (!onHold)
                {
                    onHold = true;
                    holds++;
                    Show(false);
                }
                reason = LOADING + " (held)";
                return;
            }
            reason = why;
            if (running)
            {
                if (why == LOADING)
                    buildStops++;
                Stop();
            }
            return;
        }
        softFails = 0;
        if (!Ready())
        {
            reason = "objects not made: " + lastError;
            return;
        }
        reason = "running";
        if (onHold)
        {
            onHold = false;                              // the client is idle again: the held life goes on
            DropReleased();
            Show(true);
            placedRunning = false;                       // its layers placed again before it moves
        }
        if (!running)
            Begin();
        if (ships_ && !settingShips)
            ClearShips();
        else if (!ships_ && settingShips)
            ShipsBack();
        if (battles_ && !settingBattles)
            ClearBattles();
        else if (!battles_ && settingBattles)
            BattlesBack();
        ships_ = settingShips;
        battles_ = settingBattles;
    }

    static bool HeroThere()
    {
        try
        {
            var zone = Game.ZoneScene;
            return zone != null && UnitHelper.GetMyUnitFromZoneScene(zone) != null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    static void NewMap(int map, float now)
    {
        ClearAll();
        curMap = map;
        curLogins = HudKit.Logins;
        fresh = true;
        driftKeys.Clear();
        flyKeys.Clear();
        learned.Clear();
        // (crash guards 2026-12-13) nothing of the last map is touched again: the client's wrappers (ResourcesComponent, ShipRoot, the
        // camera's transform) are found again after the quiet seconds (Res, Throttle, Place); released atlases, lasers and prefabs are
        // forgotten when the life starts again (Begin: by then the client has released what it releases with the last map)
        rc = null;
        shipRoot = null;
        nextFind = 0f;
        camT = null;
        camPtr = IntPtr.Zero;
        if (!NoAliens(map) && ROSTERS.TryGetValue(map, out var r))
        {
            driftKeys.AddRange(r.drift);
            flyKeys.AddRange(r.fly);
        }
        flyKeys.AddRange(TRAFFIC);
        for (int f = 1; f <= 3; f++)
            flyKeys.AddRange(TRAFFIC_OWN[f]);
        untilFly = R(FLY_GAP0, FLY_GAP1);                // The reference client: the first flyby 8..18 s after the map
        untilBattle = R(10f, 20f);
        untilBurst = R(BURST_GAP0, BURST_GAP1) * 0.5f;
        nextLearn = now + MAP_QUIET + 2f;                // the map's own units: not while it is built
        mapSince = now;
        fill = true;
    }

    // ------------------------------------------------------------------ the client's map build (crash guards 2026-12-13)
    // The client builds a map in its first seconds (units, the map's pictures, its own Addressables loads). The background life is off
    // while it does: the first MAP_QUIET s of a map (or a login) nothing of the client is called, then the life waits while the client's
    // own asynchronous loads run (looked at for LOADS_WAIT s at most: a counter that would never go back to 0 does not keep it off).
    static bool Building(float now)
    {
        float age = now - mapSince;
        if (age < MAP_QUIET)
            return true;
        if (age < LOADS_WAIT && ClientLoading())
        {
            buildWaits++;
            return true;
        }
        return false;
    }

    // our own new loads and our Instantiate of the client's prefabs: from MAP_QUIET + LOAD_DELAY s into a map, only while the client loads
    // nothing itself (no time limit: meanwhile the life uses what the client holds). count: a put-off load is counted (Report), not a look of
    // Pick. (Freeze fix 2026-12-13: our loads are asynchronous now; what still runs the client's code on the main thread is gated here: the
    // start of a load, the hand-over of a complete one (the client's LoadSequenceFrameSpriteAtlas / LoadSprite: WaitForCompletion on a done
    // operation still runs ResourceManager.Update, the client's pending callbacks inside our Update) and a copy of a prefab.)
    static bool MayLoad(float now, bool count)
    {
        if (now - mapSince < MAP_QUIET + LOAD_DELAY)
            return false;
        if (ClientLoading())
        {
            if (count)
                loadWaits++;
            return false;
        }
        return true;
    }

    static bool CanLoad(float now, bool count) => now >= nextLoad && MayLoad(now, count);       // and one new atlas per ATLAS_GAP s

    // (freeze fix 2026-12-13) a load of ours may start (or be handed to the client) now: our MayLoad and the windows' HudKit.LoadsAllowed
    // (which also waits after the hero's return to space: a loading screen, a respawn)
    static bool LoadsOk(float now, bool count) => MayLoad(now, count) && HudKit.LoadsAllowed();

    // the client's own asynchronous loads in flight (ResourcesComponentSystem.IsProcessRunning reads the same counter); unknown = loading.
    // (freeze fix 2026-12-13) our explosion prefab asked from its LoadAsyncGameObject is counted there too until its callback: left out, so
    // that our own load neither holds the background life (Building) nor puts our next load off
    static bool ClientLoading()
    {
        try
        {
            var r = Res();
            if (r == null)
                return true;
            int n = r.ProcessingAddressablesAsyncLoaderCount;
            if (prefabInFlight && r.Pointer == prefabRc)
                n--;
            return n > 0;
        }
        catch (Exception)
        {
            return true;
        }
    }

    // what the client released (Unity's null: destroyed with its atlas, its bundle) is forgotten, never shown or copied again: atlases (the
    // ships showing one leave), laser sprites, explosion prefabs (a pooled copy of one is destroyed, a new one is made from a new load).
    // On every start (Begin) and once a second while running (Throttle); a few Unity alive checks, nothing of the client's code.
    static readonly List<string> dropTmp = new(8);

    static void DropReleased()
    {
        try
        {
            dropTmp.Clear();
            foreach (var kv in atlas)
                if (kv.Value.Length == 0 || kv.Value[0] == null)
                    dropTmp.Add(kv.Key);
            foreach (var k in dropTmp)
                Forget(k, atlas[k]);
            dropTmp.Clear();
            foreach (var kv in shots)
                if ((object)kv.Value != null && kv.Value == null)
                    dropTmp.Add(kv.Key);
            foreach (var k in dropTmp)
            {
                shots.Remove(k);
                dropped++;
            }
            dropTmp.Clear();
            foreach (var kv in prefabs)
                if ((object)kv.Value != null && kv.Value == null)
                    dropTmp.Add(kv.Key);
            foreach (var k in dropTmp)
            {
                prefabs.Remove(k);
                dropped++;
            }
            dropTmp.Clear();
            for (int i = blasts.Count - 1; i >= 0; i--)
            {
                var x = blasts[i];
                if (!x.used && Released(x))
                {
                    Retire(x);
                    blasts.RemoveAt(i);
                    dropped++;
                }
            }
        }
        catch (Exception e)
        {
            Warn("drop", e);
        }
    }

    // an atlas the client released: forgotten, and the ships showing it leave (its sprites are destroyed: they were invisible, and a
    // drifter never leaves by itself)
    static void Forget(string key, Sprite[] gone)
    {
        atlas.Remove(key);
        atlasMode.Remove(key);
        dropped++;
        foreach (var s in ships)
            if (s.used && s.frames == gone)
                Release(s);
    }

    // a pooled explosion copied from a prefab the client has released (its sprites and animation went with it)
    static bool Released(Blast x) => (object)x.prefab != null && x.prefab == null;

    static void Retire(Blast x)
    {
        try
        {
            if (x.go != null)
                UnityEngine.Object.Destroy(x.go);        // our own copy
        }
        catch (Exception) { }
    }

    static void Begin()
    {
        DropReleased();                                  // (crash guards 2026-12-13) the map is built: what went with the last one is forgotten
        root.SetActive(true);
        running = true;
        onHold = false;
        placedRunning = false;
        softFails = 0;
        started++;
        if (!fresh)
        {
            ShipsBack();                                 // switched on again on the same map: back soon
            BattlesBack();
        }
        fresh = false;
        ships_ = settingShips;
        battles_ = settingBattles;
        fill = true;
        tickAcc = 0.1f;
        if (said++ < 40 || said % 25 == 0)
            Log?.LogInfo($"background life: on, map {curMap} (drifting {string.Join(",", driftKeys)}; {flyKeys.Count} flyby kinds), ships {settingShips}, battles {settingBattles}, density x{density:0.0}");
    }

    static void Stop()
    {
        ClearAll();
        running = false;
        onHold = false;
        placedRunning = false;
        Show(false);
        if (said++ < 40 || said % 25 == 0)
            Log?.LogInfo("background life: off (" + reason + ")");
    }

    static void Show(bool on)
    {
        try
        {
            if (root != null)
                root.SetActive(on);
        }
        catch (Exception) { }
    }

    static void ShipsBack()
    {
        fill = true;
        untilFly = R(2f, 5f);
    }

    static void BattlesBack()
    {
        untilBattle = R(3f, 6f);
        untilBurst = R(10f, 20f);
    }

    // ------------------------------------------------------------------ objects made once (the root survives scene loads)
    static bool Ready()
    {
        if (built && root != null)
            return true;
        if (built)
            Log?.LogWarning("background life: its objects were destroyed, made again");
        built = false;
        ships.Clear();
        bolts.Clear();
        blasts.Clear();
        later.Clear();
        prefabs.Clear();
        skirmishB.on = assaultB.on = false;
        drifters = flybys = raiders = 0;
        try
        {
            bgLayerId = SortingLayer.NameToID("Background");
            if (bgLayerId == 0 && ORDER[0] > 0)
                for (int i = 0; i < LAYERS; i++)
                    ORDER[i] -= 32000;                   // no such layer (0 = Default): never in front of the ships
            objLayer = ObjectLayer();
            root = new GameObject("openorbit_bg");
            root.layer = objLayer;
            UnityEngine.Object.DontDestroyOnLoad(root);
            for (int i = 0; i < LAYERS; i++)
            {
                var go = new GameObject("openorbit_bg_" + LAYER_NAMES[i]);
                go.layer = objLayer;
                go.transform.SetParent(root.transform, false);
                layerT[i] = go.transform;
            }
            root.SetActive(false);
            spriteMat = Unlit();
            built = true;
            Log?.LogInfo($"background life: objects made (sorting layer Background id {bgLayerId}, object layer {objLayer}, shader {(spriteMat != null && spriteMat.shader != null ? spriteMat.shader.name : "the sprite default")})");
            return true;
        }
        catch (Exception e)
        {
            Warn("objects", e);
            return false;
        }
    }

    // an object layer the world camera draws: Default when it does (the map pictures' renderers are there), else the hero's
    static int ObjectLayer()
    {
        try
        {
            var cam = Camera.main;
            int mask = cam != null ? cam.cullingMask : -1;
            if ((mask & 1) != 0)
                return 0;
            var zone = Game.ZoneScene;
            var go = zone != null ? UnitHelper.GetMyUnitFromZoneScene(zone)?.GameObject : null;
            if (go != null && (mask & (1 << go.layer)) != 0)
                return go.layer;
            for (int i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0)
                    return i;
        }
        catch (Exception) { }
        return 0;
    }

    // the client's ships use Sprites-Default (unlit); a new SpriteRenderer would get the scene's lit default (ReactorVisual 2026-11-23)
    static Material Unlit()
    {
        foreach (var name in new[] { "Sprites/Default", "Universal Render Pipeline/2D/Sprite-Unlit-Default", "Unlit/Transparent" })
        {
            var sh = Shader.Find(name);
            if (sh == null)
                continue;
            var m = new Material(sh) { name = "openorbit_bg_sprites" };
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }
        return null;
    }

    static ResourcesComponent Res()
    {
        if (rc != null)
            return rc;
        try
        {
            var scene = Game.Scene;
            rc = scene != null ? scene.GetComponent<ResourcesComponent>() : null;
        }
        catch (Exception e)
        {
            Warn("resources", e);
        }
        return rc;
    }

    // ------------------------------------------------------------------ pictures
    // a kind's frames ("1".."n" of its atlas); null when not ready. (Freeze fix 2026-12-13: nothing is loaded or read here any more, the
    // kind is only asked for (Want): a held atlas is read READS_PER_TICK frames a tick, one the client does not hold is loaded asynchronously
    // by us when mayLoad and our loads are allowed, at most one new atlas every ATLAS_GAP s; the caller tries again later, as it did when a
    // load was put off.)
    static Sprite[] Frames(string key, bool mayLoad, float now)
    {
        if (key == null || bad.Contains(key))
            return null;
        if (atlas.TryGetValue(key, out var have))
        {
            if (have[0] != null)                         // the client may have released the atlas: then it is loaded again
                return have;
            Forget(key, have);                           // (2026-12-13: and the ships showing it leave)
        }
        Want(key, mayLoad, now);
        return null;
    }

    // (freeze fix 2026-12-13) a kind not ready yet: its frames are read when the client holds its atlas (one atlas at a time), else our
    // asynchronous load of it starts (only with mayLoad, on a built map with the client idle, one load of ours in flight, one new atlas per
    // ATLAS_GAP s, one heavy step a tick)
    static void Want(string key, bool mayLoad, float now)
    {
        if (key == readKey || key == loadKey)
            return;                                      // under way
        if (ClientHolds(key))
        {
            if (readKey == null)
                StartRead(key);
            return;
        }
        if (!mayLoad || !asyncOk || loadKey != null || prefabLoading != null || lastHeavy == ticks || !CanLoad(now, true) || !HudKit.LoadsAllowed())
            return;
        StartLoad(key, ATLAS, now);
    }

    // whether Want would take the kind now (Pick: a kind that cannot start now is not picked while a ready one is there)
    static bool Startable(string key, float now)
    {
        if (key == readKey || key == loadKey)
            return false;
        if (ClientHolds(key))
            return readKey == null;
        return asyncOk && loadKey == null && prefabLoading == null && lastHeavy != ticks && CanLoad(now, false) && HudKit.LoadsAllowed();
    }

    static void StartRead(string key)
    {
        readKey = key;
        readFrames = null;
        readNext = readTicks = 0;
        readMs = readMax = 0;
        readHandOverMs = -1;
        readReady = readStartAge = -1f;
        readStartMs = 0;
    }

    // up to READS_PER_TICK frames of the atlas being read (the 10 Hz tick); its hold is checked right before every batch: an atlas the client
    // released in between is not read (the read would be a synchronous load), it is asked again the next time it is wanted
    static void ReadStep(float now)
    {
        if (readKey == null)
            return;
        string key = readKey;
        long t = Stopwatch.GetTimestamp();
        int from = readNext;
        try
        {
            if (!ClientHolds(key))
            {
                readKey = null;
                readFrames = null;
                return;
            }
            if (readFrames == null)
            {
                int n = IconHelper.GetSequenceFrameSpriteCount(key);       // held: a dictionary read (the atlas's sprite count)
                if (n <= 0 || n > 256)
                {
                    bad.Add(key);
                    readKey = null;
                    Log?.LogInfo($"background life: {key} has no frames ({n}), not used");
                    return;
                }
                readFrames = new Sprite[n];
                readNext = 0;
            }
            int end = Math.Min(readFrames.Length, readNext + READS_PER_TICK);
            for (; readNext < end; readNext++)
                readFrames[readNext] = IconHelper.LoadSequenceFrameIconSprite(key, NAMES[readNext + 1]);
        }
        catch (Exception e)
        {
            bad.Add(key);
            readKey = null;
            readFrames = null;
            Warn("atlas " + key, e);
            return;
        }
        finally
        {
            double ms = Ms(t);
            readMs += ms;
            readMax = Math.Max(readMax, ms);
            readTicks++;
            Step(FormattableString.Invariant($"atlas {key}: frames {from + 1}..{readNext}"), ms);
        }
        if (readFrames != null && readNext >= readFrames.Length)
            FinishRead(now);
    }

    // all frames read: missing ones take their neighbour's (as before), the atlas is ready; one line per atlas (its main-thread times)
    static void FinishRead(float now)
    {
        string key = readKey;
        var a = readFrames;
        readKey = null;
        readFrames = null;
        int n = a.Length;
        Sprite last = null;
        for (int i = 0; i < n; i++)
        {
            var s = a[i] ?? last;
            a[i] = s;
            last = s;
        }
        if (last == null)
        {
            bad.Add(key);
            return;
        }
        for (int i = 0; i < n && a[i] == null; i++)
            a[i] = last;
        atlas[key] = a;
        atlasMode[key] = n == 1 ? STATIC : LOOPS.Contains(key) || n > 40 ? LOOP : DIR;
        atlasReads++;
        bool ours = readHandOverMs >= 0;
        if (!ours)
            heldReads++;
        if (ours ? OwnSay() : heldSaid++ < 60 || heldSaid % 25 == 0)
        {
            string reads = FormattableString.Invariant($"{n} frames read in {readTicks} ticks ({readMs:0.00} ms, max {readMax:0.00} ms a tick)");
            Log?.LogInfo(ours
                ? FormattableString.Invariant($"background life: atlas {key} loaded by us (asynchronously, started on map {readStartMap} {readStartAge:0.0} s old: start {readStartMs:0.00} ms, ready after {readReady:0.00} s, taken over by the client {readHandOverMs:0.00} ms; {reads})")
                : FormattableString.Invariant($"background life: atlas {key} held by the client: {reads}, map {curMap} {now - mapSince:0.0} s"));
        }
    }

    // our asynchronous load of an atlas or a laser sprite: Addressables.LoadAssetAsync<T>(key) (by reflection), after the client's own check
    // that its catalogue has the key (an unknown key is not used: no load that would only log the client's error)
    static void StartLoad(string key, int kind, float now)
    {
        lastHeavy = ticks;
        if (kind == ATLAS)
            nextLoad = now + ATLAS_GAP;                  // one new atlas per ATLAS_GAP s, as before
        string what = (kind == ATLAS ? "atlas " : "laser ") + key;
        long t = Stopwatch.GetTimestamp();
        try
        {
            if (!ResourcesComponentSystem.AddressableResourceExists((Il2CppSystem.Object)key, kind == ATLAS ? atlasIl2T : spriteIl2T))
            {
                if (kind == ATLAS)
                {
                    bad.Add(key);
                    Log?.LogInfo($"background life: atlas {key} is not in the client's catalogue, not used");
                }
                else
                {
                    missingShot.Add(key);                // laser3's sprite instead (Shot), as when the client's load found nothing
                    Log?.LogInfo($"background life: laser {key} is not in the client's catalogue: laser3 instead");
                }
                return;
            }
            var h = (kind == ATLAS ? loadAtlasM : loadSpriteM).Invoke(null, new object[] { (Il2CppSystem.Object)key });
            if (h == null)
                throw new InvalidOperationException("no handle");
            loadHandle = h;
            loadKey = key;
            loadKind = kind;
            loadStarted = now;
            loadDoneAt = -1f;
            loadOk = false;
            loadStartMap = curMap;
            loadStartAge = now - mapSince;
            if (kind == ATLAS) ownAtlases++; else ownLasers++;
        }
        catch (Exception e)
        {
            // the reflection or the interop failed (an unknown key does not throw, its operation fails): not one kind's fault, so our loads
            // stop for the session (only what the client holds is shown) instead of every kind being marked bad in turn
            asyncOk = false;
            asyncWhy = what + ": " + e.GetType().Name + ": " + (e.InnerException ?? e).Message;
            Warn(what + " (asynchronous load)", e);
        }
        finally
        {
            loadStartMs = Ms(t);
            Step(what + ": asynchronous load started", loadStartMs);
        }
    }

    // our load in flight, at the 10 Hz tick: done? Then, when loads are allowed (a heavy step: one a tick), the client's own call takes the
    // result into its ResDic (the operation is complete: Addressables hands back the cached result, nothing is read; its WaitForCompletion
    // only runs ResourceManager.Update, which is why it waits for the client to be idle) and our handle is released; an atlas is read next
    static void PollLoad(float now)
    {
        if (loadKey == null)
            return;
        string key = loadKey, what = (loadKind == ATLAS ? "atlas " : "laser ") + key;
        int kind = loadKind;
        long t = Stopwatch.GetTimestamp();
        bool handOver = false;
        try
        {
            if (loadDoneAt < 0f)
            {
                if (!(bool)(kind == ATLAS ? atlasDoneP : spriteDoneP).GetValue(loadHandle))
                {
                    if (now - loadStarted > LOAD_TIMEOUT)
                        DropLoad(key, kind, FormattableString.Invariant($"{what}: not loaded after {LOAD_TIMEOUT:0} s, given up"));
                    return;
                }
                loadDoneAt = now;
                loadOk = Convert.ToInt32((kind == ATLAS ? atlasStatusP : spriteStatusP).GetValue(loadHandle)) == 1;    // Succeeded
            }
            if (!loadOk)
            {
                DropLoad(key, kind, what + ": the asynchronous load failed");
                return;
            }
            if (lastHeavy == ticks || (kind == ATLAS && readKey != null) || !LoadsOk(now, false))
                return;                                  // our handle keeps it loaded meanwhile
            lastHeavy = ticks;
            handOver = true;
            float ready = loadDoneAt - loadStarted;
            if (kind == ATLAS)
            {
                if (!ClientHolds(key))
                    IconHelper.GetSequenceFrameSpriteCount(key);       // the client's LoadSequenceFrameSpriteAtlas puts it into ResDic
                bool held = ClientHolds(key);
                Release(loadHandle, atlasReleaseM);
                ClearLoad();
                double ms = Ms(t);
                if (!held)
                {
                    bad.Add(key);
                    Log?.LogInfo(FormattableString.Invariant($"background life: atlas {key} loaded by us but not taken over by the client ({ms:0.00} ms), not used"));
                    return;
                }
                StartRead(key);
                readHandOverMs = ms;
                readReady = ready;
                readStartAge = loadStartAge;
                readStartMap = loadStartMap;
                readStartMs = loadStartMs;
            }
            else
            {
                var s = HeldSprite(key);                 // the client may hold it by now (its own load): read, no call
                if (s == null)
                {
                    var r = Res();
                    s = r != null ? ResourcesComponentSystem.LoadSprite(r, key) : null;      // the client's LoadSprite: into ResDic
                }
                Release(loadHandle, spriteReleaseM);
                ClearLoad();
                double ms = Ms(t);
                if (s == null)
                    missingShot.Add(key);                // as when its own load found nothing: laser3's sprite instead
                else
                    shots[key] = s;
                if (OwnSay())
                    Log?.LogInfo(FormattableString.Invariant($"background life: laser {key} loaded by us (asynchronously, started on map {loadStartMap} {loadStartAge:0.0} s old: start {loadStartMs:0.00} ms, ready after {ready:0.00} s, taken over by the client {ms:0.00} ms{(s == null ? "; not taken: laser3 instead" : "")})"));
            }
        }
        catch (Exception e)
        {
            Warn(what + " (asynchronous load)", e);
            DropLoad(key, kind, null);                   // whatever is left of it (its handle may be released already)
        }
        finally
        {
            if (handOver)
                Step(what + ": taken over by the client", Ms(t));
        }
    }

    // our load given up (failed, too slow, an error): its handle released if still ours, the slot freed; the kind is not asked again (an
    // atlas) or laser3 stands in (a laser); why: logged (null: already said)
    static void DropLoad(string key, int kind, string why)
    {
        if (loadKey == key && loadHandle != null)
        {
            try
            {
                Release(loadHandle, kind == ATLAS ? atlasReleaseM : spriteReleaseM);
            }
            catch (Exception) { }
            ClearLoad();
        }
        if (kind == ATLAS) bad.Add(key); else missingShot.Add(key);
        if (why != null && warned++ < 8)
            Log?.LogWarning("background life: " + why);
    }

    static void ClearLoad()
    {
        loadKey = null;
        loadHandle = null;
        loadDoneAt = -1f;
        loadOk = false;
    }

    static void Release(object handle, MethodInfo release)
    {
        if (handle != null && release != null)
            release.Invoke(handle, null);                // AsyncOperationHandle<T>.Release(): our reference count on the operation
    }

    // a main-thread step of a load, counted (Report); one over SLOW_STEP_MS is logged at once ("background life: atlas / laser / explosion
    // <key>: ...", the freeze catcher's tags)
    static void Step(string what, double ms)
    {
        steps++;
        stepMs += ms;
        if (ms > stepMax)
        {
            stepMax = ms;
            stepMaxWhat = what;
        }
        if (ms > SLOW_STEP_MS)
        {
            slowSteps++;
            if (slowSaid++ < 40)
                Log?.LogWarning(FormattableString.Invariant($"background life: {what} took {ms:0.00} ms on the main thread (over {SLOW_STEP_MS:0} ms)"));
        }
    }

    static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    // a line for a load of ours (the freeze check wants one per load: the first 200 of a session, then every 25th; each is bounded by the
    // one-load slot and ATLAS_GAP anyway); held atlases / lasers / prefabs have a cap of their own (heldSaid)
    static bool OwnSay() => loadSaid++ < 200 || loadSaid % 25 == 0;

    static int heldSaid;

    // (freeze fix 2026-12-13) our asynchronous loads, set up once at the plugin's first frame (the launch screen: the reflection and the
    // interop's IL2CPP-side setup of the generic method and handle types cost a few ms once, not in play). The plugin is built without the
    // Addressables interop assemblies: the types come from the client's own signatures (LoadSequenceFrameSpriteAtlas returns the
    // DicedSpriteAtlas type, LoadAssetsAsync takes Addressables' MergeMode). Unavailable: only what the client holds is shown.
    static void SetUpAsync()
    {
        asyncTried = true;
        long t = Stopwatch.GetTimestamp();
        const BindingFlags PS = BindingFlags.Public | BindingFlags.Static, PI = BindingFlags.Public | BindingFlags.Instance;
        try
        {
            // a held sprite read straight from ResDic: AddressablesInfo.Handle (AsyncOperationHandle).Result (needed with or without our loads)
            infoHandleP = typeof(AddressablesInfo).GetProperty("Handle", PI);
            handleResultP = infoHandleP?.PropertyType.GetProperty("Result", PI);
        }
        catch (Exception e)
        {
            infoHandleP = null;
            handleResultP = null;
            Warn("ResDic reads", e);
        }
        try
        {
            var rcs = typeof(ResourcesComponentSystem);
            Type atlasT = rcs.GetMethod("LoadSequenceFrameSpriteAtlas", PS)?.ReturnType, addrT = null;
            foreach (var m in rcs.GetMethods(PS))
            {
                if (m.Name != "LoadAssetsAsync")
                    continue;
                var ps = m.GetParameters();
                if (ps.Length > 1 && ps[1].ParameterType.DeclaringType != null)
                {
                    addrT = ps[1].ParameterType.DeclaringType;          // UnityEngine.AddressableAssets.Addressables
                    break;
                }
            }
            MethodInfo gen = null;
            if (addrT != null)
                foreach (var m in addrT.GetMethods(PS))
                {
                    if (m.Name != "LoadAssetAsync" || !m.IsGenericMethodDefinition)
                        continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(Il2CppSystem.Object))
                    {
                        gen = m;                         // LoadAssetAsync<TObject>(object key)
                        break;
                    }
                }
            if (atlasT == null || gen == null)
            {
                asyncWhy = atlasT == null ? "no DicedSpriteAtlas type" : "no Addressables.LoadAssetAsync<T>(object)";
                return;
            }
            var la = gen.MakeGenericMethod(atlasT);
            var ls = gen.MakeGenericMethod(typeof(Sprite));
            Type ha = la.ReturnType, hs = ls.ReturnType;
            atlasDoneP = ha.GetProperty("IsDone", PI);
            atlasStatusP = ha.GetProperty("Status", PI);
            atlasReleaseM = ha.GetMethod("Release", PI, null, Type.EmptyTypes, null);
            spriteDoneP = hs.GetProperty("IsDone", PI);
            spriteStatusP = hs.GetProperty("Status", PI);
            spriteReleaseM = hs.GetMethod("Release", PI, null, Type.EmptyTypes, null);
            if (atlasDoneP == null || atlasStatusP == null || atlasReleaseM == null || spriteDoneP == null || spriteStatusP == null || spriteReleaseM == null)
            {
                asyncWhy = "the handle's IsDone / Status / Release not found";
                return;
            }
            // the IL2CPP side now rather than at the first load in play: the generic method's MethodInfo (Il2Cpp MakeGenericMethod) and the
            // handle types (MakeGenericType, their method infos)
            foreach (var nt in addrT.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                if (nt.IsGenericTypeDefinition && nt.Name.StartsWith("MethodInfoStoreGeneric_LoadAssetAsync_", StringComparison.Ordinal)
                    && nt.Name.EndsWith("_Object_0`1", StringComparison.Ordinal))
                {
                    RuntimeHelpers.RunClassConstructor(nt.MakeGenericType(atlasT).TypeHandle);
                    RuntimeHelpers.RunClassConstructor(nt.MakeGenericType(typeof(Sprite)).TypeHandle);
                }
            RuntimeHelpers.RunClassConstructor(ha.TypeHandle);
            RuntimeHelpers.RunClassConstructor(hs.TypeHandle);
            atlasIl2T = Il2CppType.From(atlasT);
            spriteIl2T = Il2CppType.Of<Sprite>();
            loadAtlasM = la;
            loadSpriteM = ls;
            asyncOk = atlasIl2T != null && spriteIl2T != null;
            asyncWhy = asyncOk ? "ready" : "no IL2CPP type";
        }
        catch (Exception e)
        {
            asyncOk = false;
            asyncWhy = e.GetType().Name + ": " + e.Message;
        }
        finally
        {
            Log?.LogInfo(FormattableString.Invariant($"background life: our asynchronous loads {(asyncOk ? "ready (Addressables.LoadAssetAsync<DicedSpriteAtlas / Sprite>)" : "unavailable (" + asyncWhy + "): only what the client holds is shown")}, a held laser read from ResDic {(handleResultP != null ? "yes" : "no")} (set up in {Ms(t):0.0} ms)"));
        }
    }

    // the client already holds the atlas (ResourcesComponent.ResDic keys: path + "_" + EnumResourceType, DicedSpriteAtlas for these)
    static bool ClientHolds(string key)
    {
        try
        {
            var r = Res();
            var d = r != null ? r.ResDic : null;
            return d != null && d.ContainsKey(key + "_DicedSpriteAtlas");
        }
        catch (Exception)
        {
            return false;
        }
    }

    static bool IsReady(string k) => atlas.TryGetValue(k, out var a) && a[0] != null;

    // a random kind from the list: a ready one about two times in three (the spec's "prefer what is loaded"), otherwise one not loaded yet
    // when an atlas load is allowed now (variety grows over the first minutes, one atlas per ATLAS_GAP), else one the client already holds
    static string Pick(List<string> keys, float now)
    {
        int n = keys.Count;
        if (n == 0)
            return null;
        int s = rng.Next(n);
        string ready = null, other = null;
        for (int i = 0; i < n && (ready == null || other == null); i++)
        {
            string k = keys[(s + i) % n];
            if (bad.Contains(k))
                continue;
            if (IsReady(k))
                ready ??= k;
            else
                other ??= k;
        }
        if (other != null && (ready == null || rng.NextDouble() < 0.35) && Startable(other, now))
            return other;                                // (2026-12-13: no pick that may not load now; freeze fix 2026-12-13: nor one the
                                                         // reads or our one load in flight cannot take now: a ready one meanwhile)
        if (ready != null)
            return ready;
        for (int i = 0; i < n; i++)
        {
            string k = keys[(s + i) % n];
            if (!bad.Contains(k) && ClientHolds(k))
                return k;
        }
        return null;
    }

    static readonly List<string> pickTmp = new(16);

    static string PickTraffic(int company, float now)
    {
        pickTmp.Clear();
        pickTmp.AddRange(TRAFFIC);
        pickTmp.AddRange(TRAFFIC_OWN[company]);
        return Pick(pickTmp, now);
    }

    // a laser's sprite; null: not ready (no salvo now, asked again at the next). (Freeze fix 2026-12-13: never loaded synchronously: one the
    // client holds is read straight from its ResDic, one it does not hold is loaded asynchronously by us (one load of ours in flight, when
    // allowed); one its catalogue does not have takes laser3's sprite, as before when the client's load found nothing.)
    static Sprite Shot(string key)
    {
        if (key == null)
            return null;
        if (shots.TryGetValue(key, out var s) && (s != null || noShot.Contains(key)))
            return s;                                    // (a sprite the client released is Unity's null here: asked again below)
        float now = Now();
        if (missingShot.Contains(key))
        {
            if (key == "laser3")
                s = null;                                // laser3 itself missing: no shot for anything that falls back on it
            else
            {
                s = Shot("laser3");
                if (s == null && !noShot.Contains("laser3"))
                    return null;                         // laser3 not ready yet itself: this one is asked again too
            }
            shots[key] = s;
            if (s == null)
                noShot.Add(key);
            return s;
        }
        s = HeldSprite(key);
        if (s != null)
        {
            shots[key] = s;
            if (heldSaid++ < 60 || heldSaid % 25 == 0)
                Log?.LogInfo(FormattableString.Invariant($"background life: laser {key} held by the client (read from its ResDic), map {curMap} {now - mapSince:0.0} s"));
            return s;
        }
        if (asyncOk && loadKey == null && prefabLoading == null && lastHeavy != ticks && LoadsOk(now, true))
            StartLoad(key, LASER, now);                  // (crash guards 2026-12-13) not now and not remembered: asked again at the next salvo
        return null;
    }

    // (freeze fix 2026-12-13) a sprite the client holds (ResDic key + "_Sprite", EnumResourceType.Sprite = 2), straight from its entry:
    // AddressablesInfo.Handle.Result (no Addressables call; ResourcesComponentSystem.LoadSprite would run LoadAssetAsync + WaitForCompletion)
    static Sprite HeldSprite(string key)
    {
        if (infoHandleP == null || handleResultP == null)
            return null;
        try
        {
            var r = Res();
            var d = r != null ? r.ResDic : null;
            if (d == null || !d.TryGetValue(key + "_Sprite", out var info) || info == null)
                return null;
            long t = Stopwatch.GetTimestamp();
            var h = infoHandleP.GetValue(info);
            var o = h != null ? handleResultP.GetValue(h) as Il2CppSystem.Object : null;
            var s = o != null ? o.TryCast<Sprite>() : null;
            Step("laser " + key + ": read from the client's ResDic", Ms(t));
            return s;
        }
        catch (Exception e)
        {
            Warn("laser " + key + " (held)", e);
            if (++heldFails >= 3)
                infoHandleP = null;                      // not again (no exception every salvo): lasers come through our loads then
            return null;
        }
    }

    static int heldFails;

    static int CompanyOf(string key)
    {
        if (key.EndsWith("-mmo", StringComparison.Ordinal)) return 1;
        if (key.EndsWith("-eic", StringComparison.Ordinal)) return 2;
        if (key.EndsWith("-vru", StringComparison.Ordinal)) return 3;
        return Array.IndexOf(TRAFFIC, key) >= 0 ? RI(1, 3) : 0;
    }

    static string AlienShot(string key) => ALIEN_SHOT.TryGetValue(key, out var s) ? s : "laser0";

    // the client's direction frame (ShipComponentSystem.SetAngleSprite / UpdateShipSprite): angle = Repeat(-SignedAngle(Vector2.left, d),
    // 360) with d in world space (y up), 0 counts as 1, frame = ceil(angle / (360 / n)): frame 1 faces west, then clockwise
    internal static int DirFrame(float dx, float dy, int n)
    {
        if (n <= 1)
            return 1;
        float ang = 180f - MathF.Atan2(dy, dx) / DEG;
        ang -= MathF.Floor(ang / 360f) * 360f;
        if (ang <= 0f)
            ang = 1f;
        int f = (int)MathF.Ceiling(ang / (360f / n));
        return f < 1 ? 1 : f > n ? n : f;
    }

    // ------------------------------------------------------------------ the 10 Hz part
    static void Tick(float now, float dt)
    {
        ticks++;                                         // (freeze fix 2026-12-13) one heavy step of our loads a tick (lastHeavy)
        Throttle(now);
        PollLoad(now);                                   // (freeze fix 2026-12-13) our asynchronous load: done? handed to the client
        ReadStep(now);                                   //   the frames of a held atlas, READS_PER_TICK a tick
        PrefabStep(now);                                 //   an explosion prefab's answer
        float share = density * throttle;
        if (ships_)
        {
            Drifters(now, dt, share);
            Flybys(now, dt, share);
        }
        if (battles_)
        {
            Battles(now, dt, share);
            Bursts(now, dt, share);
        }
        Raiders(now, dt);
        Laters(now);
        Blasts(now);
        Faces();
        Learn(now);
    }

    static void Throttle(float now)
    {
        if (now < nextThrottle && now > nextThrottle - 5f)
            return;
        nextThrottle = now + 1f;
        DropReleased();                                  // (crash guards 2026-12-13) released during the map too (a kind no longer on it)
        try
        {
            if (shipRoot == null && now >= nextFind)
            {
                nextFind = now + 2f;
                var go = GameObject.Find("ShipRoot");
                shipRoot = go != null ? go.transform : null;
            }
            crowd = shipRoot != null ? shipRoot.childCount : 0;
        }
        catch (Exception)
        {
            shipRoot = null;
            crowd = 0;
        }
        slow = slow ? ema > SLOW_FRAME * 0.85f : ema > SLOW_FRAME;
        throttle = (crowd >= CROWD_HALF ? 0.5f : 1f) * (slow ? 0.5f : 1f);
        noSpawn = crowd >= CROWD_STOP;
    }

    // ---- drifting aliens (far layer)
    static void Drifters(float now, float dt, float share)
    {
        int want = driftKeys.Count == 0 && learned.Count == 0 ? 0 : (int)MathF.Round(DRIFTERS * share);
        if (drifters > want)
        {
            Ship worst = null;
            foreach (var s in ships)
                if (s.used && s.role == DRIFTER && s != assaultB.anchor && (worst == null || !s.shown))
                    worst = s;
            if (worst != null)
                Release(worst);
        }
        else if (drifters < want && !noSpawn && now >= nextDrift)
            nextDrift = now + (SpawnDrifter(now, fill) ? (fill ? 0f : 0.3f) : 1f);
        if (fill && drifters >= want)
            fill = false;
        var h = half[FAR];
        float hx = h.X * (1f + DRIFT_MARGIN), hy = h.Y * (1f + DRIFT_MARGIN);
        float turn = DRIFT_TURN * DEG * dt;
        foreach (var s in ships)
        {
            if (!s.used || s.role != DRIFTER)
                continue;
            if (now >= s.nextTurn)
            {
                s.nextTurn = now + R(3f, 8f);
                s.wantHeading = s.heading + R(-1f, 1f) * 60f * DEG;
            }
            s.heading = TurnTo(s.heading, s.wantHeading, turn);
            s.vel = Dir(s.heading) * s.speed;
            if (s == assaultB.anchor)
                continue;                                // the battle's centre: no jumps (the battle ends when it is far off)
            // out of the view and its margin: back in from the other side (flying through the map keeps them around)
            float dx = s.pos.X - eye.X, dy = s.pos.Y - eye.Y;
            if (dx < -hx) s.pos.X += 2f * hx;
            else if (dx > hx) s.pos.X -= 2f * hx;
            if (dy < -hy) s.pos.Y += 2f * hy;
            else if (dy > hy) s.pos.Y -= 2f * hy;
        }
    }

    static bool SpawnDrifter(float now, bool inside)
    {
        var keys = driftKeys.Count > 0 ? driftKeys : learned;
        if (learned.Count > 0 && driftKeys.Count > 0 && rng.NextDouble() < 0.34)
            keys = learned;                              // the map's real aliens now and then
        string key = keys.Count > 0 ? keys[drifters % keys.Count] : null;
        if (key == null || Frames(key, false, now) == null)
            key = Pick(keys, now);
        var fr = Frames(key, true, now);
        if (fr == null)
            return false;
        var s = Take();
        if (s == null)
            return false;
        var h = half[FAR];
        float hd = R(0f, TAU);
        V2 p = inside ? eye + new V2(R(-1f, 1f) * DRIFT_SHARE * h.X, R(-1f, 1f) * DRIFT_SHARE * h.Y)
            : Entry(FAR, hd, R(-0.7f, 0.7f), 0f, 200f, out _);      // a newcomer: just outside the edge (they are slow)
        Setup(s, FAR, DRIFTER, key, fr, 0, p, R(DRIFT_SCALE0, DRIFT_SCALE1), Dir(hd), now);
        s.heading = s.wantHeading = hd;
        s.speed = R(DRIFT_SPEED0, DRIFT_SPEED1);
        s.vel = Dir(hd) * s.speed;
        s.nextTurn = now + R(3f, 8f);
        s.laser = AlienShot(key);
        drifters++;
        return true;
    }

    // the point where a straight path in direction a through the lane (offset 'lane' of the view's half size across it) enters the view
    // and its margin (+ edge layer units); len = the path's length through it
    static V2 Entry(int layer, float a, float lane, float margin, float edge, out float len)
    {
        var h = half[layer];
        float hx = h.X * (1f + margin) + edge, hy = h.Y * (1f + margin) + edge;
        var d = Dir(a);
        var o = new V2(-d.Y, d.X) * (lane * MathF.Min(h.X, h.Y));      // the lane's point, from the view's centre
        float back = Exit(o, -d, hx, hy);
        len = back + Exit(o, d, hx, hy);
        return eye + o - d * back;
    }

    // how far from o (inside the box of half size hx, hy around the view's centre) along the unit direction u its edge is
    static float Exit(V2 o, V2 u, float hx, float hy)
    {
        float tx = MathF.Abs(u.X) > 1e-4f ? (hx - MathF.Sign(u.X) * o.X) / MathF.Abs(u.X) : float.MaxValue;
        float ty = MathF.Abs(u.Y) > 1e-4f ? (hy - MathF.Sign(u.Y) * o.Y) / MathF.Abs(u.Y) : float.MaxValue;
        return MathF.Max(0f, MathF.Min(tx, ty));
    }

    // ---- flybys (near layer)
    static void Flybys(float now, float dt, float share)
    {
        foreach (var s in ships)
            if (s.used && s.role == FLYBY && now >= s.lifeUntil)
                Release(s);
        if (noSpawn)
            return;
        untilFly -= dt * share;
        if (untilFly > 0f)
            return;
        untilFly = R(FLY_GAP0, FLY_GAP1);
        if (Flyby(now, share, false) != "ok")
            untilFly = MathF.Min(untilFly, 2f);          // no atlas ready yet or full: soon again
    }

    static string Flyby(float now, float share, bool forced)
    {
        int max = forced ? FLY_MAX : Math.Max(1, (int)MathF.Round(FLY_MAX * share));
        if (flybys >= max)
            return "full (" + flybys + ")";
        string key = Pick(flyKeys, now);
        var fr = Frames(key, true, now);
        if (fr == null)
            return "no atlas ready";
        int group = Math.Min(RI(FLY_GROUP0, FLY_GROUP1), max - flybys);
        float a = R(0f, TAU), speed = R(FLY_SPEED0, FLY_SPEED1), scale = R(FLY_SCALE0, FLY_SCALE1);
        var start = Entry(NEAR, a, R(-FLY_LANE, FLY_LANE), FLY_MARGIN, EDGE, out float len);
        var d = Dir(a);
        var across = new V2(-d.Y, d.X);
        int company = CompanyOf(key), made = 0;
        for (int k = 0; k < group; k++)
        {
            var s = Take();
            if (s == null)
                break;
            float back = k * FLY_SPACING * scale;
            var p = start - d * back + across * (R(-0.5f, 0.5f) * FLY_SPACING * scale);
            Setup(s, NEAR, FLYBY, key, fr, company, p, scale, d, now);
            s.heading = a;
            s.speed = speed;
            s.vel = d * speed;
            s.lifeUntil = now + (len + back) / speed + 0.5f;
            flybys++;
            made++;
        }
        return made > 0 ? "ok" : "no free ship";
    }

    // ---- battles: skirmishes (mid layer) and assaults on a drifting alien (far layer)
    static void Battles(float now, float dt, float share)
    {
        Step(skirmishB, now);
        Step(assaultB, now);
        if (noSpawn)
            return;
        untilBattle -= dt * share;
        if (untilBattle > 0f)
            return;
        untilBattle = R(BATTLE_GAP0, BATTLE_GAP1);
        bool canAssault = !assaultB.on && ships_ && AnyDrifter() != null;
        bool canSkirmish = !skirmishB.on;
        string r = canSkirmish && (!canAssault || rng.NextDouble() < SKIRMISH_CHANCE) ? Skirmish(now, share)
            : canAssault ? Assault(now, share) : "busy";
        if (r != "ok")
            untilBattle = MathF.Min(untilBattle, 4f);
    }

    static Ship AnyDrifter()
    {
        Ship pick = null;
        int seen = 0;
        foreach (var s in ships)
            if (s.used && s.role == DRIFTER && !s.dying && s.shown && rng.Next(++seen) == 0)
                pick = s;                                // a random one on the screen
        return pick;
    }

    static int Free() => SHIP_CAP - drifters - flybys - raiders;

    static string Skirmish(float now, float share)
    {
        var b = skirmishB;
        if (b.on)
            return "a skirmish is running";
        int c0 = RI(1, 3), c1 = RI(1, 2);
        if (c1 >= c0)
            c1++;
        string m0 = PickTraffic(c0, now);
        if (Frames(m0, true, now) == null)
            return "no atlas ready";
        string m1 = PickTraffic(c1, now);                // after the first one's load (one atlas load per 3 s)
        if (Frames(m1, true, now) == null)
            return "no atlas ready";
        int limit = Math.Max(4, (int)MathF.Round(RAIDERS * MathF.Min(share, 1.5f))) - raiders;
        int n0 = RI(SQUAD0, SQUAD1), n1 = RI(SQUAD0, SQUAD1);
        while (n0 + n1 > Math.Min(limit, Free()) && (n0 > 2 || n1 > 2))
        {
            if (n0 >= n1) n0--; else n1--;
        }
        if (n0 < 2 || n1 < 2 || n0 + n1 > Free())
            return "no room";
        var h = half[MID];
        b.on = true;
        b.rally = eye + new V2(R(-0.5f, 0.5f) * h.X, R(-0.45f, 0.45f) * h.Y);
        b.anchor = null;
        b.faction[0] = c0;
        b.faction[1] = c1;
        b.model[0] = m0;
        b.model[1] = m1;
        b.want[0] = n0;
        b.want[1] = n1;
        float a = R(0f, TAU);
        b.heading[0] = a;                                // each side comes in from the opposite direction
        b.heading[1] = a + PI;
        b.startedAt = now;
        b.awaySince = -1f;
        b.engagedAt = -1f;
        b.endsAt = now + MathF.Max(h.X, h.Y) * 1.4f / ENTER_SPEED + R(SKIRMISH0, SKIRMISH1);
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < b.want[side]; i++)
                Raider(b, side, i, now);
        Log?.LogInfo($"background life: skirmish {COMPANY[c0]} {m0} x{n0} against {COMPANY[c1]} {m1} x{n1}");
        return "ok";
    }

    static string Assault(float now, float share)
    {
        var b = assaultB;
        if (b.on)
            return "an assault is running";
        var target = AnyDrifter();
        if (target == null)
            return "no drifting alien on the screen";
        int c0 = RI(1, 3);
        string m0 = PickTraffic(c0, now);
        if (Frames(m0, true, now) == null)
            return "no atlas ready";
        int n0 = Math.Min(RI(SQUAD0, SQUAD1), Math.Min(Free(), Math.Max(3, (int)MathF.Round(RAIDERS * MathF.Min(share, 1.5f))) - raiders));
        if (n0 < 2)
            return "no room";
        b.on = true;
        b.layer = target.layer;
        b.anchor = target;
        b.rally = target.pos;
        b.faction[0] = c0;
        b.model[0] = m0;
        b.want[0] = n0;
        b.want[1] = 0;
        b.heading[0] = R(0f, TAU);
        b.startedAt = now;
        b.awaySince = -1f;
        b.engagedAt = -1f;
        var h = half[b.layer];
        b.endsAt = now + MathF.Max(h.X, h.Y) * 1.4f / ENTER_SPEED + R(ENGAGE0, ENGAGE1);
        for (int i = 0; i < n0; i++)
            Raider(b, 0, i, now);
        Log?.LogInfo($"background life: assault {COMPANY[c0]} {m0} x{n0} on {target.key}");
        return "ok";
    }

    // a raider of a battle side, coming in from that side's direction outside the view (a V behind its leader)
    static bool Raider(Battle b, int side, int index, float now)
    {
        var fr = Frames(b.model[side], false, now);
        if (fr == null)
            return false;
        var s = Take();
        if (s == null)
            return false;
        float a = b.heading[side];
        var d = Dir(a);
        var across = new V2(-d.Y, d.X);
        var c = b.Center();
        var h = half[b.layer];
        // from the battle's centre back along the direction until outside the view (and its margin)
        float t = Exit(c - eye, -d, h.X * (1f + RAID_MARGIN) + EDGE, h.Y * (1f + RAID_MARGIN) + EDGE);
        int rank = (index + 1) / 2;
        var p = c - d * (t + rank * 160f) + across * ((index % 2 == 0 ? 1f : -1f) * rank * 180f + R(-50f, 50f));
        Setup(s, b.layer, RAIDER, b.model[side], fr, b.faction[side], p, R(1f, 1.1f), d, now);
        s.battle = b;
        s.side = side;
        s.state = ENTER;
        s.heading = a;
        s.vel = d * ENTER_SPEED;
        s.orbitRT = R(ORBIT0, ORBIT1);
        s.nextShot = now + R(GUN0, GUN1);
        s.laser = COMPANY_LASER[b.faction[side]];
        raiders++;
        return true;
    }

    static void Step(Battle b, float now)
    {
        if (!b.on)
            return;
        int members = 0;
        foreach (var s in ships)
            if (s.used && s.role == RAIDER && s.battle == b)
                members++;
        if (members == 0 && now > b.startedAt + 1f)
        {
            End(b);
            return;
        }
        if (!b.skirmish && b.anchor != null && !b.anchor.used)
            b.anchor = null;                             // its alien is gone: the squad leaves (Raiders)
        // far off the screen for 4 s (the player flew away): over
        var c = b.Center() - eye;
        var h = half[b.layer];
        bool away = MathF.Abs(c.X) > h.X * 2.2f || MathF.Abs(c.Y) > h.Y * 2.2f;
        if (!away)
            b.awaySince = -1f;
        else if (b.awaySince < 0f)
            b.awaySince = now;
        else if (now - b.awaySince > 4f)
        {
            foreach (var s in ships)
                if (s.used && s.role == RAIDER && s.battle == b)
                    Release(s);
            End(b);
        }
    }

    static void End(Battle b)
    {
        b.on = false;
        b.anchor = null;
        for (int i = later.Count - 1; i >= 0; i--)
            if (later[i].battle == b)
                later.RemoveAt(i);
    }

    // the raiders' flight and guns, the assaulted alien's guns
    static void Raiders(float now, float dt)
    {
        float turn = TURN * DEG * dt;
        foreach (var s in ships)
        {
            if (!s.used)
                continue;
            if (s.role == DRIFTER)
            {
                if (s == assaultB.anchor && assaultB.on && s.laser != null && !s.dying)
                    Guns(s, now);
                else
                    s.target = null;
                continue;
            }
            if (s.role != RAIDER)
                continue;
            var b = s.battle;
            if (b == null)
            {
                Release(s);
                continue;
            }
            var c = b.Center();
            bool lost = !b.skirmish && b.anchor == null;
            if (s.state == ENTER)
            {
                var to = c - s.pos;
                float dist = to.Length();
                if (lost)
                    Leave(s, c);
                else if (dist < s.orbitRT + 80f)
                {
                    s.state = ENGAGE;
                    s.orbitA = MathF.Atan2(-to.Y, -to.X);
                    s.orbitR = dist;
                    s.orbitW = (rng.Next(2) == 0 ? -1f : 1f) * ORBIT_W * DEG;
                    s.engageUntil = MathF.Min(now + R(ENGAGE0, ENGAGE1), b.endsAt);
                    if (b.engagedAt < 0f)
                        b.engagedAt = now;
                }
                else
                {
                    s.heading = TurnTo(s.heading, MathF.Atan2(to.Y, to.X), turn);
                    s.vel = Dir(s.heading) * ENTER_SPEED;
                }
            }
            else if (s.state == ENGAGE && (now >= s.engageUntil || lost))
                Leave(s, c);
            else if (s.state == LEAVE)
            {
                var h = half[s.layer];
                float dx = s.pos.X - eye.X, dy = s.pos.Y - eye.Y;
                if (MathF.Abs(dx) > h.X * (1f + RAID_MARGIN) + EDGE || MathF.Abs(dy) > h.Y * (1f + RAID_MARGIN) + EDGE)
                {
                    Release(s);
                    continue;
                }
            }
            if (s.state != LEAVE && !s.dying)
                Guns(s, now);
            else
                s.target = null;
        }
    }

    static void Leave(Ship s, V2 c)
    {
        s.state = LEAVE;
        var o = s.pos - c;
        s.heading = o.LengthSquared() > 1f ? MathF.Atan2(o.Y, o.X) : R(0f, TAU);
        s.vel = Dir(s.heading) * LEAVE_SPEED;
        s.target = null;
    }

    static void Guns(Ship s, float now)
    {
        if (now < s.nextShot)
            return;
        Ship best = null;
        float bestD = RANGE * RANGE;
        var b = s.role == RAIDER ? s.battle : assaultB;
        if (s.role == RAIDER && !b.skirmish)
        {
            var a = b.anchor;
            if (a != null && a.used && V2.DistanceSquared(a.pos, s.pos) <= bestD)
                best = a;
        }
        else
            foreach (var o in ships)
            {
                if (!o.used || o.role != RAIDER || o.battle != b || o.state == LEAVE || (s.role == RAIDER && o.side == s.side))
                    continue;
                float d = V2.DistanceSquared(o.pos, s.pos);
                if (d < bestD)
                {
                    bestD = d;
                    best = o;
                }
            }
        s.target = best;
        if (best == null)
        {
            s.nextShot = now + GUN_IDLE;
            return;
        }
        s.nextShot = now + R(GUN0, GUN1);
        Fire(s, best, now);
    }

    // a salvo of two bolts; now and then it destroys the target (when the last bolt arrives)
    static void Fire(Ship s, Ship target, float now)
    {
        var sprite = Shot(s.laser);
        if (sprite == null)
            return;
        var d = target.pos - s.pos;
        float len = d.Length();
        if (len < 1f)
            return;
        bool kill = !target.dying && rng.NextDouble() < (target.faction == 0 ? KILL_ALIEN : KILL_PILOT)
                    && (target.faction != 0 || (assaultB.engagedAt >= 0f && now - assaultB.engagedAt >= ALIEN_GRACE));
        var n = new V2(-d.Y, d.X) / len;
        float dur = R(BOLT0, BOLT1), halfAngle = MathF.Atan2(d.Y, d.X) * 0.5f;
        var rot = default(Quaternion);                   // about z, filled by hand (Quaternion.Euler is an il2cpp_runtime_invoke)
        rot.z = MathF.Sin(halfAngle);
        rot.w = MathF.Cos(halfAngle);
        int fired = 0;
        for (int i = 0; i < 2; i++)
        {
            var bolt = TakeBolt();
            if (bolt == null)
                break;
            float side = i == 0 ? -7f : 7f;
            bolt.used = true;
            bolt.lit = false;
            bolt.from = s.pos + n * (side * s.scale);
            bolt.off = n * side;
            bolt.to = target.pos + bolt.off;
            bolt.target = target;
            bolt.t0 = now + i * 0.08f;
            bolt.dur = dur;
            bolt.kill = kill && i == 1;
            if (bolt.layer != s.layer)
            {
                bolt.t.SetParent(layerT[s.layer], false);
                bolt.layer = s.layer;
                bolt.sr.sortingOrder = ORDER[s.layer] + 1;
                bolt.sr.color = BOLT_TINT[s.layer];
            }
            bolt.sr.sprite = sprite;
            bolt.t.localRotation = rot;
            fired++;
        }
        if (kill && fired == 2)
            target.dying = true;
    }

    static void Kill(Ship s, float now)
    {
        Explode(s.layer, s.pos, KILL_SCALE * s.scale, now);
        var b = s.battle;
        int side = s.side, role = s.role;
        Release(s);
        if (role == RAIDER && b != null && b.on && now + NEWCOMER1 < b.endsAt - 4f)
            later.Add(new Later { at = now + R(NEWCOMER0, NEWCOMER1), what = 1, battle = b, side = side });
        else if (role == DRIFTER)
            nextDrift = now + R(NEWCOMER0, NEWCOMER1);   // a newcomer comes in from an edge later
    }

    // ---- bursts: 1..3 dimmed explosions far away (far layer)
    static void Bursts(float now, float dt, float share)
    {
        untilBurst -= dt * share;
        if (untilBurst > 0f || noSpawn)
            return;
        untilBurst = R(BURST_GAP0, BURST_GAP1);
        Burst(now);
    }

    static void Burst(float now)
    {
        var h = half[FAR];
        var p = eye + new V2(R(-1f, 1f) * BURST_SHARE * h.X, R(-1f, 1f) * BURST_SHARE * h.Y);
        int n = RI(BURST_CHAIN0, BURST_CHAIN1);
        float at = now;
        for (int i = 0; i < n; i++)
        {
            var q = p + Dir(R(0f, TAU)) * R(0f, BURST_SPREAD);
            later.Add(new Later { at = at, what = 0, layer = FAR, pos = q, size = R(BURST_SCALE0, BURST_SCALE1) });
            at += R(BURST_DELAY0, BURST_DELAY1);
        }
    }

    static void Laters(float now)
    {
        for (int i = later.Count - 1; i >= 0; i--)
        {
            var l = later[i];
            if (now < l.at)
                continue;
            later.RemoveAt(i);
            if (l.what == 0)
            {
                if (battles_)
                    Explode(l.layer, l.pos, l.size, now);
            }
            else if (l.battle != null && l.battle.on && battles_ && !noSpawn)
                Raider(l.battle, l.side, RI(0, 3), now);
        }
    }

    // ---- facing: the target while shooting, else the flight (the client's ships do the same: ShipComponentUpdateSystem)
    static void Faces()
    {
        foreach (var s in ships)
        {
            if (!s.used || s.mode != DIR || !s.shown)
                continue;
            V2 d;
            if (s.target != null && s.target.used)
                d = s.target.pos - s.pos;
            else if (s.role == RAIDER && s.state == ENGAGE)
                d = new V2(-MathF.Sin(s.orbitA), MathF.Cos(s.orbitA)) * MathF.Sign(s.orbitW);
            else
                d = s.vel;
            if (d.LengthSquared() < 1e-4f)
                continue;
            int f = DirFrame(d.X, d.Y, s.frames.Length) - 1;
            if (f != s.frame)
            {
                s.frame = f;
                s.sr.sprite = s.frames[f];
            }
        }
    }

    // ---- the map's own alien kinds, learned from the client's units (every 3 s in a map's first 30 s, then every 15 s; a few per map)
    static void Learn(float now)
    {
        if (now < nextLearn || NoAliens(curMap))
            return;
        nextLearn = now + (now - mapSince < 30f ? 3f : 15f);
        if (learned.Count >= 4)
            return;
        try
        {
            var zone = Game.ZoneScene;
            var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
            var npcs = uc != null ? UnitComponentSystem.GetNPCDict(uc) : null;
            if (npcs == null)
                return;
            int seen = 0;
            foreach (var kv in npcs)
            {
                if (++seen > 80 || learned.Count >= 4)
                    break;
                var u = kv.Value;
                if (u == null || !u.IsNpc())
                    continue;
                string key = u.GetResKey();
                if (string.IsNullOrEmpty(key) || learned.Contains(key) || driftKeys.Contains(key) || bad.Contains(key) || !ShipLike(key))
                    continue;
                learned.Add(key);
                if (!flyKeys.Contains(key))
                    flyKeys.Add(key);
                Log?.LogInfo($"background life: map {curMap}: alien kind {key} learned from the map's units");
            }
        }
        catch (Exception e)
        {
            Warn("learn", e);
        }
    }

    static bool ShipLike(string key)
    {
        string k = key.ToLowerInvariant();
        foreach (var x in NOT_SHIPS)
            if (k.Contains(x))
                return false;
        return true;
    }

    // ------------------------------------------------------------------ the per-frame part: positions of what is on the screen
    static void Move(float now, float dt)
    {
        for (int i = 0; i < ships.Count; i++)
        {
            var s = ships[i];
            if (!s.used)
                continue;
            if (s.role == RAIDER && s.state == ENGAGE && s.battle != null)
            {
                var c = s.battle.Center();
                s.orbitA += s.orbitW * dt;
                s.orbitR += (s.orbitRT - s.orbitR) * MathF.Min(1f, 1.2f * dt);
                s.pos = c + new V2(MathF.Cos(s.orbitA), MathF.Sin(s.orbitA)) * s.orbitR;
            }
            else
                s.pos += s.vel * dt;
            var h = half[s.layer];
            float dx = s.pos.X - eye.X, dy = s.pos.Y - eye.Y;
            bool on = dx > -h.X - EDGE && dx < h.X + EDGE && dy > -h.Y - EDGE && dy < h.Y + EDGE;
            if (on != s.shown)
            {
                s.shown = on;
                s.sr.enabled = on;
                if (on)
                    s.setPos = new V2(float.MaxValue, 0f);    // set it now
            }
            if (!on)
                continue;
            if (V2.DistanceSquared(s.pos, s.setPos) >= still2[s.layer])
            {
                s.t.localPosition = P3(s.pos.X, s.pos.Y, 0f);
                s.setPos = s.pos;
            }
            if (s.mode == LOOP)
            {
                int k = (int)((now - s.loopT) * LOOP_FPS) % s.frames.Length;
                if (k != s.frame)
                {
                    s.frame = k;
                    s.sr.sprite = s.frames[k];
                }
            }
        }
        for (int i = 0; i < bolts.Count; i++)
        {
            var b = bolts[i];
            if (!b.used)
                continue;
            float k = (now - b.t0) / b.dur;
            if (k < 0f)
                continue;
            if (b.target != null && b.target.used)
                b.to = b.target.pos + b.off;
            if (k >= 1f)
            {
                Arrive(b, now);
                continue;
            }
            var p = b.from + (b.to - b.from) * k;
            b.t.localPosition = P3(p.X, p.Y, 0f);
            if (!b.lit)
            {
                b.lit = true;
                b.sr.enabled = true;                     // shown from its start time
            }
        }
        for (int i = 0; i < blasts.Count; i++)
        {
            var x = blasts[i];
            if (!x.used || x.flash == null)
                continue;
            float k = MathF.Min(1f, MathF.Max(0f, (now - x.t0) / 0.6f));
            float sc = x.size * (0.45f + 0.85f * (1f - (1f - k) * (1f - k)));
            x.t.localScale = P3(sc, sc, 1f);
            var c = BLAST_TINT[x.layer];
            c.a *= 1f - k * k;
            x.flash.color = c;
        }
    }

    static void Arrive(Bolt b, float now)
    {
        b.used = false;
        b.lit = false;
        b.sr.enabled = false;
        var t = b.target;
        b.target = null;
        if (b.kill && t != null && t.used && t.dying)
            Kill(t, now);
    }

    // ------------------------------------------------------------------ pools
    static Ship Take()
    {
        if (Free() <= 0)
            return null;
        foreach (var s in ships)
            if (!s.used)
                return s;
        if (ships.Count >= SHIP_CAP)
            return null;
        var go = new GameObject("openorbit_bg_ship");
        go.layer = objLayer;
        var t = go.transform;
        t.SetParent(layerT[FAR], false);
        var sr = go.AddComponent<SpriteRenderer>();
        if (spriteMat != null)
            sr.sharedMaterial = spriteMat;
        sr.sortingLayerID = bgLayerId;
        sr.sortingOrder = ORDER[FAR];
        sr.color = TINT[FAR];
        sr.enabled = false;
        var n = new Ship { go = go, t = t, sr = sr, layer = FAR };
        ships.Add(n);
        return n;
    }

    static void Setup(Ship s, int layer, int role, string key, Sprite[] fr, int faction, V2 p, float scale, V2 dir0, float now)
    {
        if (s.layer != layer)
        {
            s.t.SetParent(layerT[layer], false);
            s.layer = layer;
            s.sr.sortingOrder = ORDER[layer];
            s.sr.color = TINT[layer];
        }
        s.used = true;
        s.dying = false;
        s.role = role;
        s.key = key;
        s.frames = fr;
        s.mode = atlasMode.TryGetValue(key, out int m) ? m : DIR;
        s.faction = faction;
        s.pos = p;
        s.vel = V2.Zero;
        s.scale = scale;
        s.state = ENTER;
        s.battle = null;
        s.target = null;
        s.side = 0;
        s.laser = null;
        s.loopT = now - R(0f, 3f);
        s.frame = s.mode == LOOP ? rng.Next(fr.Length) : s.mode == DIR ? DirFrame(dir0.X, dir0.Y, fr.Length) - 1 : 0;
        s.sr.sprite = fr[s.frame];
        s.t.localScale = P3(scale, scale, 1f);
        s.t.localPosition = P3(p.X, p.Y, 0f);
        s.setPos = p;
        var h = half[layer];
        float dx = p.X - eye.X, dy = p.Y - eye.Y;
        s.shown = dx > -h.X - EDGE && dx < h.X + EDGE && dy > -h.Y - EDGE && dy < h.Y + EDGE;
        s.sr.enabled = s.shown;
    }

    static void Release(Ship s)
    {
        if (!s.used)
            return;
        s.used = false;
        s.shown = false;
        try
        {
            s.sr.enabled = false;
        }
        catch (Exception) { }
        if (s.role == DRIFTER) drifters--;
        else if (s.role == FLYBY) flybys--;
        else if (s.role == RAIDER) raiders--;
        s.battle = null;
        s.target = null;
        foreach (var o in ships)
            if (o.target == s)
                o.target = null;
        foreach (var b in bolts)
            if (b.target == s)
                b.target = null;
        if (assaultB.anchor == s)
        {
            assaultB.rally = s.pos;                      // the squad leaves from there, no jump
            assaultB.anchor = null;
        }
    }

    static Bolt TakeBolt()
    {
        foreach (var b in bolts)
            if (!b.used)
                return b;
        if (bolts.Count >= BOLT_CAP)
            return null;
        var go = new GameObject("openorbit_bg_bolt");
        go.layer = objLayer;
        var t = go.transform;
        t.SetParent(layerT[FAR], false);
        var sr = go.AddComponent<SpriteRenderer>();
        if (spriteMat != null)
            sr.sharedMaterial = spriteMat;
        sr.sortingLayerID = bgLayerId;
        sr.sortingOrder = ORDER[FAR] + 1;
        sr.color = BOLT_TINT[FAR];
        sr.enabled = false;
        var n = new Bolt { go = go, t = t, sr = sr, layer = FAR };
        bolts.Add(n);
        return n;
    }

    static void Explode(int layer, V2 p, float size, float now)
    {
        Blast x = null;
        for (int i = 0; i < blasts.Count && x == null; i++)
        {
            if (blasts[i].used || blasts[i].standIn)
                continue;                                // (freeze fix 2026-12-13) the pool proper; stand-in flashes are a pool of their own
            if (blasts[i].go == null)                    // destroyed by something else (a scene unload): a new one in its place
            {
                blasts.RemoveAt(i--);
                continue;
            }
            if (Released(blasts[i]))                     // (crash guards 2026-12-13) its prefab went with a map: never shown again
            {
                Retire(blasts[i]);
                blasts.RemoveAt(i--);
                dropped++;
                continue;
            }
            x = blasts[i];
        }
        if (x == null)
        {
            int real = CountReal();
            if (real < BLAST_CAP)
                x = MakeBlast(BLAST_KINDS[real % BLAST_KINDS.Length], now);   // null: its prefab is loaded or copied later
        }
        if (x == null)
            x = StandIn();                               // (freeze fix 2026-12-13) the drawn flash for this one meanwhile
        if (x == null)
            return;
        try
        {
            if (x.layer != layer)
            {
                x.t.SetParent(layerT[layer], false);
                x.layer = layer;
                foreach (var r in x.rends)
                {
                    if (r == null)
                        continue;
                    r.sortingOrder = ORDER[layer] + 2;
                    var sr = r.TryCast<SpriteRenderer>();
                    if (sr != null)
                        sr.color = BLAST_TINT[layer];
                }
            }
            x.used = true;
            x.t0 = now;
            x.size = size;
            float halfAngle = R(0f, PI);
            var rot = default(Quaternion);
            rot.z = MathF.Sin(halfAngle);
            rot.w = MathF.Cos(halfAngle);
            x.t.localPosition = P3(p.X, p.Y, 0f);
            x.t.localScale = P3(size, size, 1f);
            x.t.localRotation = rot;
            x.go.SetActive(true);
            if (x.anim != null)
            {
                x.anim.Rebind();
                x.anim.Play(0, -1, 0f);                  // hash 0: the current (default) state from its start
                x.until = now + 3f;
            }
            else
                x.until = now + (x.flash != null ? 0.6f : 1.2f);
        }
        catch (Exception e)
        {
            x.used = false;
            Warn("explosion", e);
        }
    }

    // one pooled explosion: an instance of the client's 2D explosion prefab (SpriteRenderer + Animator, no logic), else a drawn flash.
    // (Freeze fix 2026-12-13: no synchronous load: the prefab comes from the client's asynchronous loader (AskPrefab), the copy is made at
    // most once a tick while the client is idle; null = not now: a stand-in flash shows this explosion meanwhile.)
    static Blast MakeBlast(string kind, float now)
    {
        if (!MayLoad(now, true))
            return null;                                 // (crash guards 2026-12-13) no prefab load or Instantiate while a map is built
        // not loaded yet, or released by the client with a map (Unity's null; 2026-12-13): asked again; null = not found (kept)
        if (!prefabs.TryGetValue(kind, out var prefab) || ((object)prefab != null && prefab == null))
        {
            prefabs.Remove(kind);
            AskPrefab(kind, now);
            return null;
        }
        if (prefab == null)
            return FlashBlast(false);                    // not found: the drawn flash in its place, as before
        if (lastHeavy == ticks)
            return null;                                 // one copy a tick
        lastHeavy = ticks;
        long t = Stopwatch.GetTimestamp();
        GameObject go = null;
        Animator anim = null;
        try
        {
            go = UnityEngine.Object.Instantiate(prefab);
            anim = go.GetComponentInChildren<Animator>(true);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null)
                    mb.enabled = false;                  // the client's scripts (Effect2DRoot) leave our pooled copy alone; the Animator plays it
        }
        catch (Exception e)
        {
            Warn("explosion " + kind, e);
            try
            {
                if (go != null)
                    UnityEngine.Object.Destroy(go);      // a half-made copy of ours (the drawn flash takes its place, as before)
            }
            catch (Exception) { }
            go = null;
        }
        Blast x = go != null ? Pool(go, anim, null, prefab, kind, false) : FlashBlast(false);
        double ms = Ms(t);
        if (go != null)
            copies++;
        Step("explosion " + kind + ": copied", ms);
        if (go != null && OwnSay())
            Log?.LogInfo(FormattableString.Invariant($"background life: explosion {kind} copied ({ms:0.00} ms), map {curMap} {now - mapSince:0.0} s"));
        return x;
    }

    // our drawn flash into the pool (a stand-in, or the fallback for a prefab that is not found); null: it could not be made
    static Blast FlashBlast(bool standIn)
    {
        try
        {
            var go = new GameObject("openorbit_bg_flash");
            var flash = go.AddComponent<SpriteRenderer>();
            flash.sprite = Flash();
            if (spriteMat != null)
                flash.sharedMaterial = spriteMat;
            return Pool(go, null, flash, null, "flash", standIn);
        }
        catch (Exception e)
        {
            Warn("explosion object", e);
            return null;
        }
    }

    // into the pool: on the far layer, the background's sorting, hidden until used; source: the client's prefab it was copied from (null:
    // our own drawing, nothing the client can release)
    static Blast Pool(GameObject go, Animator anim, SpriteRenderer flash, GameObject source, string kind, bool standIn)
    {
        try
        {
            go.name = "openorbit_bg_blast";
            SetLayer(go.transform, objLayer);
            var t = go.transform;
            t.SetParent(layerT[FAR], false);
            var rends = go.GetComponentsInChildren<Renderer>(true);
            var list = new Renderer[rends.Length];
            for (int i = 0; i < rends.Length; i++)
            {
                list[i] = rends[i];
                list[i].sortingLayerID = bgLayerId;
                list[i].sortingOrder = ORDER[FAR] + 2;
                var sr = list[i].TryCast<SpriteRenderer>();
                if (sr != null)
                    sr.color = BLAST_TINT[FAR];
            }
            go.SetActive(false);
            var x = new Blast { go = go, t = t, anim = anim, flash = flash, prefab = source, rends = list, layer = FAR, kind = kind, standIn = standIn };
            blasts.Add(x);
            return x;
        }
        catch (Exception e)
        {
            Warn("explosion object", e);
            return null;
        }
    }

    static int CountReal()
    {
        int n = 0;
        foreach (var x in blasts)
            if (!x.standIn)
                n++;
        return n;
    }

    // (freeze fix 2026-12-13) a drawn flash for an explosion whose prefab is still loaded or copied: a pool of its own (at most BLAST_CAP;
    // our own objects, nothing of the client's)
    static Blast StandIn()
    {
        int n = 0;
        for (int i = 0; i < blasts.Count; i++)
        {
            var b = blasts[i];
            if (!b.standIn)
                continue;
            if (b.go == null)
            {
                blasts.RemoveAt(i--);
                continue;
            }
            if (!b.used)
                return b;
            n++;
        }
        if (n >= BLAST_CAP)
            return null;
        var x = FlashBlast(true);
        if (x != null)
            standIns++;
        return x;
    }

    // (freeze fix 2026-12-13) the client's asynchronous prefab loader: ResourcesComponentSystem.LoadAsyncGameObject(rc, kind, callback); a
    // prefab it holds answers at once (inside the call), else its Addressables load runs in the background and the callback comes from its
    // completion; the client puts the prefab into its ResDic itself. One load of ours in flight, only when allowed, a heavy step. The
    // returned (pooled) ETTask is not kept.
    static void AskPrefab(string kind, float now)
    {
        if (prefabLoading != null || loadKey != null || lastHeavy == ticks || !LoadsOk(now, true))
            return;
        var r = Res();
        if (r == null)
            return;
        lastHeavy = ticks;
        prefabLoading = kind;
        prefabArrived = false;
        prefabResult = null;
        prefabStarted = now;
        prefabStartMap = curMap;
        prefabStartAge = now - mapSince;
        long t = Stopwatch.GetTimestamp();
        bool asked = false;
        try
        {
            int id = ++prefabReq;                        // one delegate a request: an answer is matched to its request
            prefabCb = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject>>(new Action<GameObject>(go => PrefabArrived(id, go)));
            prefabRc = r.Pointer;
            prefabInFlight = true;                       // before the call: a held prefab answers inside it (and clears it there)
            asked = ResourcesComponentSystem.LoadAsyncGameObject(r, kind, prefabCb) != null || prefabArrived;
            prefabHeld = prefabArrived;                  // answered inside the call: the client held it (no load)
            if (asked && !prefabHeld)
                ownPrefabs++;
        }
        catch (Exception e)
        {
            Warn("explosion " + kind + " (asynchronous load)", e);
        }
        prefabStartMs = Ms(t);
        Step("explosion " + kind + ": asynchronous load started", prefabStartMs);
        if (!asked)
        {
            // not in the client's catalogue (it logged "Resource does not exist") or an error: the drawn flash in its place, as before
            prefabInFlight = false;
            prefabLoading = null;
            prefabs[kind] = null;
            Log?.LogInfo(FormattableString.Invariant($"background life: explosion {kind} not found: a drawn flash instead (map {curMap} {now - mapSince:0.0} s old)"));
        }
    }

    // the client's callback (inside its Addressables completion, or inside our call for a prefab it holds): only noted here, nothing of
    // Unity's is called (PrefabStep takes it at the next tick); the answer to an older request that was given up is ignored
    static void PrefabArrived(int id, GameObject go)
    {
        try
        {
            if (id != prefabReq || prefabLoading == null)
                return;
            prefabResult = go;
            prefabArrived = true;
            prefabInFlight = false;                      // the client's counter no longer counts it (decremented before the callback)
            prefabArrivedAt = Now();
        }
        catch (Exception) { }
    }

    // at the 10 Hz tick: the prefab asked for has come (null: not loaded, the drawn flash in its place, as before); one line per load
    static void PrefabStep(float now)
    {
        if (prefabLoading == null)
            return;
        string kind = prefabLoading;
        if (!prefabArrived)
        {
            if (now - prefabStarted > LOAD_TIMEOUT)
            {
                prefabInFlight = false;                  // given up: the slot is freed (asked again the next time it is wanted)
                prefabLoading = null;
                if (warned++ < 8)
                    Log?.LogWarning(FormattableString.Invariant($"background life: explosion {kind}: no answer from the client's LoadAsyncGameObject after {LOAD_TIMEOUT:0} s, given up"));
            }
            return;
        }
        var go = prefabResult;
        prefabResult = null;
        prefabArrived = false;
        prefabLoading = null;
        bool here = go != null;
        prefabs[kind] = here ? go : null;
        if (!here || (prefabHeld ? heldSaid++ < 60 || heldSaid % 25 == 0 : OwnSay()))
            Log?.LogInfo(FormattableString.Invariant($"background life: explosion {kind} {(!here ? "not loaded: a drawn flash instead" : prefabHeld ? "held by the client" : "loaded by us")} (the client's LoadAsyncGameObject, started on map {prefabStartMap} {prefabStartAge:0.0} s old: start {prefabStartMs:0.00} ms, ready after {Math.Max(0f, prefabArrivedAt - prefabStarted):0.00} s)"));
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        for (int i = 0; i < t.childCount; i++)
            SetLayer(t.GetChild(i), layer);
    }

    static void Blasts(float now)
    {
        foreach (var x in blasts)
        {
            if (!x.used)
                continue;
            bool done = now >= x.until;
            if (!done && x.anim != null && now - x.t0 > 0.2f)
            {
                try
                {
                    var st = x.anim.GetCurrentAnimatorStateInfo(0);
                    done = !st.loop && st.normalizedTime >= 0.99f;
                }
                catch (Exception)
                {
                    done = true;
                }
            }
            if (done)
            {
                x.used = false;
                try
                {
                    x.go.SetActive(false);
                }
                catch (Exception) { }
            }
        }
    }

    // the drawn flash (SmartBombWave's way): white in the middle, orange to its edge; 300 layer units across at size 1
    static Sprite Flash()
    {
        if (flashSprite != null)
            return flashSprite;
        const int N = 64;
        var raw = new byte[N * N * 4];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, r = MathF.Sqrt(dx * dx + dy * dy);
                if (r >= 1f)
                    continue;
                int i = (y * N + x) * 4;
                raw[i] = 255;
                raw[i + 1] = (byte)(247f - 120f * r);
                raw[i + 2] = (byte)(217f - 179f * r);
                raw[i + 3] = (byte)(MathF.Pow(1f - r, 1.8f) * 255f);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "openorbit_bg_flash", wrapMode = TextureWrapMode.Clamp };
        tex.LoadRawTextureData(new Il2CppStructArray<byte>(raw));
        tex.Apply(false, true);
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
        flashSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N / 300f);
        flashSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return flashSprite;
    }

    // ------------------------------------------------------------------ clearing
    static void ClearShips()
    {
        foreach (var s in ships)
            if (s.used && (s.role == DRIFTER || s.role == FLYBY))
                Release(s);
        fill = false;
    }

    static void ClearBattles()
    {
        foreach (var s in ships)
            if (s.used && s.role == RAIDER)
                Release(s);
        foreach (var b in bolts)
            if (b.used)
            {
                b.used = false;
                b.lit = false;
                b.target = null;
                b.sr.enabled = false;
            }
        foreach (var x in blasts)
            if (x.used)
            {
                x.used = false;
                try
                {
                    x.go.SetActive(false);
                }
                catch (Exception) { }                    // (2026-12-13) a copy destroyed meanwhile: the ships below are still released
            }
        later.Clear();
        End(skirmishB);
        End(assaultB);
        foreach (var s in ships)
        {
            s.dying = false;
            s.target = null;
        }
    }

    static void ClearAll()
    {
        try
        {
            ClearBattles();
            foreach (var s in ships)
                Release(s);
        }
        catch (Exception e)
        {
            Warn("clear", e);
        }
        drifters = flybys = raiders = 0;
    }

    static void Warn(string where, Exception e)
    {
        lastError = where + ": " + e.Message;
        if (warned++ < 8)
            Log?.LogWarning("background life: " + where + ": " + e);
    }

    // ------------------------------------------------------------------ live check (LiveCheck "amb")
    internal static string Report()
    {
        var b = new StringBuilder();
        b.Append(FormattableString.Invariant($"{reason}; map {curMap}; settings ships {settingShips}, battles {settingBattles}, density x{density:0.0}; throttle x{throttle:0.00} (ShipRoot {crowd}, frame avg {ema * 1000f:0.0} ms{(noSpawn ? ", no new spawns" : "")})"));
        b.Append($"; drifters {drifters}, flybys {flybys}, raiders {raiders}, bolts {Count(bolts)}, explosions {CountBlasts()}, pending {later.Count}");
        // (crash guards 2026-12-13) the map's age, whether our own loads may run now; the client is not looked at in a map's quiet seconds
        float age = Now() - mapSince;
        bool quiet = age < MAP_QUIET, loading = !quiet && ClientLoading();
        b.Append(FormattableString.Invariant($"; map age {age:0.0} s (quiet {MAP_QUIET:0} s, own loads from {MAP_QUIET + LOAD_DELAY:0} s), loads allowed {!quiet && age >= MAP_QUIET + LOAD_DELAY && !loading}, client loading {(quiet ? "not looked at (quiet)" : loading ? "yes" : "no")} (seen {buildWaits}x in builds, own loads put off {loadWaits}x), stops for a build {buildStops}, holds {holds}{(onHold ? " (held now)" : "")}, released things forgotten {dropped}, login {curLogins}"));
        b.Append(FormattableString.Invariant($"; layers q {layerQ[FAR]:0.000}/{layerQ[MID]:0.000}/{layerQ[NEAR]:0.000}, view half {half[FAR].X:0}x{half[FAR].Y:0} / {half[MID].X:0}x{half[MID].Y:0} / {half[NEAR].X:0}x{half[NEAR].Y:0}, eye {eye.X:0},{eye.Y:0}, zoom x{Zoom.factor:0.00}"));
        b.Append(FormattableString.Invariant($"; camera {(ortho ? "orthographic" : "perspective")}, far {camFar:0}, z {camZ:0.#}; layers ")
                 + (float.IsNaN(placedZ) ? "not placed yet" : FormattableString.Invariant($"at z {placedZ:0.#} ({(placedZ - camZ < camFar ? "inside" : "BEYOND")} the far plane)")));
        b.Append("; skirmish " + BattleText(skirmishB) + "; assault " + BattleText(assaultB));
        b.Append(FormattableString.Invariant($"; timers flyby {untilFly:0.0} battle {untilBattle:0.0} burst {untilBurst:0.0}"));
        b.Append($"; drifting kinds [{string.Join(",", driftKeys)}], learned [{string.Join(",", learned)}], {flyKeys.Count} flyby kinds");
        var ready = new List<string>();
        foreach (var kv in atlas)
            ready.Add($"{kv.Key}:{kv.Value.Length}{(atlasMode.TryGetValue(kv.Key, out int m) ? (m == LOOP ? "L" : m == STATIC ? "S" : "") : "")}");
        b.Append($"; atlases [{string.Join(",", ready)}], bad [{string.Join(",", bad)}]");
        // (freeze fix 2026-12-13) the loads: none synchronous; what is under way; the main-thread steps (start, hand-over, reads, copies)
        string inFlight = loadKey != null
            ? (loadKind == ATLAS ? "atlas " : "laser ") + loadKey + FormattableString.Invariant($" ({Now() - loadStarted:0.0} s{(loadDoneAt >= 0f ? (loadOk ? ", done, to be handed over" : ", failed") : "")})")
            : prefabLoading != null ? "explosion " + prefabLoading + FormattableString.Invariant($" ({Now() - prefabStarted:0.0} s)") : "none";
        string reading = readKey != null ? readKey + FormattableString.Invariant($" ({readNext}/{(readFrames != null ? readFrames.Length : 0)})") : "none";
        b.Append("; loads (none synchronous): ours " + (asyncOk ? "asynchronous" : "unavailable (" + asyncWhy + "), only what the client holds")
                 + ", in flight " + inFlight + ", reading " + reading);
        b.Append(FormattableString.Invariant($"; atlases read {atlasReads} (held by the client {heldReads}), own loads: atlases {ownAtlases}, lasers {ownLasers}, explosions {ownPrefabs}; copies {copies}, stand-in flashes {standIns}; main thread {steps} steps, {stepMs:0.0} ms in all, max {stepMax:0.00} ms ({stepMaxWhat}), over {SLOW_STEP_MS:0} ms {slowSteps}x"));
        b.Append(FormattableString.Invariant($"; lasers [{string.Join(",", shots.Keys)}]; explosions [{BlastKinds()}]; on {started}x; last error {lastError}"));
        var shown = new List<string>();
        foreach (var s in ships)
            if (s.used && s.shown && shown.Count < 8)
                shown.Add(FormattableString.Invariant($"{LAYER_NAMES[s.layer]} {(s.role == DRIFTER ? "drift" : s.role == FLYBY ? "fly" : "raid")} {s.key} f{s.frame + 1} at {s.pos.X - eye.X:0},{s.pos.Y - eye.Y:0}"));
        b.Append($"; on the screen [{string.Join("; ", shown)}]");
        return b.ToString();
    }

    static string BattleText(Battle x)
    {
        if (!x.on)
            return "none";
        var c = x.Center() - eye;
        return FormattableString.Invariant($"{COMPANY[x.faction[0]]} {x.model[0]} x{x.want[0]}")
               + (x.skirmish ? $" vs {COMPANY[x.faction[1]]} {x.model[1]} x{x.want[1]}" : $" on {x.anchor?.key ?? "-"}")
               + FormattableString.Invariant($" at {c.X:0},{c.Y:0}, ends in {x.endsAt - Now():0} s");
    }

    static int Count(List<Bolt> l)
    {
        int n = 0;
        foreach (var x in l)
            if (x.used)
                n++;
        return n;
    }

    static int CountBlasts()
    {
        int n = 0;
        foreach (var x in blasts)
            if (x.used)
                n++;
        return n;
    }

    static string BlastKinds()
    {
        var l = new List<string>();
        foreach (var x in blasts)
            l.Add(x.kind + (x.standIn ? " (stand-in)" : x.anim != null ? "" : " (no animator)"));
        return string.Join(",", l);
    }

    // starts one now: "flyby", "skirmish", "assault", "burst" (only while running)
    internal static string Force(string what)
    {
        if (!running || onHold)
            return what + ": not running (" + reason + ")";
        float now = Now();
        try
        {
            switch (what)
            {
                case "flyby":
                    return "flyby: " + Flyby(now, MathF.Max(1f, density), true);
                case "skirmish":
                    return "skirmish: " + Skirmish(now, 1.5f);
                case "assault":
                    return "assault: " + Assault(now, 1.5f);
                case "burst":
                    Burst(now);
                    return "burst: ok";
            }
        }
        catch (Exception e)
        {
            Warn("force " + what, e);
            return what + ": " + e.Message;
        }
        return what + ": unknown";
    }

    // the direction formula against the client's own ships: called twice a second or more apart, the second call compares every moving ship's
    // shown frame with the formula's frame for its motion (and with y flipped). Ships shooting face their target, so a few misses are normal.
    static readonly Dictionary<IntPtr, V2> seenAt = new();

    internal static string FrameCheck()
    {
        var zone = Game.ZoneScene;
        var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
        var units = uc != null ? uc.Units : null;
        if (units == null)
            return "no units";
        var now = new Dictionary<IntPtr, V2>();
        var b = new StringBuilder();
        int n = 0, match = 0, flipped = 0;
        foreach (var kv in units)
        {
            var u = kv.Value;
            if (u == null)
                continue;
            try
            {
                var sc = u.GetComponent<ShipComponent>();
                var ds = sc != null ? sc.DirectionalSprite : null;
                var sp = ds != null ? ds.sprite : null;
                if (sp == null)
                    continue;
                Vector3 p3 = u.GetPosition();
                var p = new V2(p3.x, p3.y);
                now[u.Pointer] = p;
                if (!seenAt.TryGetValue(u.Pointer, out var was) || V2.DistanceSquared(p, was) < 40f * 40f || !int.TryParse(sp.name, out int shown))
                    continue;
                string key = u.GetResKey();
                // (freeze fix 2026-12-13) only an atlas the client holds (a dictionary read): never a load, also in this check
                int cnt = string.IsNullOrEmpty(key) || !ClientHolds(key) ? 0 : IconHelper.GetSequenceFrameSpriteCount(key);
                if (cnt < 8 || cnt > 40)
                    continue;
                var d = p - was;
                int f = DirFrame(d.X, d.Y, cnt), g = DirFrame(d.X, -d.Y, cnt);
                n++;
                if (Near(f, shown, cnt)) match++;
                if (Near(g, shown, cnt)) flipped++;
                if (n <= 6)
                    b.Append(FormattableString.Invariant($" [{key} moved {d.X:0},{d.Y:0}: shows {shown}/{cnt}, formula {f}, y flipped {g}]"));
                if (n >= 24)
                    break;
            }
            catch (Exception) { }
        }
        seenAt.Clear();
        foreach (var kv in now)
            seenAt[kv.Key] = kv.Value;
        return $"{n} moving ships: the formula matches {match}, with y flipped {flipped};{b}";
    }

    static bool Near(int a, int b, int n)
    {
        int d = Math.Abs(a - b) % n;
        return Math.Min(d, n - d) <= 1;
    }
}
