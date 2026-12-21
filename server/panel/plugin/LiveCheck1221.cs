// LiveCheck part for the unclickable bot ships (2026-12-21, user: «в игре есть много не кликабельных ботов, в лок не могу взять их пробовал
// свои и чужие»; only when named, like every part since 2026-11-27):
//   clickscan  every ship unit of the map inside the main camera's view (+ "margin" map units): its markers (the UnitObject kinds on the
//              ship object and below it), its colliders (enabled, active, radius, layer, where the physics shape is against the object)
//              and what the client's own click would take at the ship's centre and at 4 points "frac" of its click radius around it
//              (Physics2D.RaycastAll(point, Vector2.down, 100), sorted by the client's comparison (with ShipClickOrder's postfix, the
//              patched native method is called), the first hit with a UnitObject in its parents, as Opera2DComponentSystem
//              .GetMouseLeftButtonDown does). Each ship is counted: clickable (the first such hit is the ship itself with PlayerObject /
//              NPCObject), its own wrong marker (the ship hit but its first marker is another kind), covered (another object first: a ship /
//              P.E.T. / box ...), nothing (no hit with a unit: the click moves the hero). "detail": n ships not clickable at the centre are
//              logged in full (default 25); "shot": "1" a screenshot; "clean": "1" first runs what a left click now does before the client
//              casts (ShipClickObject.AtPoint at the ship's centre: the stale markers of the ships there removed), then picks.
using System;
using System.Collections.Generic;
using System.Text;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Clickscan1221(HashSet<string> only)
    {
        if (!only.Contains("clickscan"))
            return;
        int detail = (int)ArgF("detail", 25);
        float frac = ArgF("frac", 0.5f), margin = ArgF("margin", 0f);
        string tag = Arg("tag", "scan");
        bool shot = Arg("shot", "0") == "1", clean = Arg("clean", "0") == "1";
        steps.Add(() => { ClickScan(tag, detail, frac, margin, clean); if (shot) Shot("clickscan_" + tag); return 0.5f; });
    }

    static string KindOf(UnitObject o)
    {
        if (o == null)
            return "-";
        if (o.TryCast<PlayerObject>() != null) return "Player";
        if (o.TryCast<NPCObject>() != null) return "NPC";
        if (o.TryCast<PetObject>() != null) return "Pet";
        if (o.TryCast<CollectObject>() != null) return "Collect";
        if (o.TryCast<BattleStationObject>() != null) return "Station";
        return o.GetIl2CppType().Name;
    }

    // the client's pick at a point: the first hit (in the client's sort) with a UnitObject in its parents, or null
    static UnitObject ClientPick(Vector2 pt, out string why)
    {
        why = "";
        var hits = Physics2D.RaycastAll(pt, Vector2.down, 100f);
        var list = new List<RaycastHit2D>();
        for (int i = 0; i < hits.Length; i++)
            list.Add(hits[i]);
        Opera2DComponentSystem.__c cmp = null;
        try
        {
            cmp = Opera2DComponentSystem.__c.__9;
        }
        catch
        {
        }
        if (cmp != null)
            list.Sort((a, b) => cmp._GetMouseLeftButtonDown_b__17_0(a, b));
        else
            list.Sort((a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i].collider;
            if (c == null)
            {
                why = "a hit without a collider first (the client stops)";
                return null;
            }
            var uo = c.gameObject.GetComponentInParent<UnitObject>();
            if (uo != null)
            {
                why = $"{list.Count} hits, #{i}";
                return uo;
            }
        }
        why = $"{list.Count} hits, none with a unit";
        return null;
    }

    static string TopKinds(Dictionary<string, int> d)
    {
        var sb = new StringBuilder();
        foreach (var kv in d)
            sb.Append($" [{kv.Key}]: {kv.Value}");
        return sb.ToString();
    }

    static string TPath(Transform t)
    {
        var sb = new StringBuilder();
        for (int i = 0; t != null && i < 5; i++, t = t.parent)
            sb.Insert(0, (i > 0 ? t.name + "/" : t.name));
        return sb.ToString();
    }

    static string UnitName(Unit u)
    {
        try
        {
            var sc = u.GetComponent<ShipComponent>();
            return sc != null && sc.Info != null && sc.Info.Username != null ? sc.Info.Username.Value : "?";
        }
        catch
        {
            return "?";
        }
    }

    static string Pick(UnitObject uo, GameObject root, long unitId, out int verdict)
    {
        // 0 clickable, 1 own wrong marker, 2 covered by another object, 3 nothing
        if (uo == null)
        {
            verdict = 3;
            return "nothing";
        }
        string k = KindOf(uo);
        bool own = uo.gameObject.Pointer == root.Pointer || uo.transform.IsChildOf(root.transform) || root.transform.IsChildOf(uo.transform);
        if (!own && unitId != 0)
        {
            try
            {
                var bu = uo.UnitInfoBind != null ? uo.UnitInfoBind.Unit : null;
                own = bu != null && bu.GetUnitId() == unitId;
            }
            catch
            {
            }
        }
        if (own)
        {
            verdict = k == "Player" || k == "NPC" ? 0 : 1;
            return (verdict == 0 ? "itself " : "itself with the wrong marker ") + k + (uo.gameObject.Pointer != root.Pointer ? " (on '" + TPath(uo.transform) + "')" : "");
        }
        verdict = 2;
        string who = uo.gameObject.name;
        try
        {
            var b = uo.UnitInfoBind;
            var u = b != null ? b.Unit : null;
            if (u != null)
                who += $" unit {u.GetUnitId()} '{UnitName(u)}'";
        }
        catch
        {
        }
        return "covered by " + k + " " + who;
    }

    [HideFromIl2Cpp]
    static void ClickScan(string tag, int detail, float frac, float margin, bool clean)
    {
        var zone = Game.ZoneScene;
        var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
        var units = uc != null ? uc.Units : null;
        if (units == null)
        {
            Log?.LogWarning("live check: clickscan: no units");
            return;
        }
        var cam = Camera.main;
        float cx = 0, cy = 0, hw = 0, hh = 0;
        if (!CrowdCull.ViewNow(out cx, out cy, out hw, out hh) && cam != null)
        {
            var p = cam.transform.position;
            cx = p.x;
            cy = p.y;
            hh = cam.orthographicSize;
            hw = hh * cam.aspect;
        }
        hw += margin;
        hh += margin;
        Log?.LogInfo($"live check: clickscan {tag}: view {cx:0},{cy:0} +-{hw:0}x{hh:0}; Physics2D autoSync {Physics2D.autoSyncTransforms} "
                     + $"simulation {Physics2D.simulationMode}; {units.Count} units; comparer {(Opera2DComponentSystem.__c.__9 != null ? "client's" : "distance")}");
        int ships = 0, inView = 0, inactive = 0, details = 0;
        var at = new int[4];        // verdicts at the centre
        int allPts = 0, okPts = 0, multi = 0, multiTop = 0, staleShape = 0, cleaned = 0;
        var topKinds = new Dictionary<string, int>();
        var byKind = new Dictionary<string, int[]>();
        var reasons = new Dictionary<string, int>();
        foreach (var kv in units)
        {
            var u = kv.Value;
            if (u == null)
                continue;
            bool isShip;
            try
            {
                isShip = u.IsShip();
            }
            catch
            {
                continue;
            }
            if (!isShip)
                continue;
            ships++;
            GameObject go;
            try
            {
                go = u.GameObject;
            }
            catch
            {
                go = null;
            }
            if (go == null)
                continue;
            var pos = go.transform.position;
            if (Math.Abs(pos.x - cx) > hw || Math.Abs(pos.y - cy) > hh)
                continue;
            bool hero = false;
            try
            {
                hero = u.IsHeroShip();
            }
            catch
            {
            }
            if (hero)
                continue;
            inView++;
            string kind = u.IsPlayer() ? (u.GetUnitId() >= 1_800_000_000L && u.GetUnitId() < 1_900_000_000L ? "bot" : "player") : u.IsNpc() ? "npc" : u.IsPet() ? "pet" : "other";
            if (kind == "pet")
                continue;                                // P.E.T.s are not meant to be clicked
            if (!go.activeInHierarchy)
                inactive++;
            var markers = go.GetComponents<UnitObject>();
            if (markers != null && markers.Length > 1)
                multi++;
            // the click radius: the first enabled circle on the ship object or below it
            float r = 0f;
            var top = go.transform;
            while (top.parent != null && top.parent.name != "ShipRoot")
                top = top.parent;
            var cols = top.GetComponentsInChildren<Collider2D>(true);
            var cb = new StringBuilder();
            foreach (var c in cols)
            {
                if (c == null)
                    continue;
                var cc = c.TryCast<CircleCollider2D>();
                float rad = cc != null ? cc.radius * Math.Abs(cc.transform.lossyScale.x) : 0f;
                var bc = c.bounds.center;
                var tp = c.transform.position;
                float off = Mathf.Sqrt((bc.x - tp.x) * (bc.x - tp.x) + (bc.y - tp.y) * (bc.y - tp.y));
                if (c.enabled && c.gameObject.activeInHierarchy && off > 5f + (cc != null ? cc.offset.magnitude * Math.Abs(cc.transform.lossyScale.x) : 0f))
                    staleShape++;
                if (r <= 0f && c.enabled && c.gameObject.activeInHierarchy && rad > 0f)
                    r = rad;
                cb.Append($" [{TPath(c.transform)} {c.GetIl2CppType().Name} en {c.enabled} act {c.gameObject.activeInHierarchy} layer {c.gameObject.layer} r {rad:0.#} shape off {off:0.#} up '{KindOf(c.gameObject.GetComponentInParent<UnitObject>())}']");
            }
            var mk = new StringBuilder();
            if (markers != null)
                foreach (var m in markers)
                    mk.Append(KindOf(m)).Append(' ');
            // the markers on the ship's top object under ShipRoot (the one with the click circle: the client's pick looks there)
            var rk = new StringBuilder();
            var rm = top.gameObject.GetComponents<UnitObject>();
            if (rm != null)
                foreach (var m in rm)
                    rk.Append(KindOf(m)).Append(' ');
            string rkey = rk.ToString().Trim();
            if (rm != null && rm.Length > 1)
                multiTop++;
            topKinds[rkey] = topKinds.TryGetValue(rkey, out int tk) ? tk + 1 : 1;
            if (clean)
                cleaned += ShipClickObject.AtPoint(new Vector2(pos.x, pos.y));
            int vCentre = 0;
            string centre = Pick(ClientPick(new Vector2(pos.x, pos.y), out string whyC), go, u.GetUnitId(), out vCentre);
            at[vCentre]++;
            if (!byKind.TryGetValue(kind, out var bk))
                byKind[kind] = bk = new int[4];
            bk[vCentre]++;
            float d = Math.Max(r, 20f) * frac;
            var pts = new[] { new Vector2(pos.x + d, pos.y), new Vector2(pos.x - d, pos.y), new Vector2(pos.x, pos.y + d), new Vector2(pos.x, pos.y - d) };
            int ok = vCentre == 0 ? 1 : 0;
            foreach (var p in pts)
            {
                Pick(ClientPick(p, out _), go, u.GetUnitId(), out int v);
                if (v == 0)
                    ok++;
            }
            allPts += 5;
            okPts += ok;
            if (vCentre != 0)
            {
                string reason = kind + ": " + (vCentre == 2 ? "covered by " + centre.Split(' ')[2] : centre);
                reasons[reason] = reasons.TryGetValue(reason, out int n) ? n + 1 : 1;
                if (details++ < detail)
                    Log?.LogInfo($"live check: clickscan {tag}: NOT at the centre: {kind} {u.GetUnitId()} '{UnitName(u)}' obj '{TPath(go.transform)}' "
                                 + $"active {go.activeSelf}/{go.activeInHierarchy} layer {go.layer} at {pos.x:0},{pos.y:0}; markers [{mk.ToString().Trim()}], on its top '{top.name}' [{rkey}]; "
                                 + $"pick: {centre} ({whyC}); {ok}/5 points clickable; colliders:{cb}");
            }
        }
        var sb = new StringBuilder();
        foreach (var kv in byKind)
            sb.Append($" {kv.Key}: {kv.Value[0]} ok / {kv.Value[1]} own wrong marker / {kv.Value[2]} covered / {kv.Value[3]} nothing;");
        var rs = new StringBuilder();
        foreach (var kv in reasons)
            rs.Append($" [{kv.Key}: {kv.Value}]");
        Log?.LogInfo($"live check: clickscan {tag}: {ships} ships, {inView} in the view (no hero), {inactive} inactive; at the centre: "
                     + $"{at[0]} clickable, {at[1]} own wrong marker, {at[2]} covered, {at[3]} nothing;{sb} points {okPts}/{allPts} clickable; "
                     + $"objects with >1 marker: unit object {multi}, top object {multiTop}; top markers:{TopKinds(topKinds)}; colliders with the physics shape away from the object {staleShape}; reasons:{rs}; "
                     + $"stale markers removed: {(clean ? cleaned + " by this scan's click-time pass, " : "")}{ShipClickObject.total} since the start");
    }
}
