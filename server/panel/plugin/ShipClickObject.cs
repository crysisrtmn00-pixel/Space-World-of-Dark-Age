using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

// Clickable bot ships in a crowd (player report 2026-12-20, screenshot 51: «НЕ КЛИКАБЕЛЬНЫЙ БОТ», the bot -»Zeynep2000«- among other
//   bots and their P.E.T.s; a click on it did nothing at all: no selection, no flight, no ShipSelectRequest in gs.log).
// How the client picks what was clicked (1.1.121, disassembled): Opera2DComponentSystem.GetMouseLeftButtonDown casts
//   Physics2D.RaycastAll(mouse, Vector2.down, 100), sorts the hits by distance and takes the first hit whose collider has a
//   DarkOrbit.UnitObject in its parents (GameObject.GetComponentInParent<UnitObject>, i.e. the FIRST UnitObject component of the object).
//   Then only four kinds do something: CollectObject (collect), BattleStationObject (station), NPCObject / PlayerObject
//   (ClickIsEnemyOrPlayer -> ShipSelectRequest). Any other kind (PetObject, MineObject, DroneObject, OtherObject, BuildObject) returns
//   silently: the click is swallowed.
// Why a bot can carry a PetObject: every ship (player, bot, alien, P.E.T.) is built on a pooled root "ShipBase_2D"
//   (AfterUnitCreateCreateUnitView.InstantiateShipRoot -> AAObjectPoolComponentSystem.GetObject); ShipComponentSystem.ReleaseShip gives the
//   root back to the pool with its components, and RunAsync marks the root with UnityUtils.AddComponentSafe<PlayerObject | NPCObject |
//   PetObject> (GetComponent<T>() ?? AddComponent<T>(): it never removes the other kinds). A root that once carried a P.E.T. (bots have
//   P.E.T.s since 2026-11-28, so in a crowd many P.E.T. roots come and go) and is later reused for a bot or player ship keeps PetObject
//   FIRST and gets PlayerObject second: GetComponentInParent<UnitObject> returns the PetObject and the ship cannot be clicked for as long
//   as it keeps that root (until it leaves the view). The UnitObject kinds are empty markers (only UnitObject.Awake, which stores the
//   object's UnitInfoBind; nothing keeps a reference to them), so the stale ones can go.
// Fix: after the client has marked a new ship (postfix on AfterUnitCreateCreateUnitView.InitShipLookAt, which RunAsync calls for every
//   ship after AddComponentSafe), every UnitObject of the ship's root that is not the kind the client chose (IsPlayer -> PlayerObject,
//   else IsNpc -> NPCObject, else IsPet -> PetObject, the client's own order) is destroyed at once (DestroyImmediate: the right one is
//   then the first one, for the click and for MoveHelper's mouse cursor too).
// (2026-12-21, user: «в игре есть много не кликабельных ботов, в лок не могу взять их пробовал свои и чужие») That fix cleaned the wrong
//   object, so it never helped a click. A ship is two pooled objects: its top object under ShipRoot ("ShipBase_2D_<id>", layer 21, the
//   CircleCollider2D the click hits) and its model below it (ShipRoot/ShipBase_2D_<id>/Model/Model_Normal/ShipBase_Normal_2D(Clone)),
//   which is what Unit.GameObject returns. RunAsync (1.1.121, disassembled) marks BOTH: AddComponentSafe<kind> on the top object
//   (ShipComponent +0x9c) before InitShipLookAt and AddComponentSafe<kind> on Unit.GameObject (the model) after it. The click takes the top
//   object's first marker (GetComponentInParent from its collider). The old postfix looked only at the model, and at a moment before the
//   model's own marker was added: the "stale ... removed from ShipBase_Normal_2D(Clone)" lines in the user's log were all models. Live
//   (LiveCheck part "clickscan", map 16 of a save copy, 2026-12-21): bots whose top object carried [Pet Player] (a top object that had been a
//   P.E.T.'s before) could not be clicked anywhere on their hull (0/5 points), e.g. 1 of 3 bots in the view and 1 of 3 again a few
//   minutes later; gs.log of the user's session: 42 ShipSelectRequests, all aliens, none for a bot.
//   Now (a) the cleaning goes over the unit object AND every object above it up to ShipRoot (the top object included), and (b) the same
//   cleaning runs at click time: a prefix on Opera2DComponentSystem.GetMouseLeftButtonDown (the left click on the map) looks at every ship
//   the click can reach (Physics2D.RaycastAll at the mouse point along Vector2.down for 100 units, the client's own cast, and every circle
//   within 150 units of it, against a camera mismatch) and cleans each one's top object by its unit's kind before the client casts.
//   Nothing is added: an object keeps its markers unless the wanted kind is among them. Cost: a few colliders per click.
static class ShipClickObject
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int removed, said;

    internal static void Apply(Harmony h)
    {
        MethodBase m = AccessTools.Method(typeof(DarkOrbit.AfterUnitCreateCreateUnitView),
            nameof(DarkOrbit.AfterUnitCreateCreateUnitView.InitShipLookAt));
        Plugin.Find(m);
        h.Patch(m, postfix: new HarmonyMethod(typeof(ShipClickObject), nameof(After)));
        MethodBase c = AccessTools.Method(typeof(DarkOrbit.Opera2DComponentSystem), nameof(DarkOrbit.Opera2DComponentSystem.GetMouseLeftButtonDown));
        Plugin.Find(c);
        h.Patch(c, prefix: new HarmonyMethod(typeof(ShipClickObject), nameof(BeforeClick)));
    }

    // (2026-12-21) the ships a left click on the map can take are cleaned before the client casts its ray
    static int clickFrame = -1;

    static void BeforeClick()
    {
        try
        {
            int f = Time.frameCount;
            if (f == clickFrame)
                return;
            clickFrame = f;
            var cam = Camera.main;
            if (cam == null)
                return;
            Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition);
            AtPoint(new Vector2(w.x, w.y));
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("ship click object (click): " + e.Message);
        }
    }

    // every ship whose circle the client's cast at this point can hit (or lies within 150 units of it): its markers cleaned
    internal static int AtPoint(Vector2 pt)
    {
        int n = 0;
        var seen = new System.Collections.Generic.HashSet<IntPtr>();
        var hits = Physics2D.RaycastAll(pt, Vector2.down, 100f);
        for (int i = 0; i < hits.Length; i++)
            n += OfCollider(hits[i].collider, seen);
        var near = Physics2D.OverlapCircleAll(pt, 150f);
        for (int i = 0; i < near.Length; i++)
            n += OfCollider(near[i], seen);
        return n;
    }

    static int OfCollider(Collider2D col, System.Collections.Generic.HashSet<IntPtr> seen)
    {
        if (col == null)
            return 0;
        Transform top = Top(col.transform);
        if (top == null || !seen.Add(top.gameObject.Pointer))
            return 0;
        var bind = top.GetComponentInChildren<UnitInfoBind>(true);
        var u = bind != null ? bind.Unit : null;
        if (u == null)
            return 0;
        return Clean(u, top);
    }

    // the ship's top object: the ancestor (or itself) right under "ShipRoot"; null if it is not under ShipRoot
    static Transform Top(Transform t)
    {
        for (int i = 0; t != null && i < 8; i++)
        {
            var p = t.parent;
            if (p == null)
                return null;
            if (p.name == "ShipRoot")
                return t;
            t = p;
        }
        return null;
    }

    static void After(DarkOrbit.Unit __0)
    {
        try
        {
            Clean(__0, null);
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("ship click object: " + e.Message);
        }
    }

    // 0 = PlayerObject, 1 = NPCObject, 2 = PetObject (the kind RunAsync gives the ship), -1 = none of them (left alone)
    static int Wanted(DarkOrbit.Unit u)
    {
        if (u.IsPlayer())
            return 0;
        if (u.IsNpc())
            return 1;
        if (u.IsPet())
            return 2;
        return -1;
    }

    static int Kind(DarkOrbit.UnitObject c)
    {
        if (c.TryCast<DarkOrbit.PlayerObject>() != null)
            return 0;
        if (c.TryCast<DarkOrbit.NPCObject>() != null)
            return 1;
        if (c.TryCast<DarkOrbit.PetObject>() != null)
            return 2;
        return 3;
    }

    // the unit object and every object above it up to ShipRoot (the top object, whose marker the click takes); top: known already
    //   (click time) or null (looked up from the unit object). -> markers removed
    internal static int Clean(DarkOrbit.Unit u, Transform top = null)
    {
        if (u == null || !u.IsShip())
            return 0;
        int want = Wanted(u);
        if (want < 0)
            return 0;
        GameObject go = u.GameObject;
        int n = 0;
        if (go != null)
        {
            Transform t = go.transform;
            for (int i = 0; t != null && i < 8; i++)
            {
                n += CleanObject(t.gameObject, want);
                var p = t.parent;
                if (p == null || p.name == "ShipRoot")
                    break;
                t = p;
            }
            if (top == null)
                return n;
            if (t != null && t.gameObject.Pointer == top.gameObject.Pointer)
                return n;                                 // the top object was in the chain
        }
        if (top != null)
            n += CleanObject(top.gameObject, want);
        return n;
    }

    static int CleanObject(GameObject go, int want)
    {
        var all = go.GetComponents<DarkOrbit.UnitObject>();
        if (all == null || all.Length < 2)
            return 0;                                     // the usual case: one marker (or none), nothing to do
        bool has = false;
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && Kind(all[i]) == want)
                has = true;
        if (!has)
            return 0;                                     // the client did not mark it (yet): keep what is there
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            var c = all[i];
            if (c == null || Kind(c) == want)
                continue;
            string what = c.GetIl2CppType().Name;
            UnityEngine.Object.DestroyImmediate(c);
            n++;
            if (removed++ < 12)
                Log?.LogInfo($"ship click object: stale {what} removed from {go.name} (a pooled ship object of another kind; the click took it)");
        }
        total += n;
        return n;
    }

    internal static int total;                            // markers removed since the start (LiveCheck)
}
