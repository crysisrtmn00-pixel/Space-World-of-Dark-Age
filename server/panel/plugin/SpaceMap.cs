// The custom maps on the galaxy map window (UISpaceMap, "Star system"; user request 2026-11-09). The window's map hexes are a fixed prefab:
// buttons named by map id under View.ConnectionDiagramTransform (60x54, large maps 96x84; coordinates about x -338..338, y -201..201, y up), and
// the lines between them are one baked picture (mapLines). Each custom map with a 'galaxy' position (custom_maps.json -> the panel's
// BepInEx/openorbit/custom_maps.json) gets a smaller hexagon (40x36, its picture hex_<file>.png made by tools/map_backgrounds) with its name, and a
// line to each map of its entries ('links'). Only a picture: no button (the custom maps are not jump CPU targets: combat_items.jcpu_list).
// Everything sits in one object (openorbit_custom) under the diagram, first among its children: below the client's hexes.
// The maps' aliens (user request 2026-12-19 «в звёздной системе на новые карты сделай, если нажать, то можно увидеть состав NPC на картах»):
// the client's own hexes get the map tooltip (UISpaceMapSystem.CreatSpaceMapInfo: ToolTipComponentSystem.ShowTooltipMapOnMouse(ToolCom,
// hex, map id) = pointer enter/exit of an EventTriggerListener -> ToolTipMap.SetData), which lists the NPCs of the client's own
// spacemap-config.xml (35 standard maps, names only, not the world's changes); the custom hexes had none. Now the custom hexes take the
// same tooltip (their Image a raycast target, the listener set again on every build of the window), and after ToolTipMap.SetData the NPC
// rows of every map are the world's own (BepInEx/openorbit/map_npcs.json, panel worlds.write_map_npcs: the aliens the server spawns there,
// with the save's counts): each alien by the name the game shows above it in space, "x<count>"; a map without aliens says so (in the
// client's language). A custom map's tooltip shows its own picture (MapLooks) and level instead of those of the client map id it sits on.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class SpaceMap
{
    const string ROOT = "openorbit_custom";
    static readonly Vector2 HEX = new(40f, 36f);
    static readonly Color LINE = new(0.30f, 0.82f, 1f, 0.9f);
    const float LINE_WIDTH = 1.5f;

    class Node
    {
        public int Id, Level;
        public string Name, Hex;
        public Vector2 Pos;
        public List<int> Links = new();
    }

    class Npc
    {
        public int Id, Count;
        public string Name;
    }

    internal static BepInEx.Logging.ManualLogSource Log;
    static readonly List<Node> nodes = new();
    static string folder;

    internal static void Apply(Harmony h)
    {
        folder = Path.Combine(Paths.BepInExRootPath, "openorbit");
        Read();
        MethodBase create = AccessTools.Method(typeof(UISpaceMapSystem), nameof(UISpaceMapSystem.CreatSpaceMapInfo), new[] { typeof(UISpaceMap) }),
            show = AccessTools.Method(typeof(UISpaceMapSystem), nameof(UISpaceMapSystem.ShowWindow)),
            tip = AccessTools.Method(typeof(ToolTipMap), nameof(ToolTipMap.SetData), new[] { typeof(string) });
        Plugin.Find(create, show, tip);
        h.Patch(create, postfix: new HarmonyMethod(typeof(SpaceMap), nameof(After)));
        h.Patch(show, postfix: new HarmonyMethod(typeof(SpaceMap), nameof(After)));
        h.Patch(tip, postfix: new HarmonyMethod(typeof(SpaceMap), nameof(AfterTooltip)));
    }

    static void Read()
    {
        string p = Path.Combine(folder, "custom_maps.json");
        if (!File.Exists(p))
            return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            foreach (var m in doc.RootElement.EnumerateObject())
            {
                if (!int.TryParse(m.Name, out int id) || !m.Value.TryGetProperty("galaxy", out var g) || g.GetArrayLength() != 2)
                    continue;
                var n = new Node { Id = id, Pos = new Vector2(g[0].GetSingle(), g[1].GetSingle()) };
                n.Name = m.Value.TryGetProperty("name", out var a) ? a.GetString() : id.ToString();
                if (m.Value.TryGetProperty("hex", out var x) && x.ValueKind == JsonValueKind.String)
                    n.Hex = x.GetString();
                if (m.Value.TryGetProperty("level", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int lv))
                    n.Level = lv;
                if (m.Value.TryGetProperty("links", out var l) && l.ValueKind == JsonValueKind.Array)
                    foreach (var t in l.EnumerateArray())
                        n.Links.Add(t.GetInt32());
                nodes.Add(n);
            }
        }
        catch (Exception e)
        {
            Log.LogWarning("yıldız haritası: custom_maps.json okunamadı: " + e.Message);
        }
    }

    static void After(UISpaceMap self)
    {
        try
        {
            var diagram = self?.View?.ConnectionDiagramTransform;
            if (diagram == null || nodes.Count == 0)
                return;
            var root = diagram.Find(ROOT);
            if (root == null)
            {
                Draw(diagram);
                root = diagram.Find(ROOT);
            }
            Tooltips(self, root);
        }
        catch (Exception e)
        {
            Log.LogError("yıldız haritası: " + e);
        }
    }

    // the client's own map tooltip on each custom hex, as CreatSpaceMapInfo sets it on its hexes; set again on every build of the window
    // (the listener's delegates are replaced, not added: ShowTooltipMapOnMouse assigns them), so it always holds this window's ToolCom
    static void Tooltips(UISpaceMap self, Transform root)
    {
        var tc = self.ToolCom;
        var hexes = root?.Find("hexes");
        if (tc == null || hexes == null)
            return;
        int n = 0;
        foreach (var node in nodes)
        {
            var go = hexes.Find("map_" + node.Id)?.gameObject;
            if (go == null)
                continue;
            ToolTipComponentSystem.ShowTooltipMapOnMouse(tc, go, node.Id.ToString(CultureInfo.InvariantCulture));
            n++;
        }
        if (!tipsLogged)
        {
            tipsLogged = true;
            Log.LogInfo($"yıldız haritası: {n} özel haritada araç ipucu (NPC listesi)");
        }
    }

    static bool tipsLogged;

    static void Draw(Transform diagram)
    {
        var root = Rect(ROOT, diagram);
        root.SetAsFirstSibling();
        var lines = Rect("lines", root);
        var hexes = Rect("hexes", root);
        var pos = new Dictionary<int, Vector2>();
        foreach (var n in nodes)
            pos[n.Id] = n.Pos;
        GameObject textTemplate = null;
        for (int i = 0; i < diagram.childCount && textTemplate == null; i++)
        {
            var c = diagram.GetChild(i);
            if (int.TryParse(c.name, out int id))
            {
                pos.TryAdd(id, c.TryCast<RectTransform>()?.anchoredPosition ?? Vector2.zero);
                textTemplate = c.Find("Text")?.gameObject;
            }
        }
        for (int i = 0; i < diagram.childCount; i++)            // every client hex position (the loop above stops at the first text)
        {
            var c = diagram.GetChild(i);
            if (int.TryParse(c.name, out int id) && c.TryCast<RectTransform>() is RectTransform rt)
                pos.TryAdd(id, rt.anchoredPosition);
        }
        int drawn = 0;
        foreach (var n in nodes)
        {
            foreach (var l in n.Links)
                if (pos.TryGetValue(l, out var from))
                    Line(lines, from, n.Pos);
            Hexagon(hexes, n, textTemplate);
            drawn++;
        }
        Log.LogInfo($"yıldız haritası: {drawn} özel harita çizildi");
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    static void Line(RectTransform parent, Vector2 a, Vector2 b)
    {
        var rt = Rect("line", parent);
        var d = b - a;
        rt.anchoredPosition = (a + b) / 2f;
        rt.sizeDelta = new Vector2(d.magnitude, LINE_WIDTH);
        rt.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = LINE;
        img.raycastTarget = false;
    }

    static void Hexagon(RectTransform parent, Node n, GameObject textTemplate)
    {
        var rt = Rect("map_" + n.Id, parent);
        rt.anchoredPosition = n.Pos;
        rt.sizeDelta = HEX;
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = true;                 // the map tooltip's pointer enter / exit (Tooltips); the name text stays no target
        img.preserveAspect = true;
        var s = Sprite(n.Hex);
        if (s != null)
            img.sprite = s;
        else
            img.color = new Color(0.1f, 0.25f, 0.35f, 0.9f);
        if (textTemplate == null)
            return;
        var t = UnityEngine.Object.Instantiate(textTemplate, rt, false);
        t.name = "Text";
        var trt = t.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.pivot = new Vector2(0.5f, 0.5f);
        trt.offsetMin = new Vector2(2, 1);
        trt.offsetMax = new Vector2(-2, -1);
        var tmp = t.GetComponent<TextMeshProUGUI>();
        if (tmp == null)
            return;
        tmp.text = Label(n.Name);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 4.5f;
        tmp.fontSizeMax = 7.5f;
        tmp.raycastTarget = false;
    }

    // "Frost World EIC" -> "Frost World\nEIC": the company or the A/B on its own line
    static string Label(string name)
    {
        int i = name.LastIndexOf(' ');
        return i > 0 && name.Length > 9 ? name.Substring(0, i) + "\n" + name.Substring(i + 1) : name;
    }

    // one sprite per picture for the whole session: the star map window is built again on every opening, and a new 2048x1276 RGBA texture
    // per custom map each time (never unloaded: DontUnloadUnusedAsset) used ~190 MB per opening until the 32-bit client crashed with an
    // access violation in UnityPlayer.dll (user report 2026-11-15, after ~3 hours)
    static readonly Dictionary<string, Sprite> sprites = new();

    static Sprite Sprite(string file)
    {
        if (string.IsNullOrEmpty(file))
            return null;
        if (sprites.TryGetValue(file, out var cached) && cached != null)
            return cached;
        string p = Path.Combine(folder, "backgrounds", file);
        if (!File.Exists(p))
            return null;
        var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (!ImageConversion.LoadImage(t, (Il2CppStructArray<byte>)File.ReadAllBytes(p), true))
        {
            UnityEngine.Object.Destroy(t);
            return null;
        }
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.hideFlags = HideFlags.DontUnloadUnusedAsset;
        var s = UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        sprites[file] = s;
        return s;
    }

    // ---- the map tooltip (ToolTipMap.SetData(mapName), for the client's hexes and ours): the world's aliens, a custom map's picture and level
    static void AfterTooltip(ToolTipMap __instance, string __0)
    {
        try
        {
            if (__instance == null || !int.TryParse(__0, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            LastTip = __instance;
            LastTipMap = id;
            Node node = null;
            foreach (var n in nodes)
                if (n.Id == id)
                    node = n;
            if (node != null)
                CustomLook(__instance, node);
            var all = Npcs();
            if (all == null)
                return;                         // no list from the panel (an older panel): the client's own rows stay
            all.TryGetValue(id, out var list);  // a map the world has no list for: the server spawns no aliens there
            var t = __instance._npcText;
            if (t == null)
                return;
            string text = t.text ?? "", header = Text("ttip_map_npc_info", Category.None);
            int at = string.IsNullOrEmpty(header) ? -1 : text.LastIndexOf(header, StringComparison.Ordinal);
            string before = at >= 0 ? text.Substring(0, at) : text.Length > 0 ? text + "\n" : "";
            string rows = Rows(header, list, t.richText, out bool flow);
            if (flow && !t.enableWordWrapping)
                t.enableWordWrapping = true;    // the long list wraps inside the tooltip's 330 px
            t.text = before + rows;
            if (logged.Add(id))                 // the first showing of each map (a custom map's picture is read then, once per game)
                Log.LogInfo($"yıldız haritası: harita {id} araç ipucu: {list?.Count ?? 0} NPC türü" + (node != null ? " (özel harita)" : "") +
                            $", {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
        }
        catch (Exception e)
        {
            if (logged.Add(int.MinValue))
                Log.LogError("yıldız haritası araç ipucu: " + e);
        }
    }

    static readonly HashSet<int> logged = new();
    internal static ToolTipMap LastTip;     // LiveCheck "starmap": the tooltip shown last and its map
    internal static int LastTipMap;
    internal static IEnumerable<int> CustomIds() { foreach (var n in nodes) yield return n.Id; }

    const int ONE_PER_LINE = 14;            // more kinds (4-5 of Dark Age: 65) run on in one wrapped paragraph: the tooltip stays on the screen

    // the client's own layout of the rows: the header, then "\n  " + name per NPC; here with the count; kinds with the same shown name as one
    static string Rows(string header, List<Npc> list, bool tags, out bool flow)
    {
        flow = false;
        var b = new StringBuilder(string.IsNullOrEmpty(header) ? Lang.L("NPCs on this map:", "NPC на карте:") : header);
        var shown = new List<(string name, int count)>();
        foreach (var n in list ?? new List<Npc>())
        {
            string name = NpcName(n);
            int i = shown.FindIndex(x => x.name == name);
            if (i >= 0)
                shown[i] = (name, shown[i].count + n.Count);
            else
                shown.Add((name, n.Count));
        }
        if (shown.Count == 0)
        {
            b.Append("\n  ").Append(Lang.L("no aliens", "пришельцев нет"));
            return b.ToString();
        }
        flow = shown.Count > ONE_PER_LINE;
        if (flow)
            b.Append("\n  ");
        for (int i = 0; i < shown.Count; i++)
        {
            string row = shown[i].name + " x" + shown[i].count.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
            if (flow)
                b.Append(i > 0 ? ", " : "").Append(tags ? "<nobr>" + row + "</nobr>" : row);    // a row is not split between two lines
            else
                b.Append("\n  ").Append(row);
        }
        return b.ToString();
    }

    // the name the game shows above the alien in space (the server's, from the panel); without one the client's own name of its npc id
    // (spacemap-config's rows: npc_name_<id>, Resource_constants). Not the client's name first: some of its ids are other aliens here
    // (228 Synk = this game's Iceterion, 220 Plutus Turret = Plutus Beacon), and its alien names are English in nearly every language
    static string NpcName(Npc n)
    {
        if (!string.IsNullOrEmpty(n.Name))
            return n.Name;
        if (n.Id > 0)
        {
            string key = "npc_name_" + n.Id.ToString(CultureInfo.InvariantCulture), s = null;
            try
            {
                if (LocalizationManager.HasTranslation(key, Category.Resource_constants))
                    s = LocalizationManager.GetTextById(key, Category.Resource_constants);
            }
            catch (Exception)
            {
            }
            if (!string.IsNullOrWhiteSpace(s) && s != key)
                return s.Trim();
        }
        return "?";
    }

    static string Text(string key, Category c)
    {
        try
        {
            string s = LocalizationManager.GetTextById(key, c);
            return string.IsNullOrEmpty(s) || s == key ? null : s;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // a custom map: its own picture instead of the minimap of the client map id it sits on, and its own level (the client shows the level
    // row only to a pilot below it: Hero.Level < level, as SetData does with the client map's level)
    static void CustomLook(ToolTipMap tip, Node node)
    {
        var img = tip._mapImg;
        var s = MapLooks.PictureSprite(node.Id);
        if (img != null && s != null)
        {
            img.sprite = s;
            img.color = Color.white;
        }
        var lv = tip._levelLimit;
        if (lv == null)
            return;
        bool show = node.Level > 0 && Hero.Level < node.Level;
        if (show)
        {
            string f = Text("ttip_level", Category.None);
            string n = node.Level.ToString(CultureInfo.InvariantCulture);
            lv.text = f != null && f.Contains("%COUNT%") ? f.Replace("%COUNT%", n) : Lang.F("Level: {0}", "Уровень: {0}", n);
        }
        if (lv.gameObject.activeSelf != show)
            lv.gameObject.SetActive(show);
    }

    // BepInEx/openorbit/map_npcs.json {"<map id>": [{"id", "name", "count"}]} (panel worlds.write_map_npcs on PLAY), read again when it changes
    static Dictionary<int, List<Npc>> npcs;
    static DateTime npcsTime;
    static float npcsAt = -100f;

    static Dictionary<int, List<Npc>> Npcs()
    {
        float now = Time.unscaledTime;
        if (npcs != null && now - npcsAt < 2f && now >= npcsAt)
            return npcs;
        npcsAt = now;
        string p = Path.Combine(folder, "map_npcs.json");
        try
        {
            if (!File.Exists(p))
                return npcs = null;
            var t = File.GetLastWriteTimeUtc(p);
            if (npcs != null && t == npcsTime)
                return npcs;
            var d = new Dictionary<int, List<Npc>>();
            using (var doc = JsonDocument.Parse(File.ReadAllText(p)))
                foreach (var m in doc.RootElement.EnumerateObject())
                {
                    if (!int.TryParse(m.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || m.Value.ValueKind != JsonValueKind.Array)
                        continue;
                    var list = new List<Npc>();
                    foreach (var e in m.Value.EnumerateArray())
                    {
                        if (e.ValueKind != JsonValueKind.Object)
                            continue;
                        var n = new Npc();
                        if (e.TryGetProperty("id", out var a) && a.ValueKind == JsonValueKind.Number)
                            a.TryGetInt32(out n.Id);
                        if (e.TryGetProperty("count", out var c) && c.ValueKind == JsonValueKind.Number)
                            c.TryGetInt32(out n.Count);
                        if (e.TryGetProperty("name", out var s) && s.ValueKind == JsonValueKind.String)
                            n.Name = s.GetString();
                        if (n.Count > 0)
                            list.Add(n);
                    }
                    d[id] = list;
                }
            npcs = d;
            npcsTime = t;
            Log.LogInfo($"yıldız haritası: {d.Count} haritanın NPC listesi okundu");
        }
        catch (Exception e)
        {
            Log.LogWarning("yıldız haritası: map_npcs.json okunamadı: " + e.Message);
        }
        return npcs;
    }
}
