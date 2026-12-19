// LiveCheck parts of the 2026-12-19 clan event portals (clan_portal.py, ClanWindow.cs EVENT tab; only when named; called from Run in
// LiveCheck.cs right after Round1218):
//   cpwin    the clan window's Event tab: the window's state, every text, each button (label, usable) and the window's notice line; with
//            "press": "activate" the event card's ACTIVATE button is pressed, then the confirmation's OK; "press": "portal" presses the card's
//            PORTAL HERE. "event": "pirate" (default) | "demaner" picks the card. After a press: the notice text (the server's answer in the
//            game's language), the texts again and a screenshot. "label": a button text to press instead (case ignored, exact)
//   cpgates  the client's jump gates on the current map (PortalCreateHelper.PortalInfos): id, design, position in map units, distance to the
//            hero, whether it is drawn; the clan event portals 154700001 / 154700002 (entry) and 154700051 / 154700052 (exit) marked;
//            the map id (MapLooks.CurrentMap), the name the plugin gives it ("Demaner Escort" / "Pirate Raid") and Settings.NearJumpGate
//   cpjump   the hero flies onto portal "id" by the client's own move (MoveHelper.MoveHeroToCoordinates, as a click on space), then the
//            client's jump key path (KeyBoardExecuteEvent.JumpGate, the J key); waits up to "wait_sec" (default 20) for the map change and
//            reports the new map id and name ("fly_sec": seconds of flying before J, default from the distance)
//   cpinst   the instance: the aliens by name (count, HP / shield and their maxima as the client holds them, distance), other player ships
//            (bots) with their clan tag and distance, the jump gates; "name": only aliens whose name has the text; a screenshot
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Round1219b(HashSet<string> only)
    {
        if (only.Contains("cpwin"))
            CpWin1219b();
        if (only.Contains("cpgates"))
            steps.Add(() => { Log?.LogInfo("live check: cpgates: " + CP19.Gates()); Shot("cpgates"); return 1f; });
        if (only.Contains("cpjump"))
            CpJump1219b();
        if (only.Contains("cpinst"))
        {
            string nm = Arg("name", "");
            steps.Add(() =>
            {
                Log?.LogInfo("live check: cpinst map: " + CP19.MapLine());
                Log?.LogInfo("live check: cpinst aliens: " + CP19.Aliens(nm));
                Log?.LogInfo("live check: cpinst players: " + CP19.Players());
                Log?.LogInfo("live check: cpinst gates: " + CP19.Gates());
                Shot("cpinst");
                return 1f;
            });
        }
    }

    [HideFromIl2Cpp]
    void CpWin1219b()
    {
        string press = (Arg("press", "") ?? "").Trim().ToLowerInvariant(), ev = (Arg("event", "pirate") ?? "pirate").Trim().ToLowerInvariant();
        string label = Arg("label", "");
        steps.Add(() =>
        {
            CloseOthers();
            ClanWindow.Show("event", null);
            if (!CP19.ClanShown())                        // the menu icon toggles: open it only when it is not open
                MenuClick(WindowId.WindowIDClan);
            return 8f;
        });
        steps.Add(() => { CP19.WinReport("before"); Shot("cpwin_event"); return 1f; });
        if (press.Length == 0 && string.IsNullOrEmpty(label))
            return;
        steps.Add(() =>
        {
            CP19.PressCard(ev, press, label);
            return 2f;
        });
        if (press == "activate")
            steps.Add(() =>
            {
                Shot("cpwin_confirm");
                CP19.PressConfirm();
                return 4f;
            });
        steps.Add(() => { CP19.WinReport("after"); Shot("cpwin_after"); return 3f; });
        steps.Add(() => { CP19.WinReport("after the refetch"); Shot("cpwin_after2"); return 1f; });
    }

    [HideFromIl2Cpp]
    void CpJump1219b()
    {
        int id = int.TryParse(Arg("id", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int gid) ? gid : 154700002;     // an int (a float loses the last digits)
        float wait = ArgF("wait_sec", 20f), fly = ArgF("fly_sec", -1f);
        steps.Add(() =>
        {
            CloseOthers();
            float sec = CP19.FlyTo(id);
            return fly > 0 ? fly : Math.Max(2f, sec);
        });
        steps.Add(() =>
        {
            CP19.mapBefore = MapLooks.CurrentMap;
            CP19.jumpAt = Time.unscaledTime;
            CP19.jumpLogged = false;
            bool near = false;
            try { near = Settings.NearJumpGate; } catch (Exception) { }
            Log?.LogInfo($"live check: cpjump: at the portal: {CP19.Gates(id)}; near a gate (client) {near}; J (KeyBoardExecuteEvent.JumpGate) on map {CP19.mapBefore}");
            new KeyBoardExecuteEvent().JumpGate();
            return 1f;
        });
        for (int i = 0; i < (int)Math.Ceiling(wait); i++)
            steps.Add(() => { CP19.JumpWatch(); return 1f; });
        steps.Add(() =>
        {
            Log?.LogInfo($"live check: cpjump: end: {(MapLooks.CurrentMap != CP19.mapBefore ? "map changed" : "NO map change")} {CP19.mapBefore} -> {CP19.MapLine()}");
            Log?.LogInfo("live check: cpjump gates now: " + CP19.Gates());
            Shot("cpjump_after");
            return 1f;
        });
    }
}

// the helpers of the parts above (a plain class: nothing here is registered with IL2CPP)
static class CP19
{
    static BepInEx.Logging.ManualLogSource Log => LiveCheck.Log;
    static readonly int[] ENTRY = { 154700001, 154700002 }, EXIT = { 154700051, 154700052 };
    internal static int mapBefore;
    internal static float jumpAt;
    internal static bool jumpLogged;
    const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    static string F(float x) => x.ToString("0", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ the clan window
    // ClanWindow's own translation (its private T: the labels the buttons were drawn with)
    static string T(string en)
    {
        try
        {
            var m = typeof(ClanWindow).GetMethod("T", ANY, null, new[] { typeof(string), typeof(object[]) }, null);
            return m != null ? (string)m.Invoke(null, new object[] { en, Array.Empty<object>() }) : en;
        }
        catch (Exception)
        {
            return en;
        }
    }

    static object Field(string name)
    {
        try
        {
            return typeof(ClanWindow).GetField(name, ANY)?.GetValue(null);
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal static bool ClanShown() => Field("shown") is bool b && b;

    static Transform Root()
    {
        var go = GameObject.Find("openorbit_clan_window");
        if (go != null)
            return go.transform;
        foreach (var t in UnityEngine.Object.FindObjectsOfType<RectTransform>(true))
            if (t != null && t.name == "openorbit_clan_window")
                return t;
        return null;
    }

    static string Label(Button b)
    {
        var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
        return t != null ? (t.text ?? "") : "";
    }

    static List<Button> Buttons()
    {
        var list = new List<Button>();
        var r = Root();
        if (r == null)
            return list;
        foreach (var b in r.GetComponentsInChildren<Button>(false))
            if (b != null && b.gameObject.activeInHierarchy)
                list.Add(b);
        return list;
    }

    internal static void WinReport(string when)
    {
        var r = Root();
        Log?.LogInfo($"live check: cpwin {when}: window {(r != null ? "found" : "missing")}, shown {ClanShown()}; {ClanWindow.Report()}");
        var rows = new List<string>();
        foreach (var b in Buttons())
        {
            string l = Label(b);
            if (l.Length > 0)
                rows.Add($"[{l} | {(b.interactable ? "usable" : "off")}]");
        }
        Log?.LogInfo($"live check: cpwin {when} buttons: {string.Join(" ", rows)}");
        string n = Field("notice") as string;
        float until = Field("noticeUntil") is float f ? f : 0f;
        bool ok = Field("noticeOk") is bool o && o;
        Log?.LogInfo($"live check: cpwin {when} notice: " + (n == null ? "none" : $"'{n}' ({(ok ? "ok" : "failed")}, {(Time.unscaledTime < until ? "shown" : "gone")})"));
        if (r != null)
            LiveCheckTexts("cp event " + when, r);
    }

    static void LiveCheckTexts(string label, Transform r)
    {
        var rows = new List<string>();
        foreach (var g in r.GetComponentsInChildren<TMP_Text>(false))
            if (g != null && g.isActiveAndEnabled && !string.IsNullOrWhiteSpace(g.text))
                rows.Add(g.text.Replace("\n", " / "));
        for (int i = 0; i < rows.Count; i += 25)
            Log?.LogInfo($"live check: texts {label} [{i}]: " + string.Join(" | ", rows.GetRange(i, Math.Min(25, rows.Count - i))));
    }

    // the card's main button: ACTIVATE / ACTIVE / PORTAL HERE, Demaner's card first, Pirate Raid's second (the window's order)
    internal static void PressCard(string ev, string press, string label)
    {
        var want = new List<string>();
        if (!string.IsNullOrEmpty(label))
            want.Add(label);
        else if (press == "portal")
            want.Add(T("Portal here").ToUpperInvariant());
        else
            want.Add(T("Activate").ToUpperInvariant());
        var main = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            T("Activate").ToUpperInvariant(), T("Active").ToUpperInvariant(), T("Portal here").ToUpperInvariant(),
        };
        var cards = new List<Button>();
        foreach (var b in Buttons())
            if (main.Contains(Label(b).Trim()))
                cards.Add(b);
        Button hit = null;
        if (string.IsNullOrEmpty(label))
        {
            int idx = ev == "demaner" ? 0 : 1;
            var b = cards.Count > idx ? cards[idx] : (cards.Count == 1 ? cards[0] : null);
            if (b != null && want.Exists(w => string.Equals(Label(b).Trim(), w, StringComparison.OrdinalIgnoreCase)))
                hit = b;
            Log?.LogInfo($"live check: cpwin press {press} on {ev}: {cards.Count} card buttons [{string.Join(" | ", cards.ConvertAll(Label))}]; " +
                         $"card button '{(b != null ? Label(b) : "-")}' usable {(b != null && b.interactable)}; wanted '{want[0]}'");
        }
        else
            foreach (var b in Buttons())
                if (string.Equals(Label(b).Trim(), label.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    hit = b;
                    break;
                }
        if (hit == null)
        {
            Log?.LogWarning($"live check: cpwin press: no button '{want[0]}' on the {ev} card: nothing pressed");
            return;
        }
        if (!hit.interactable)
        {
            Log?.LogWarning($"live check: cpwin press: '{Label(hit)}' is off (not usable): nothing pressed");
            return;
        }
        hit.onClick.Invoke();
        Log?.LogInfo($"live check: cpwin pressed '{Label(hit)}'");
    }

    // the confirmation dialog's OK ("Activate" as typed, not upper case; the card's button is upper case)
    internal static void PressConfirm()
    {
        string ok = T("Activate");
        foreach (var b in Buttons())
            if (Label(b).Trim() == ok && b.interactable)
            {
                b.onClick.Invoke();
                Log?.LogInfo($"live check: cpwin confirm '{ok}' pressed");
                return;
            }
        Log?.LogWarning($"live check: cpwin confirm: no usable '{ok}' button (the dialog did not open?)");
    }

    // ------------------------------------------------------------ the map: units, gates
    // map units <-> scene: PositionHelper.FlashToUnity3D(x, y, 0) is linear; the hero's map position by its inverse
    static bool Axes(out Vector3 o, out Vector3 ex, out Vector3 ey)
    {
        o = ex = ey = Vector3.zero;
        try
        {
            o = PositionHelper.FlashToUnity3D(0, 0, 0);
            ex = (PositionHelper.FlashToUnity3D(1000, 0, 0) - o) / 1000f;
            ey = (PositionHelper.FlashToUnity3D(0, 1000, 0) - o) / 1000f;
            return ex.sqrMagnitude > 0 && ey.sqrMagnitude > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    static Vector2 ToMap(Vector3 p)
    {
        if (!Axes(out var o, out var ex, out var ey))
            return new Vector2(float.NaN, float.NaN);
        var d = p - o;
        return new Vector2(Vector3.Dot(d, ex) / ex.sqrMagnitude, Vector3.Dot(d, ey) / ey.sqrMagnitude);
    }

    static Unit Hero() => Game.ZoneScene != null ? UnitHelper.GetMyUnitFromZoneScene(Game.ZoneScene) : null;

    static Vector2 HeroMap()
    {
        var h = Hero();
        return h != null && h.GameObject != null ? ToMap(h.GameObject.transform.position) : new Vector2(float.NaN, float.NaN);
    }

    static string MapName(int id)
    {
        try
        {
            var looks = typeof(MapLooks).GetField("looks", ANY)?.GetValue(null) as IDictionary;
            if (looks != null && looks.Contains(id))
            {
                var l = looks[id];
                return l?.GetType().GetField("Name")?.GetValue(l) as string ?? "?";
            }
        }
        catch (Exception)
        {
        }
        return "(the client's own name)";
    }

    internal static string MapLine()
    {
        var hm = HeroMap();
        return $"map {MapLooks.CurrentMap} '{MapName(MapLooks.CurrentMap)}', hero at {F(hm.x)},{F(hm.y)}";
    }

    static string Kind(int id) => Array.IndexOf(ENTRY, id) >= 0 ? " CLAN EVENT ENTRY" : Array.IndexOf(EXIT, id) >= 0 ? " CLAN EVENT EXIT" : "";

    // the jump gates the client holds (only = one id); distance in map units from the hero
    internal static string Gates(int only = 0)
    {
        var infos = PortalCreateHelper.PortalInfos;
        var drawn = PortalCreateHelper.Portals;
        if (infos == null)
            return "no portal table";
        var hm = HeroMap();
        var rows = new List<(float, string)>();
        foreach (var kv in infos)
        {
            var c = kv.Value;
            if (c == null || (only != 0 && c.gateId != only))
                continue;
            float d = new Vector2(c.x - hm.x, c.y - hm.y).magnitude;
            string shown = "not drawn";
            if (drawn != null && drawn.ContainsKey(c))
            {
                var t = drawn[c];
                shown = t != null ? (t.gameObject.activeInHierarchy ? "drawn '" + t.name + "'" : "drawn, inactive") : "drawn (gone)";
            }
            rows.Add((d, $"gate {c.gateId}{Kind(c.gateId)} design {c.designId} faction {c.factionId} at {c.x},{c.y} distance {F(d)} " +
                         $"minimap {c.isVisibleOnMinimap} {shown} (asset {kv.Key})"));
        }
        rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return $"{MapLine()}; {rows.Count} gates: " + string.Join(" | ", rows.ConvertAll(r => r.Item2));
    }

    // the hero flies onto the gate the client's way; the seconds the flight may take
    internal static float FlyTo(int id)
    {
        var infos = PortalCreateHelper.PortalInfos;
        if (infos != null)
            foreach (var kv in infos)
            {
                var c = kv.Value;
                if (c == null || c.gateId != id)
                    continue;
                var hm = HeroMap();
                float d = new Vector2(c.x - hm.x, c.y - hm.y).magnitude;
                MoveHelper.MoveHeroToCoordinates(Game.ZoneScene, c.x, c.y, null, true, null);
                float sec = float.IsNaN(d) ? 6f : Math.Min(25f, d / 250f + 1.5f);
                Log?.LogInfo($"live check: cpjump: flying to gate {id}{Kind(id)} at {c.x},{c.y} from {F(hm.x)},{F(hm.y)} ({F(d)} units, waiting {sec:0.#} s)");
                return sec;
            }
        Log?.LogWarning($"live check: cpjump: no gate {id} on map {MapLooks.CurrentMap}: {Gates()}");
        return 1f;
    }

    internal static void JumpWatch()
    {
        if (jumpLogged || MapLooks.CurrentMap == mapBefore)
            return;
        jumpLogged = true;
        Log?.LogInfo($"live check: cpjump: new map {MapLine()} {Time.unscaledTime - jumpAt:0.#} s after J");
    }

    static long N(Unit u, int key)
    {
        var n = u.GetComponent<NumericComponent>();
        return n != null ? NumericComponentSystem.GetAsLong(n, key) : -1;
    }

    static float Dist(Unit u, Vector2 hm)
    {
        if (u?.GameObject == null)
            return float.NaN;
        var p = ToMap(u.GameObject.transform.position);
        return (p - hm).magnitude;
    }

    static string NameOf(Unit u, out ShipInfo info)
    {
        var sc = u?.GetComponent<ShipComponent>();
        info = sc?.Info;
        return info != null && info.Username != null ? info.Username.Value : null;
    }

    // the aliens by name: count, then up to 6 rows per name (HP / max, shield / max, distance)
    internal static string Aliens(string filter)
    {
        var zone = Game.ZoneScene;
        var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
        var npcs = uc != null ? UnitComponentSystem.GetNPCDict(uc) : null;
        if (npcs == null)
            return "no unit table";
        var hm = HeroMap();
        var by = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        int all = 0;
        foreach (var kv in npcs)
        {
            var u = kv.Value;
            string un = NameOf(u, out _);
            if (un == null || (!string.IsNullOrEmpty(filter) && un.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0))
                continue;
            all++;
            if (!by.TryGetValue(un, out var l))
                by[un] = l = new List<string>();
            if (l.Count < 6)
                l.Add(FormattableString.Invariant($"{u.Id} HP {N(u, 10011)}/{N(u, 10021)} shield {N(u, 10051)}/{N(u, 10061)} at {Dist(u, hm):0}"));
            else
                l.Add(null);
        }
        var sb = new StringBuilder($"{all} aliens{(string.IsNullOrEmpty(filter) ? "" : " named like '" + filter + "'")}");
        foreach (var kv in by)
        {
            var shownRows = kv.Value.FindAll(x => x != null);
            sb.Append($"; '{kv.Key}' x{kv.Value.Count}: {string.Join(" | ", shownRows)}");
        }
        return sb.ToString();
    }

    // the other ships that are not aliens (players: the clan's bots), nearest first
    internal static string Players()
    {
        var zone = Game.ZoneScene;
        var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
        var units = uc?.Units;
        var npcs = uc != null ? UnitComponentSystem.GetNPCDict(uc) : null;
        if (units == null)
            return "no unit table";
        var hero = Hero();
        var hm = HeroMap();
        string myTag = null;
        if (hero != null)
        {
            NameOf(hero, out var hi);
            myTag = hi?.ClanTag?.Value;
        }
        var rows = new List<(float, string)>();
        int same = 0;
        foreach (var kv in units)
        {
            var u = kv.Value;
            if (u == null || (hero != null && u.Id == hero.Id) || (npcs != null && npcs.ContainsKey(kv.Key)))
                continue;
            string un = NameOf(u, out var info);
            if (un == null || info == null)
                continue;
            bool npc = false;
            try { npc = info.IsNpc != null && info.IsNpc.Value; } catch (Exception) { }
            if (npc)
                continue;
            string tag = info.ClanTag?.Value ?? "";
            bool mine = !string.IsNullOrEmpty(myTag) && tag == myTag;
            same += mine ? 1 : 0;
            float d = Dist(u, hm);
            rows.Add((d, FormattableString.Invariant($"'{un}' [{tag}]{(mine ? " SAME CLAN" : "")} HP {N(u, 10011)}/{N(u, 10021)} at {d:0}")));
        }
        rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        var list = rows.ConvertAll(r => r.Item2);
        if (list.Count > 20)
            list = list.GetRange(0, 20);
        return $"{rows.Count} player ships, {same} of the hero's clan [{myTag ?? "-"}]: " + string.Join(" | ", list);
    }
}
