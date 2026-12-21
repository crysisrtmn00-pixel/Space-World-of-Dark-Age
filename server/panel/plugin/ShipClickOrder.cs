using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

// Which of several overlapping things a click takes (player report 2026-12-20, re-sent screenshot «НЕ КЛИКАБЕЛЬНЫЙ БОТ»: in a crowd the bot
//   -»Zeynep2000«-, right next to the ship being attacked ([GE] ..., red target circle) and among bot P.E.T.s, could not be clicked).
// How the client picks (1.1.121, disassembled): Opera2DComponentSystem.GetMouseLeftButtonDown casts Physics2D.RaycastAll(mouse,
//   Vector2.down, 100), sorts the hits with Array.Sort(hits, <>c.<GetMouseLeftButtonDown>b__17_0), which is only
//   a.distance.CompareTo(b.distance), and takes the FIRST hit whose collider has a UnitObject in its parents. Every collider the mouse
//   point lies in has distance 0, so among overlapping click circles the order is whatever Box2D returned them in (and the same every
//   time for the same spot): no rule at all. Two ways that swallowed a click on a ship:
//   * a P.E.T. (bots have P.E.T.s since 2026-11-28; a P.E.T. flies right next to its owner), a drone or a mine came first: those kinds
//     (PetObject, DroneObject, MineObject, OtherObject, BuildObject) do nothing on a click, GetMouseLeftButtonDown just returns;
//   * the currently selected ship came first (its circle reaching over the bot): ClickIsEnemyOrPlayer finds it is the target already,
//     attacks it if "attack on click" is on and logs "The currently selected aircraft cannot be selected repeatedly" (seen 7 times in
//     the user's client logs of 12-16..12-20, with that very call stack); the bot under the mouse is never selected.
// Fix: a postfix on that comparison breaks the client's ties (and only adds a rule where the client had none):
//   1. hits the client acts on (PlayerObject, NPCObject, CollectObject, BattleStationObject, or no UnitObject at all: those the client
//      skips anyway) before the kinds that swallow the click (P.E.T., drone, mine, other, building), whatever their distance: a click
//      that reaches a ship never ends on a P.E.T. lying over it;
//   2. then the client's own order: the distance along the ray;
//   3. on equal distance (the mouse inside several circles) the one whose circle centre is nearest to the mouse point. So a click on the
//      bot's hull takes the bot, and a click on the target's own hull still takes the target (re-click attack keeps working).
//   The order stays a strict total order (rank, distance, centre distance, all exact), which Array.Sort needs. Runs only for a left click
//   on the map (the sort is called from nowhere else), a few dozen comparisons; the ranks are cached per frame by collider.
static class ShipClickOrder
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int said, told;
    static int cacheFrame = -1;
    static readonly Dictionary<IntPtr, Key> cache = new();

    struct Key
    {
        public int rank;            // 0 = the client acts on it (or skips it), 1 = a kind that swallows the click
        public float centre;        // squared distance from the hit point to the collider's centre
        public UnityEngine.Object obj;
    }

    internal static void Apply(Harmony h)
    {
        MethodBase m = AccessTools.Method(typeof(DarkOrbit.Opera2DComponentSystem.__c),
            nameof(DarkOrbit.Opera2DComponentSystem.__c._GetMouseLeftButtonDown_b__17_0));
        Plugin.Find(m);
        h.Patch(m, postfix: new HarmonyMethod(typeof(ShipClickOrder), nameof(After)));
    }

    static void After(RaycastHit2D __0, RaycastHit2D __1, ref int __result)
    {
        try
        {
            int f = Time.frameCount;
            if (f != cacheFrame)
            {
                cacheFrame = f;
                cache.Clear();
            }
            Key a = Of(__0), b = Of(__1);
            int r;
            if (a.rank != b.rank)
                r = a.rank < b.rank ? -1 : 1;
            else if (__0.distance != __1.distance)
                r = __0.distance < __1.distance ? -1 : 1;
            else if (a.centre != b.centre)
                r = a.centre < b.centre ? -1 : 1;
            else
                r = __result;                             // the very same spot: the client's answer (0)
            if (Math.Sign(r) != Math.Sign(__result) && told < 12 && a.obj != null && b.obj != null)
            {
                told++;
                Log?.LogInfo($"ship click order: '{Name(a)}' (rank {a.rank}, distance {__0.distance:0.##}, centre {Math.Sqrt(a.centre):0.#}) "
                             + $"now {(r < 0 ? "before" : "after")} '{Name(b)}' (rank {b.rank}, distance {__1.distance:0.##}, "
                             + $"centre {Math.Sqrt(b.centre):0.#}); the client said {__result}");
            }
            __result = r;
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("ship click order: " + e.Message);
        }
    }

    static string Name(Key k)
    {
        try
        {
            return k.obj != null ? k.obj.name : "?";
        }
        catch (Exception)
        {
            return "?";
        }
    }

    static Key Of(RaycastHit2D hit)
    {
        Collider2D col = hit.collider;
        if (col == null)
            return new Key { rank = 0, centre = float.MaxValue };
        IntPtr p = col.Pointer;
        if (cache.TryGetValue(p, out var k))
            return k;
        k = new Key { rank = 0 };
        var uo = col.GetComponentInParent<DarkOrbit.UnitObject>();
        if (uo != null)
        {
            k.obj = uo.gameObject;
            bool acts = uo.TryCast<DarkOrbit.PlayerObject>() != null || uo.TryCast<DarkOrbit.NPCObject>() != null
                        || uo.TryCast<DarkOrbit.CollectObject>() != null || uo.TryCast<DarkOrbit.BattleStationObject>() != null;
            k.rank = acts ? 0 : 1;
        }
        Vector3 c = col.bounds.center;
        Vector2 pt = hit.point;
        float dx = c.x - pt.x, dy = c.y - pt.y;
        k.centre = dx * dx + dy * dy;
        cache[p] = k;
        return k;
    }
}
