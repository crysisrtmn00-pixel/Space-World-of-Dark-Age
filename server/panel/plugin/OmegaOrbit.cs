// Omega AutoTactic flies round its target (user request 2026-12-19 on the Omega window's attack settings: "бить мобов кругом, а не таскать
// их за собой" - fight the aliens going round them, not drag them along behind the ship).
//   Why it dragged them: the client's own HangUpAI (1.1.120) moves the ship. In range of its target (ExecuteAttackAction: (int)distance <=
//   attackRange = Hero.LaserRange, the server's laserRange) it calls UpdateCloseRangeEscapeMovement(target) on every fight tick (0.2 s):
//   when the nearest alien is closer than attackRange - 5 (Patches.cs AutopilotEscape makes that 300 less) the ship flees 120-650 units
//   from the aliens' weighted middle with a 37 degree curve (EscapeTangentWeight 0.75), through MoveHero (one move per 0.6 s). The
//   server's aliens chase a pilot up to their own distance (90-310 units, world.think), so they were always "too close": the ship fled
//   again and again in a long arc and the aliens followed it over the map (in-process runs: the target moved 1,200-2,800 units a
//   minute on average and never stopped, a pack of four spread over up to 6,900 units).
//   Now (Game Setting omega_orbit, units, default 350; 0 = the client's own escape as before) a prefix on UpdateCloseRangeEscapeMovement
//   flies round the target instead: every ~0.4 s a point on a circle round it, ahead of the ship's bearing by the way the ship goes in
//   0.6 s (0.3-1.2 rad, aimed a little outside so the chord's middle lies on the circle; OmegaOrbitMath.cs), in the turning sense the
//   client itself picks for that target (an even id one way, an odd id the other). The sense flips when that point would leave the map's
//   safe bounds (the client's IsUnsafeMovementPoint, 350 units from the edge); when both senses would, the ship holds and fires. The
//   radius: the setting, at least speed x 4 s / 2 pi (a fast ship circles wider: a lap takes 4 s or more), at most 85 % of the laser
//   range. The move goes through the client's MoveHero (its battle station avoidance and checks); its 0.6 s gate is for its other
//   callers (box pickup, chase, patrol, low HP: they check it themselves and wait) and is opened for the circle's move and put back.
//   In-process (the server's own alien AI, 6 seeds x 3 cases x speeds 300 / 500 / 880): every target stayed within 330 units of where
//   the fight began (one that wants to be closer than the circle keeps stepping in, on a small circle of its own), packs of four stayed
//   within 400, 8-19 laps a minute, the target always in range.
//   Untouched: which alien is attacked (all / selected, pursue attacked ones, counter-attacks: GetAutoFightTarget, HandleUnitGetDamage),
//   the chase while out of range (ExecuteMoveAction), low HP to the safe zone (CheckLowHP stops the fight; while autoPausedForRepair the
//   client's own code runs here), a ship outside the safe bounds (the client's own code: back to the map's middle).
//   The BepInEx log gets one line per fight for the first 8 fights and then every 25th ("Omega circle: fight N: target ..., laps, distance,
//   the target moved ..."); Report() and Samples() for the live check (LiveCheckOrbit.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

static class OmegaOrbit
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string SETTING = "omega_orbit";      // server/settings.py
    const float NEW_FIGHT_GAP = 3f;                      // no call for this long: the next one starts a new fight in the counts
    const int FIRST_LINES = 8, EVERY_LINE = 25, SAMPLES = 240;
    const float SAMPLE_SEC = 0.5f;

    static float lastMove = -100f;
    static long dirId = long.MinValue;
    static int dir = 1;
    static int calls, moves, flips, holds, outside, off, paused, errors, fights;
    static bool said;

    // the fight now (one target, calls no more than NEW_FIGHT_GAP apart)
    static long fId = long.MinValue;
    static string fType = "";
    static float fStart, fLast, fLastSample = -100f;
    static double fTurn, fBearing, fMin, fMax, fSum, fRadius, fPath;
    static int fN, fMoves, fFlips, fHolds;
    static Vector2 fFrom, fAt;
    static readonly Queue<string> lines = new();          // the last fights' lines
    static readonly Queue<string> samples = new();        // time, ship, target, distance, radius every SAMPLE_SEC

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(HangUpAI), nameof(HangUpAI.UpdateCloseRangeEscapeMovement));
        Plugin.Find(m);
        h.Patch(m, prefix: new HarmonyMethod(typeof(OmegaOrbit), nameof(Before)) { priority = Priority.First });
    }

    static bool Before(HangUpAI __instance, Unit __0)
    {
        try
        {
            calls++;
            int setting = PanelSettings.Level(SETTING, OrbitMath.DEFAULT_DISTANCE);
            if (setting <= 0)
            {
                off++;
                return true;                             // the client's own escape (and AutopilotEscape) as before
            }
            var me = __instance == null ? null : __instance.myUnit;
            if (me == null || __0 == null)
                return true;
            if (__instance.autoPausedForRepair)
            {
                paused++;
                return true;
            }
            Vector3 heroPos = me.RealPosition;
            if (__instance.IsOutsideSafeMapBounds(heroPos, 0f))
            {
                outside++;
                return true;                             // the client's own: back to the middle of the map
            }
            float now = Time.realtimeSinceStartup;
            Vector2 h = HangUpAI.ToMovementPlane(heroPos), t = HangUpAI.ToMovementPlane(__0.RealPosition);
            long id = __0.GetUnitId();
            double laser = Hero.LaserRange > 0 ? Hero.LaserRange : __instance.attackRange;
            double speed = Hero.ShownSpeed;
            double r = OrbitMath.Radius(setting, laser, speed);
            Track(now, id, __0, h, t, r);
            if (now - lastMove < OrbitMath.PERIOD)
                return false;
            lastMove = now;
            if (dirId != id)
            {
                dirId = id;
                dir = OrbitMath.FirstDir(id);
            }
            double step = OrbitMath.Step(speed, r);
            Vector3 dest = Point(h, t, r, step, dir, laser, heroPos);
            if (__instance.IsUnsafeMovementPoint(dest))
            {
                Vector3 other = Point(h, t, r, step, -dir, laser, heroPos);
                if (__instance.IsUnsafeMovementPoint(other))
                {
                    holds++;
                    fHolds++;
                    return false;                        // both ways off the map: hold and fire
                }
                dir = -dir;
                flips++;
                fFlips++;
                dest = other;
            }
            float gate = __instance._lastAutoMoveLogicTime;      // MoveHero's 0.6 s gate is for its other callers: opened for this move
            __instance._lastAutoMoveLogicTime = now - 10f;       // and put back after it, so a box pickup or a chase right after the
            try                                                  // fight is not held back by the circle's moves
            {
                __instance.MoveHero(dest, null);
            }
            finally
            {
                __instance._lastAutoMoveLogicTime = gate;
            }
            moves++;
            fMoves++;
            if (!said)
            {
                said = true;
                Log?.LogInfo($"Omega circle: on (setting {setting}, radius {r:0} for speed {speed:0}, laser range {laser:0}); " +
                             "the client's escape is left to setting 0, a ship outside the map's safe bounds and a repair pause");
            }
            return false;
        }
        catch (Exception e)
        {
            if (errors++ < 3)
                Log?.LogWarning("Omega circle: the client's own movement this time: " + e.Message);
            return true;
        }
    }

    static Vector3 Point(Vector2 h, Vector2 t, double r, double step, int d, double laser, Vector3 heroPos)
    {
        var p = OrbitMath.Aim(h.x, h.y, t.x, t.y, r, step, d, laser);
        return HangUpAI.FromMovementPlane(new Vector2((float)p.x, (float)p.y), heroPos);
    }

    // the fight's numbers: laps round the target, the distance kept, how far the target itself went
    static void Track(float now, long id, Unit target, Vector2 h, Vector2 t, double r)
    {
        double b = OrbitMath.Bearing(h.x, h.y, t.x, t.y);
        double d = Vector2.Distance(h, t);
        if (id != fId || now - fLast > NEW_FIGHT_GAP)
        {
            Close();
            fights++;
            fId = id;
            fType = Type(target);
            fStart = now;
            fTurn = fSum = fPath = 0;
            fMin = fMax = d;
            fN = fMoves = fFlips = fHolds = 0;
            fFrom = t;
            fBearing = b;
            fLastSample = -100f;
        }
        else
        {
            fTurn += OrbitMath.Turn(fBearing, b);
            fBearing = b;
            fPath += Vector2.Distance(fAt, t);
        }
        fAt = t;
        fLast = now;
        fRadius = r;
        fN++;
        fSum += d;
        fMin = Math.Min(fMin, d);
        fMax = Math.Max(fMax, d);
        if (now - fLastSample >= SAMPLE_SEC)
        {
            fLastSample = now;
            Keep(samples, string.Format(CultureInfo.InvariantCulture, "{0:0.0} ship {1:0},{2:0} target {3} {4:0},{5:0} distance {6:0} circle {7:0}",
                now, h.x, h.y, id, t.x, t.y, d, r), SAMPLES);
        }
    }

    static string Type(Unit u)
    {
        try
        {
            return u.TypeID ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    static string Fight()
    {
        if (fId == long.MinValue || fN == 0)
            return "none";
        return string.Format(CultureInfo.InvariantCulture,
            "target {0} ({1}) {2:0.0} s, {3:+0.0;-0.0;0} laps, distance {4:0}-{5:0} mean {6:0} (circle {7:0}), the target moved {8:0} units " +
            "(its way {9:0}), {10} moves, {11} turns back, {12} holds",
            fId, fType, fLast - fStart, fTurn / (2 * Math.PI), fMin, fMax, fSum / fN, fRadius, Vector2.Distance(fFrom, fAt), fPath, fMoves,
            fFlips, fHolds);
    }

    static void Close()
    {
        if (fId == long.MinValue || fN == 0)
            return;
        string s = Fight();
        Keep(lines, s, 10);
        if (fights <= FIRST_LINES || fights % EVERY_LINE == 0)
            Log?.LogInfo($"Omega circle: fight {fights}: {s}");
    }

    static void Keep(Queue<string> q, string s, int max)
    {
        q.Enqueue(s);
        while (q.Count > max)
            q.Dequeue();
    }

    // the live check's state line
    internal static string Report() =>
        $"setting {PanelSettings.Level(SETTING, OrbitMath.DEFAULT_DISTANCE)}, calls {calls}, moves {moves}, turns back {flips}, holds {holds}, " +
        $"left to the client: outside the safe bounds {outside}, setting 0 {off}, repair pause {paused}, errors {errors}; fights {fights}; " +
        $"now: {Fight()}; earlier: {string.Join(" | ", lines)}";

    // the last n samples (oldest first)
    internal static string Samples(int n)
    {
        var all = samples.ToArray();
        var b = new StringBuilder();
        for (int i = Math.Max(0, all.Length - n); i < all.Length; i++)
            b.Append(all[i]).Append('\n');
        return b.ToString();
    }
}
