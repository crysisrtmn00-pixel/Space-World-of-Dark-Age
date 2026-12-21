// The Assembly window's Disassembly tab (user report 2026-12-18: «Разборка» showed «Нет предметов»).
// The client lists only upgraded, unequipped items of its 8 Disassembly classes (1.1.120 disassembly): DisassemblyTypeModel.IsVisibleTarget =
// the item has an UpgradableTrait, ItemVo.UpgradeLevel > 0 and !IsEquipped(); UpgradeTypeModel.TargetsLevelSorted / HasTargets filter with
// it, so a pilot who never upgraded anything saw an empty tab. The tab shows an item's returns and fee from its recipe's rows:
// GetIngredients(level - 1, level) takes the RecipeAttributes.Costs rows with level - 1 < Level <= level (CollectSteps; parts of one loot are
// added together, JoinBuildParts); the fee list shows Amount >= 0, the returns Amount < 0 as -Amount. The client's own rows are levels 1..15
// or 1..19 (ABR, Plasmatic Equalization Plates or Neutron Shards back, a credits / uridium fee).
// The panel writes the server's table to BepInEx/openorbit/disassembly.json on PLAY and when settings are saved (worlds.write_disassembly
// <- upgrades.dis_table): {"plain": bool, "classes": {recipe: {"rows": [[level, [[loot, n] ...]] ...], "items": {loot: [[loot, n] ...]},
// "targets": [loot ...]}}}, n < 0 given back, n > 0 the fee. Here:
//   Disassemble.Initialize (postfix; the client builds the Disassembly recipes there): each recipe's Costs become the file's rows (level 0 for
//     never-upgraded items, levels up to the world's top upgrade level) plus a row at Level -1 that holds every loot the tab may show: the
//     recipe model takes its ingredient counters from all rows when it is built (AssemblyModel.WriteIngredients, on the login's recipe
//     list), and GetIngredients throws a NullReferenceException for a part without one (GetLootCount). Level -1 is never inside
//     (level - 1, level] and does not raise MaxTargetLevel (the highest Level). Every row has non-null Parts and SkipCosts (WriteIngredients
//     and CollectSteps read both). The world's extra items (UGS-HP01 with LF-5's class) join the recipe's Targets.
//   DisassemblyTypeModel.IsVisibleTarget (postfix): a never-upgraded item too while "plain" is on (upgradable and unequipped as before).
//   DisassemblyViewSystem.ShowUpgrade (prefix; the tab draws the selected item right after it, and its build button and confirmation use
//     the same rows): the row of the item's level becomes the class row plus the item's own part (half of its Assembly recipe's
//     resources), summed by loot as the server does (upgrades.dis_cost); only loots the recipe model has counters for.
// Without the file (an older panel) nothing changes: the client's own rows and list.
// 2026-12-20 (user, shot 50: «мульти разборка нужна и добавления всех уриковых предметов в разборке»):
//   - every item the shop sells for uridium is in the file's "targets" of a class (upgrades.uri_prices / dis_table): CPUs, robots, ship
//     upgrades, drone / P.E.T. designs, P.E.T. gears ... Most have no UpgradableTrait, so Visible lists a never-upgraded one of the file's
//     targets without it (the client's IsMaxLevel / IsMinLevel / FilterEmptyEquippedAndUnupgraded read the trait null-safely: checked in
//     the 1.1.121 disassembly). "plain_only" items (cannons / MR shields / Erebus: their upgrade class has no Disassembly class) are not
//     listed once upgraded, as the server refuses them then.
//   - «Разобрать все (N)»: a copy of the tab's Disassemble button (View.DisassembleButton, the client's HandleBuildClicked listener at
//     +0x10c) above it, shown while N >= 2 items of the selected kind at the selected item's level are listed (the type model's targets
//     that IsVisibleTarget passes). First click arms it («Подтвердить: N шт.» for 4 s), the second sends LegacyModule
//     DISA|<recipe>|<itemId>|<N> (server: upgrades.Upgrade.disassemble_many, one request, the returns x the items taken). The client's
//     own one-item button and its confirmation stay as they were.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using BepInEx;
using DarkOrbit;
using HarmonyLib;

namespace OpenOrbit;

static class DisassemblyTab
{
    internal static BepInEx.Logging.ManualLogSource Log;

    sealed class Cls
    {
        public readonly SortedDictionary<int, List<(string loot, long n)>> Rows = new();
        public readonly Dictionary<string, List<(string loot, long n)>> Items = new(StringComparer.Ordinal);
        public readonly List<string> Targets = new();
        public readonly HashSet<string> PlainOnly = new(StringComparer.Ordinal);
    }

    static readonly Dictionary<string, Cls> classes = new(StringComparer.Ordinal);
    static readonly Dictionary<string, RecipeAttributes> known = new(StringComparer.Ordinal);    // Disassemble.Initialize's recipes
    static readonly HashSet<string> allowed = new(StringComparer.Ordinal);     // the items of the file's classes (not the Xeno Resonator's recipe)
    static readonly HashSet<string> added = new(StringComparer.Ordinal);       // the file's targets (extra items, uridium items: 2026-12-20)
    static readonly HashSet<string> plainOnly = new(StringComparer.Ordinal);   // listed only while never upgraded
    static bool plain, loaded;
    static string path;
    static DateTime stamp = DateTime.MinValue;
    static long lastCheck;
    static int built, selected, missing;
    static string last = "-";
    static readonly HashSet<string> warned = new(StringComparer.Ordinal);

    internal static void Apply(Harmony h)
    {
        path = Path.Combine(Paths.BepInExRootPath, "openorbit", "disassembly.json");
        MethodBase init = AccessTools.Method(typeof(Disassemble), nameof(Disassemble.Initialize)),
            visible = AccessTools.Method(typeof(DisassemblyTypeModel), nameof(DisassemblyTypeModel.IsVisibleTarget)),
            show = AccessTools.Method(typeof(DisassemblyViewSystem), nameof(DisassemblyViewSystem.ShowUpgrade));
        Plugin.Find(init, visible, show);
        h.Patch(init, postfix: new HarmonyMethod(typeof(DisassemblyTab), nameof(Installed)));
        h.Patch(visible, postfix: new HarmonyMethod(typeof(DisassemblyTab), nameof(Visible)));
        h.Patch(show, prefix: new HarmonyMethod(typeof(DisassemblyTab), nameof(Select)),
            postfix: new HarmonyMethod(typeof(DisassemblyTab), nameof(Shown)));
    }

    static void Warn(string key, string text)
    {
        if (warned.Add(key))
            Log?.LogWarning("disassembly: " + text);
    }

    // the recipes the client built: the file's rows into them
    static void Installed(Il2CppSystem.Collections.Generic.Dictionary<string, Item> items)
    {
        try
        {
            foreach (var kv in items)
                if (kv.Key != null && kv.Key.StartsWith("disassemble_", StringComparison.Ordinal) &&
                    kv.Value?.Attributes?.TryCast<RecipeAttributes>() is RecipeAttributes a)
                    known[kv.Key] = a;
            Read(true);
            Log?.LogInfo($"disassembly: {built} of {known.Count} recipes with the server's rows ({(loaded ? "file read" : "no file: the client's own")}), " +
                         $"never-upgraded items {(plain ? "listed" : "not listed")}");
        }
        catch (Exception e)
        {
            Warn("init", "rows not set: " + e.Message);
        }
    }

    // the file again when it changed (settings saved while the game runs); at most once a second
    internal static void Read(bool now = false)
    {
        long t = Environment.TickCount64;
        if (!now && t - lastCheck < 1000)
            return;
        lastCheck = t;
        var at = path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        if (at == stamp && !now)
            return;
        stamp = at;
        classes.Clear();
        plain = loaded = false;
        if (at != DateTime.MinValue)
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                plain = root.TryGetProperty("plain", out var p) && p.ValueKind == JsonValueKind.True;
                if (root.TryGetProperty("classes", out var cs) && cs.ValueKind == JsonValueKind.Object)
                    foreach (var c in cs.EnumerateObject())
                    {
                        var x = new Cls();
                        if (c.Value.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array)
                            foreach (var r in rows.EnumerateArray())
                                if (r.ValueKind == JsonValueKind.Array && r.GetArrayLength() >= 2 && r[0].TryGetInt32(out int lv))
                                    x.Rows[lv] = Parts(r[1]);
                        if (c.Value.TryGetProperty("items", out var its) && its.ValueKind == JsonValueKind.Object)
                            foreach (var it in its.EnumerateObject())
                                x.Items[it.Name] = Parts(it.Value);
                        if (c.Value.TryGetProperty("targets", out var tg) && tg.ValueKind == JsonValueKind.Array)
                            foreach (var s in tg.EnumerateArray())
                                if (s.ValueKind == JsonValueKind.String)
                                    x.Targets.Add(s.GetString());
                        if (c.Value.TryGetProperty("plain_only", out var po) && po.ValueKind == JsonValueKind.Array)
                            foreach (var s in po.EnumerateArray())
                                if (s.ValueKind == JsonValueKind.String)
                                    x.PlainOnly.Add(s.GetString());
                        classes[c.Name] = x;
                    }
                loaded = true;
            }
            catch (Exception e)
            {
                classes.Clear();
                plain = loaded = false;
                Warn("read", "disassembly.json not read: " + e.Message);
            }
        built = 0;
        allowed.Clear();
        added.Clear();
        plainOnly.Clear();
        foreach (var c in classes.Values)
        {
            foreach (string l in c.Targets)
                added.Add(l);
            foreach (string l in c.PlainOnly)
                plainOnly.Add(l);
        }
        foreach (var kv in known)
            if (Build(kv.Key, kv.Value))
                built++;
    }

    static List<(string, long)> Parts(JsonElement e)
    {
        var list = new List<(string, long)>();
        if (e.ValueKind == JsonValueKind.Array)
            foreach (var p in e.EnumerateArray())
                if (p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 2 && p[0].ValueKind == JsonValueKind.String && p[1].TryGetInt64(out long n))
                    list.Add((p[0].GetString(), n));
        return list;
    }

    // a recipe's rows from the file: its levels in order, then the Level -1 row with every loot the tab may show
    static bool Build(string recipe, RecipeAttributes a)
    {
        if (a?.Costs == null || !classes.TryGetValue(recipe, out var c) || c.Rows.Count == 0)
            return false;
        var costs = a.Costs;
        var all = new List<string> { "currency_credits", "currency_uridium" };
        void Add(List<(string loot, long n)> parts)
        {
            foreach (var (l, _) in parts)
                if (!string.IsNullOrEmpty(l) && !all.Contains(l))
                    all.Add(l);
        }
        int i = 0;
        foreach (var kv in c.Rows)
        {
            Add(kv.Value);
            Row(costs, i++, kv.Key, Il2Parts(kv.Value, null));
        }
        foreach (var p in c.Items.Values)
            Add(p);
        var every = new Il2CppSystem.Collections.Generic.List<BuildPart>();
        foreach (string l in all)
            every.Add(Part(l, 1));
        Row(costs, i++, -1, every);
        while (costs.Count > i)
            costs.RemoveAt(costs.Count - 1);
        if (c.Targets.Count > 0)
        {
            var tg = a.Targets;
            if (tg == null)
            {
                tg = new Il2CppSystem.Collections.Generic.List<string>();
                GcSafe.SetField(a, nameof(RecipeAttributes.Targets), tg);      // with the GC's write barrier (GcSafe.cs)
            }
            foreach (string l in c.Targets)
                if (!string.IsNullOrEmpty(l) && !tg.Contains(l))
                    tg.Add(l);
        }
        if (a.Targets != null)
            foreach (string l in a.Targets)
                if (l != null)
                    allowed.Add(l);
        return true;
    }

    static void Row(Il2CppSystem.Collections.Generic.List<RecipeCosts> costs, int i, int level, Il2CppSystem.Collections.Generic.List<BuildPart> parts)
    {
        RecipeCosts r = i < costs.Count ? costs[i] : null;
        if (r == null)
        {
            r = new RecipeCosts();
            if (i < costs.Count)
                costs[i] = r;
            else
                costs.Add(r);
        }
        r.Level = level;
        r.BuildTimeSec = 0;
        GcSafe.SetField(r, nameof(RecipeCosts.Parts), parts);
        if (r.SkipCosts == null)
            GcSafe.SetField(r, nameof(RecipeCosts.SkipCosts), new Il2CppSystem.Collections.Generic.List<BuildPart>());
    }

    // class row + the item's own part, summed by loot (upgrades.dis_cost); zero totals left out (the fee list would show "0")
    static List<(string loot, long n)> Merge(List<(string loot, long n)> row, List<(string loot, long n)> own)
    {
        var order = new List<string>();
        var sum = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var src in new[] { row, own })
            if (src != null)
                foreach (var (l, n) in src)
                {
                    if (!sum.ContainsKey(l))
                    {
                        order.Add(l);
                        sum[l] = 0;
                    }
                    sum[l] += n;
                }
        var out_ = new List<(string, long)>();
        foreach (string l in order)
            if (sum[l] != 0)
                out_.Add((l, sum[l]));
        return out_;
    }

    // the client's parts hold an int: amounts beyond it are drawn at the limit (the server gives the real amount)
    static Il2CppSystem.Collections.Generic.List<BuildPart> Il2Parts(List<(string loot, long n)> parts, HashSet<string> counted)
    {
        var list = new Il2CppSystem.Collections.Generic.List<BuildPart>();
        foreach (var (l, n) in parts)
            if (n != 0 && (counted == null || counted.Contains(l)))
                list.Add(Part(l, (int)Math.Max(-int.MaxValue, Math.Min(int.MaxValue, n))));
        return list;
    }

    static BuildPart Part(string loot, int n)
    {
        var p = new BuildPart();
        GcSafe.SetField(p, nameof(BuildPart.LootID), loot);        // the new string with the GC's write barrier (GcSafe.cs)
        p.Ammount = n;
        return p;
    }

    // a never-upgraded item is listed too (still an upgradable, unequipped one)
    static void Visible(UpgradeRecipeItemPair __0, ref bool __result)
    {
        try
        {
            Read();
            if (__result)
            {
                // an upgraded cannon / MR shield / Erebus: the server takes it apart only while never upgraded (upgrades.dis_home)
                if (__0?.Item != null && __0.Item.UpgradeLevel > 0 && plainOnly.Contains(__0.Item.LootID ?? ""))
                    __result = false;
                return;
            }
            if (!plain || __0 == null)
                return;
            var item = __0.Item;
            if (item == null || item.UpgradeLevel > 0 || !allowed.Contains(item.LootID ?? "") || item.IsEquipped())
                return;
            // the uridium items (CPUs, designs, P.E.T. gears ...) have no UpgradableTrait: the file's targets are listed without it
            if (!added.Contains(item.LootID ?? "") && item.Item?.Traits?.GetTraitByType("upgradable")?.TryCast<UpgradableTrait>() == null)
                return;
            __result = true;
        }
        catch (Exception e)
        {
            Warn("visible", "list check: " + e.Message);
        }
    }

    // the selected item's row: the class row plus its own part
    static void Select(UpgradeRecipeItemPair __1, DisassemblyRecipeModel __2)
    {
        try
        {
            Read();
            var item = __1?.Item;
            string recipe = __2?.LootId;
            if (item == null || recipe == null || !classes.TryGetValue(recipe, out var c))
                return;
            int lv = item.UpgradeLevel;
            var costs = __2.Attribute?.Costs;
            if (costs == null || !c.Rows.TryGetValue(lv, out var cls))
                return;
            RecipeCosts row = null;
            foreach (var r in costs)
                if (r != null && r.Level == lv)
                {
                    row = r;
                    break;
                }
            if (row == null)
                return;
            c.Items.TryGetValue(item.LootID ?? "", out var own);
            var merged = Merge(cls, own);
            var have = new HashSet<string>(StringComparer.Ordinal);
            var ing = __2.Ingredients;
            if (ing != null)
                foreach (var x in ing)
                    if (x?.LootId != null)
                        have.Add(x.LootId);
            foreach (var (l, _) in merged)
                if (!have.Contains(l))
                {
                    missing++;
                    Warn("count " + recipe + " " + l, $"{recipe} has no counter for {l} (the recipe list came before the file): not drawn, the server still gives it");
                }
            GcSafe.SetField(row, nameof(RecipeCosts.Parts), Il2Parts(merged, have));
            selected++;
            last = $"{item.LootID} id {item.ID} level {lv}: {string.Join(", ", merged.ConvertAll(x => x.loot + " " + x.n))}";
        }
        catch (Exception e)
        {
            Warn("select", "selected item's row: " + e.Message);
        }
    }

    // ------------------------------------------------------------ «Разобрать все (N)» (2026-12-20)
    const string ALL_BUTTON = "OpenOrbitDisassembleAll";
    const float ARM_SECONDS = 4f;
    static DisassemblyView view;
    static string allRecipe, allLoot;
    static long allItem;
    static int allLevel, allCount, allSent;
    static float armedUntil = -1f;
    static bool allMade;

    // after the client drew the selected item: remember it and count its kind at its level in the list
    static void Shown(DisassemblyView __0, UpgradeRecipeItemPair __1, DisassemblyRecipeModel __2)
    {
        try
        {
            view = __0;
            var item = __1?.Item;
            string recipe = __2?.LootId;
            int n = 0;
            if (item != null && recipe != null && classes.ContainsKey(recipe))
            {
                var model = __0?._selectedUpgradeTypeVo?.TryCast<DisassemblyTypeModel>();
                var targets = model?.Targets;
                if (targets != null)
                    foreach (var pair in targets)
                    {
                        var it = pair?.Item;
                        if (it != null && it.LootID == item.LootID && it.UpgradeLevel == item.UpgradeLevel && model.IsVisibleTarget(pair))
                            n++;
                    }
            }
            if (recipe != allRecipe || item == null || item.ID != allItem || n != allCount)
                armedUntil = -1f;
            allRecipe = recipe;
            allLoot = item?.LootID;
            allItem = item?.ID ?? 0;
            allLevel = item?.UpgradeLevel ?? 0;
            allCount = n;
            Refresh();
        }
        catch (Exception e)
        {
            Warn("all shown", "Disassemble all: " + e.Message);
        }
    }

    // the button (made once per window, a copy of the client's Disassemble button one button height above it), its label and visibility
    internal static void Refresh()
    {
        var v = view;
        if (v == null || v.WasCollected)
            return;
        var src = v.View?.DisassembleButton;
        if (src == null || src.WasCollected)
            return;
        var parent = src.transform.parent;
        var found = parent.Find(ALL_BUTTON);
        UnityEngine.UI.Button btn = found != null ? found.GetComponent<UnityEngine.UI.Button>() : null;
        if (btn == null)
        {
            var go = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
            go.name = ALL_BUTTON;
            foreach (var l in go.GetComponentsInChildren<EventTriggerListener>(true))   // not the client's HandleBuildClicked (UIHelper.AddListener)
                UnityEngine.Object.Destroy(l);
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.ignoreLayout = true;
            btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            btn.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)Clicked);
            var label = go.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (label != null)
            {
                float size = label.fontSize > 1f ? label.fontSize : 18f;
                label.enableWordWrapping = false;
                label.fontSizeMax = size;
                label.fontSizeMin = size * 0.55f;
                label.enableAutoSizing = true;
            }
            if (!allMade)
            {
                allMade = true;
                Log?.LogInfo("disassembly: «Disassemble all» button made above the Disassemble button");
            }
        }
        var rt = btn.GetComponent<UnityEngine.RectTransform>();
        var sr = src.GetComponent<UnityEngine.RectTransform>();
        rt.anchorMin = sr.anchorMin;
        rt.anchorMax = sr.anchorMax;
        rt.pivot = sr.pivot;
        rt.sizeDelta = sr.sizeDelta;
        rt.localScale = sr.localScale;
        rt.anchoredPosition = new UnityEngine.Vector2(sr.anchoredPosition.x, sr.anchoredPosition.y + sr.rect.height + 8f);
        bool show = allCount >= 2 && src.gameObject.activeSelf && src.interactable && v.IsShow;
        if (btn.gameObject.activeSelf != show)
            btn.gameObject.SetActive(show);
        btn.interactable = true;
        var text = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        bool armed = armedUntil > UnityEngine.Time.unscaledTime;
        string want = armed ? Lang.F("Confirm: {0} items", "Подтвердить: {0} шт.", allCount)
                            : Lang.F("Disassemble all ({0})", "Разобрать все ({0})", allCount);
        if (text != null && text.text != want)
            text.text = want;
    }

    static void Clicked()
    {
        try
        {
            if (allCount < 2 || string.IsNullOrEmpty(allRecipe) || allItem == 0)
                return;
            float now = UnityEngine.Time.unscaledTime;
            if (armedUntil <= now)
            {
                armedUntil = now + ARM_SECONDS;          // first click: asks to confirm
                Refresh();
                return;
            }
            armedUntil = -1f;
            var parts = new Il2CppSystem.Collections.Generic.List<string>();
            parts.Add("DISA");
            parts.Add(allRecipe);
            parts.Add(allItem.ToString(System.Globalization.CultureInfo.InvariantCulture));
            parts.Add(allCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
            NetConnectionHelper.SendLegacyModule(parts);
            allSent++;
            Log?.LogInfo($"disassembly: all {allCount} x {allLoot} level {allLevel} sent (DISA, item {allItem})");
            allCount = 0;                                  // hidden until the list is drawn again (the removed items redraw it)
            Refresh();
        }
        catch (Exception e)
        {
            Warn("all click", "Disassemble all: " + e.Message);
        }
    }

    // every frame (DisassemblyAllWatcher): the confirmation runs out, the button follows the client's Disassemble button
    internal static float lastRefresh;
    internal static void Tick()
    {
        if (view == null)
            return;
        float now = UnityEngine.Time.unscaledTime;
        if (now - lastRefresh < 0.25f)
            return;
        lastRefresh = now;
        try
        {
            if (view.WasCollected)
            {
                view = null;
                return;
            }
            Refresh();
        }
        catch (Exception e)
        {
            Warn("all tick", "Disassemble all: " + e.Message);
        }
    }

    // LiveCheck
    internal static string Report()
    {
        var sb = new List<string>();
        foreach (var kv in known)
        {
            int rows = kv.Value?.Costs?.Count ?? 0, lo = int.MaxValue, hi = int.MinValue;
            if (kv.Value?.Costs != null)
                foreach (var r in kv.Value.Costs)
                    if (r != null)
                    {
                        lo = Math.Min(lo, r.Level);
                        hi = Math.Max(hi, r.Level);
                    }
            sb.Add($"{kv.Key.Replace("disassemble_disassemble-", "")}: {rows} rows {(rows > 0 ? lo + ".." + hi : "-")}, {kv.Value?.Targets?.Count ?? 0} targets");
        }
        return $"file {(loaded ? "read" : "missing")}, plain {plain}, {built}/{known.Count} recipes built, {added.Count} added targets, " +
               $"all: {allCount} x {allLoot} level {allLevel} (sent {allSent}), selections {selected}, missing counters {missing}, " +
               $"last: {last}; {string.Join("; ", sb)}";
    }
}

// the «Разобрать все» button's clock (Disassembly.cs, 2026-12-20): 4 times a second while the Disassembly tab was drawn
public class DisassemblyAllWatcher : UnityEngine.MonoBehaviour
{
    public DisassemblyAllWatcher(IntPtr p) : base(p) { }

    void Update() => DisassemblyTab.Tick();
}
