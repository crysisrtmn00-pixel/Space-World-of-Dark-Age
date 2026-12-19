// Astral Ascension window, BOUNTY tab (user report 2026-12-17, screenshots with "фикс": the tab said "Сейчас награды недоступны." whenever
// no pick 1 of 3 was waiting, i.e. nearly always). The client fills the tab only from a pick: RogueLiteSelectRewardCommand ->
// RogueLiteComponentSystem.UpdateRewards fills RogueLiteComponent.RewardList, opens the window on this tab and publishes BountyRewardChanged.
// The tab's toggle handler (UIRogueLiteSystem.<>c__DisplayClass0_0.<RegisterUIEvent>b__2) shows the cards when RewardList is not empty
// (RefBountyReward -> UIHelper.RefreshItemRender(BountyList, count, _bountyItem, _bountyContent, BountyRender)), else the warning
// NotOpenTips[1] 'astral_ascension_bounty_inactive'. A card's click sends RogueLiteSelectRewardRequest and greys the others.
// The server (astral.preview_line) sends what the tab can show without a pick in a LegacyModule line "0|OO|ASTRAL|<json>":
//   {st, rift, kinds [[gate kind, frenzied]], items [[lootId, "lv" | "n" | "", lowest, highest]], m}; st: idle (no run: what a run's rifts
//   can give), first (rift 1: what the gates after it lead to), rift (this rift's bounty), hp (this rift heals 50 %), gates (cleared: the
//   two gates' bounties for the next rift), final (the last rift: the payout of the REWARDS tab), pending (a pick waits: the client's own).
//   A1 BigNumbers.Line hands the line here (Take); while the window is open on this tab with our cards (or none) it is drawn again.
//   A2 prefix on the toggle handler (isOn): unless the client's own pick waits (cards not chosen yet) the list gets preview cards:
//      RogueLiteInventoryItemVo of ItemVo.FromModule like the client's own, CanClick false (no click, no request); ItemVo.ID marks them.
//   A3 postfix on the toggle handler: no preview card (HP rift, final rift): the bounty view anyway, empty, with the note.
//   A4 postfix on BountyRender: a preview card's second line is its range (the client's "ttip_level" with %COUNT% = "8-11", or the
//      amount "5.000-30.000"); its dark cover (disImg) stays off. Every card's name and level line (the client's own pick too) stay on
//      one line each, smaller when they do not fit the card (OneLine; live check 2026-12-19: a wrapped name lay on the level line).
//   A5 postfix on RefBountyReward: title "Possible bounties" and a note under the cards (a copy of the REWARDS tab's description label);
//      the strip (ScrollRect without scrolling in the prefab: 3 cards fit) scrolls sideways by wheel or drag when the preview has more
//      cards, from the first one. The client's own cards get the client's title, no note and the strip as it was.
//   A6 ShowWindow / HideWindow: the open window (A1's redraw).
// The levels are the server's item levels: the client's own pick card prints UpgradeLevel + 1 (BountyRender) and the server sends
// level - 1, so the preview and the pick agree (and the hangar; only the MANAGE tab's badges print UpgradeLevel as it is).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;
using net.bigpoint.darkorbit.com.module.porting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class AstralBounty
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string TAG = "0|OO|ASTRAL|";
    const long PREVIEW_ID = -770000;               // ItemVo.ID of preview card i: PREVIEW_ID - i (the server's own picks carry itemId 0)
    const string NOTE = "oo_bountyNote";
    const float WHEEL = -65f;                      // the strip's wheel step in px (half a card); negative: the wheel down moves on to the right
    const int MAX_CARDS = 60;
    const string ATLAS = "resource_collectable_atlas-shard";

    sealed class Row
    {
        internal string Loot, Kind;                // Kind: "lv" level range, "n" amount range, "" a single item (booster)
        internal long Lo, Hi;
    }

    sealed class Data
    {
        internal string St = "";
        internal int Rift;
        internal double M = 1;
        internal readonly List<(string kind, bool frenzied)> Kinds = new();
        internal readonly List<Row> Items = new();
    }

    static Data data;                              // the server's last line
    static int version, drawn = -1;                // lines taken / the one in the list now
    static readonly List<Row> shown = new();       // the rows of the preview cards in RewardList (card i = shown[i])
    static UIRogueLite ui;                         // the window between ShowWindow and HideWindow
    static readonly Dictionary<IntPtr, (bool horizontal, float wheel)> strips = new();   // each window's strip as the prefab made it
    static int said, warned;

    internal static void Apply(Harmony h)
    {
        var tab = AccessTools.Method(typeof(UIRogueLiteSystem.__c__DisplayClass0_0), nameof(UIRogueLiteSystem.__c__DisplayClass0_0._RegisterUIEvent_b__2));
        var card = AccessTools.Method(typeof(UIRogueLiteSystem), nameof(UIRogueLiteSystem.BountyRender));
        var list = AccessTools.Method(typeof(UIRogueLiteSystem), nameof(UIRogueLiteSystem.RefBountyReward));
        var show = AccessTools.Method(typeof(UIRogueLiteSystem), nameof(UIRogueLiteSystem.ShowWindow));
        var hide = AccessTools.Method(typeof(UIRogueLiteSystem), nameof(UIRogueLiteSystem.HideWindow));
        Plugin.Find(tab, card, list, show, hide);
        h.Patch(tab, prefix: Y(nameof(TabBefore)), postfix: Y(nameof(TabAfter)));
        h.Patch(card, postfix: Y(nameof(CardAfter)));
        h.Patch(list, postfix: Y(nameof(ListAfter)));
        h.Patch(show, postfix: Y(nameof(Shown)));
        h.Patch(hide, postfix: Y(nameof(Hidden)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(AstralBounty), name);

    static void Warn(Exception x)
    {
        if (warned++ < 20)
            Log?.LogWarning("astral bounty: " + x);
    }

    // ------------------------------------------------------------ A1 the server's line
    internal static void Take(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var e = doc.RootElement;
            var d = new Data { St = e.GetProperty("st").GetString() ?? "", Rift = e.GetProperty("rift").GetInt32() };
            if (e.TryGetProperty("m", out var m) && m.TryGetDouble(out double mv))
                d.M = mv;
            foreach (var k in e.GetProperty("kinds").EnumerateArray())
                d.Kinds.Add((k[0].GetString() ?? "", k[1].GetBoolean()));
            foreach (var i in e.GetProperty("items").EnumerateArray())
                if (d.Items.Count < MAX_CARDS)
                    d.Items.Add(new Row { Loot = i[0].GetString() ?? "", Kind = i[1].GetString() ?? "", Lo = i[2].GetInt64(), Hi = i[3].GetInt64() });
            data = d;
            version++;
            if (said++ < 8)
                Log?.LogInfo($"astral bounty: {d.St}, rift {d.Rift}, {d.Items.Count} cards");
        }
        catch (Exception x)
        {
            Warn(x);
            return;
        }
        Redraw();
    }

    // the open window on this tab showing our cards (or none, or the client's warning): drawn again with the new line (showing: from
    // ShowWindow, whose window may not count as open yet)
    static void Redraw(bool showing = false)
    {
        var u = ui;
        if (u == null || data == null || drawn == version)
            return;
        try
        {
            if (!showing && !u.IsOpen)
                return;
            var v = u.View;
            var rl = u.RlComponent;
            if (v == null || rl?.RewardList == null || v.BountyTabToggle == null || !v.BountyTabToggle.isOn || Waiting(rl) || (!showing && !Ours(rl)))
                return;                                   // a chosen pick stays until the tab or the window is opened again
            Draw(u);
        }
        catch (Exception x)
        {
            Warn(x);
        }
    }

    // what the toggle handler does for our content (the tab is on already)
    static void Draw(UIRogueLite u)
    {
        if (data == null || data.St == "pending")
            return;
        var v = u.View;
        Fill(u.RlComponent);
        v.WarningViewImage?.gameObject.SetActive(false);
        v.BountyViewImage?.gameObject.SetActive(true);
        UIRogueLiteSystem.RefBountyReward(u, null);       // the cards (BountyRender, A4), then A5: title, note, strip
    }

    // ------------------------------------------------------------ A2 / A3 the tab opens
    static void TabBefore(UIRogueLiteSystem.__c__DisplayClass0_0 __instance, bool __0)
    {
        if (!__0)
            return;
        try
        {
            var u = __instance.self;
            if (u != null)
                ui = u;
            var rl = u?.RlComponent;
            if (data == null || data.St == "pending" || rl?.RewardList == null || Waiting(rl))
                return;
            Fill(rl);
        }
        catch (Exception x)
        {
            Warn(x);
        }
    }

    static void TabAfter(UIRogueLiteSystem.__c__DisplayClass0_0 __instance, bool __0)
    {
        if (!__0 || data == null || data.St == "pending")
            return;
        try
        {
            var u = __instance.self;
            var v = u?.View;
            var rl = u?.RlComponent;
            if (v == null || rl?.RewardList == null || rl.RewardList.Count > 0)
                return;                                   // cards: the client showed them (RefBountyReward, A5)
            v.WarningViewImage?.gameObject.SetActive(false);
            v.BountyViewImage?.gameObject.SetActive(true);
            UIRogueLiteSystem.RefBountyReward(u, null);   // the toggle is on: no tab change; old cards go; A5 writes the note
        }
        catch (Exception x)
        {
            Warn(x);
        }
    }

    // the client's own pick 1 of 3 with no choice made yet (not after the server said there is no run: a pick left from a run that ended,
    // e.g. by death, is stale; a pick always comes during a run, after a line of that run)
    static bool Waiting(RogueLiteComponent rl)
    {
        var list = rl.RewardList;
        if (list == null || list.Count == 0 || (data != null && data.St == "idle"))
            return false;
        bool chosen = !string.IsNullOrEmpty(rl.RewardSelectLootID);
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            if (c == null)
                continue;
            if (Preview(c) >= 0)
                return false;
            if (c.CanClick && !chosen)
                return true;
        }
        return false;
    }

    // the list holds our cards or nothing
    static bool Ours(RogueLiteComponent rl)
    {
        var list = rl.RewardList;
        return list != null && (list.Count == 0 || Preview(list[0]) >= 0);
    }

    static void Fill(RogueLiteComponent rl)
    {
        var list = rl?.RewardList;
        if (list == null || data == null)
            return;
        list.Clear();
        shown.Clear();
        foreach (var r in data.Items)
        {
            var c = Card(r, shown.Count);
            if (c == null)
                continue;
            list.Add(c);
            shown.Add(r);
        }
        drawn = version;
    }

    static RogueLiteInventoryItemVo Card(Row r, int i)
    {
        try
        {
            var m = new InventoryItemModule(PREVIEW_ID - i, r.Loot, r.Kind == "n" ? Math.Max(1, r.Hi) : 1, r.Kind == "lv" ? (int)Math.Max(0, r.Hi - 1) : 0, 0,
                new Il2CppSystem.Collections.Generic.List<TupleTwoModule>(), false, 0,
                new Il2CppSystem.Collections.Generic.List<InventoryItemAttributeModule>());
            var vo = ItemVo.FromModule(m);                // the client's item data (an unknown lootId throws: that card is left out)
            if (vo == null)
                return null;
            var c = new RogueLiteInventoryItemVo(vo, null);
            c.CanClick = false;                           // BountyRender: Button.interactable = CanClick
            return c;
        }
        catch (Exception x)
        {
            if (warned++ < 20)
                Log?.LogWarning($"astral bounty: card {r.Loot}: {x.Message}");
            return null;
        }
    }

    // the preview row of a card, -1 for the client's own card
    static int Preview(RogueLiteInventoryItemVo c)
    {
        var it = c?.GetItem();
        if (it == null)
            return -1;
        long k = PREVIEW_ID - it.ID;
        return k >= 0 && k < MAX_CARDS ? (int)k : -1;
    }

    // ------------------------------------------------------------ A4 a card
    static void CardAfter(UIRogueLite __0, Transform __1, int __2)
    {
        try
        {
            if (__1 == null)
                return;
            if (__1.childCount > 4)
            {
                OneLine(__1.GetChild(3).GetComponent<TMP_Text>());      // the name and the level line of every card, the client's own pick too
                OneLine(__1.GetChild(4).GetComponent<TMP_Text>());
            }
            var list = __0?.RlComponent?.RewardList;
            if (list == null || __2 < 0 || __2 >= list.Count)
                return;
            int row = Preview(list[__2]);
            if (row < 0 || row >= shown.Count)
                return;
            var r = shown[row];
            string text = r.Kind == "lv" ? (r.Hi > 1 ? LevelText(r) : null) : r.Kind == "n" ? Span(r) : null;   // level 1 only: no line, as the client
            if (__1.childCount > 4)
            {
                var lv = __1.GetChild(4).GetComponent<TMP_Text>();
                if (lv != null)
                {
                    lv.gameObject.SetActive(text != null);
                    if (text != null)
                        lv.text = text;
                }
            }
            if (__1.childCount > 5)
                __1.GetChild(5).gameObject.SetActive(false);    // disImg: only for the cards not chosen in a real pick
        }
        catch (Exception x)
        {
            Warn(x);
        }
    }

    // a card's text on one line (live check 2026-12-19, 4.3: "Спектральный скальпель II" wrapped in the client's 110 px box, and its second
    // line lay on the level line): the client's size when it fits, else smaller down to MIN_SIZE (the longest names of the 8 languages need
    // 8.3, "Potenciador de puntos de vida"), then cut with "…" (the card has no tooltip). TMP's auto-size also shrinks a text whose font is
    // taller than its box (the level line: 13.4 px for a 12 px font of 13.7), so the box gets the font's height at the client's size; it grows
    // about its centre, the line stays where the client draws it. Once per text object: the pooled cards keep these settings.
    const float MIN_SIZE = 8f;
    static readonly HashSet<int> fitted = new();   // by instance id (a native pointer can be reused by a new object)

    static void OneLine(TMP_Text t)
    {
        if (t == null || !fitted.Add(t.GetInstanceID()))
            return;
        float own = t.fontSize > 1f ? t.fontSize : 11f;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.fontSizeMax = own;
        t.fontSizeMin = Math.Min(own, MIN_SIZE);
        t.enableAutoSizing = true;
        var rt = t.rectTransform;
        float h = own * 1.25f;                         // the client's fonts from ascender to descender: Eurostile 1.14 em, Verdana 1.22 em
        if (rt != null && rt.rect.height < h)
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y + h - rt.rect.height);
    }

    // for the report: the size auto-size chose when smaller than the client's, the lines when more than one, "cut" when "…" shows
    static string FitInfo(TMP_Text t)
    {
        if (t == null)
            return "";
        string s = t.enableAutoSizing && t.fontSize < t.fontSizeMax - 0.01f ? " @" + t.fontSize.ToString("0.##", CultureInfo.InvariantCulture) : "";
        int lines = t.textInfo != null ? t.textInfo.lineCount : 0;
        if (lines > 1)
            s += $" {lines} lines";
        if (t.isTextTruncated)
            s += " cut";
        return s;
    }

    static string LevelText(Row r)
    {
        string s = null;
        try { s = LocalizationManager.GetTextById("ttip_level", Category.None); } catch (Exception) { }
        return !string.IsNullOrEmpty(s) && s.Contains("%COUNT%") ? s.Replace("%COUNT%", Span(r)) : Lang.F("Level: {0}", "Уровень: {0}", Span(r));
    }

    static string Span(Row r) => r.Lo == r.Hi ? Num(r.Lo) : Num(r.Lo) + "-" + Num(r.Hi);

    static string Num(long n) => n.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

    // ------------------------------------------------------------ A5 title, note, strip
    static void ListAfter(UIRogueLite __0)
    {
        try
        {
            var v = __0?.View;
            var rl = __0?.RlComponent;
            if (v == null || rl?.RewardList == null || v.BountyTabToggle == null || !v.BountyTabToggle.isOn)
                return;                                   // RefBountyReward only switched the tab on: its handler draws it
            var list = rl.RewardList;
            bool ours = data != null && data.St != "pending" && Ours(rl);
            var title = v.BountyLabel1TextMeshProUGUI;
            var note = Note(v, ours);
            if (ours)
            {
                if (title != null)
                    title.text = Lang.L("Possible bounties", "Возможные награды");
                if (note != null)
                {
                    note.gameObject.SetActive(true);
                    bool more = Strip(v, list.Count, true);
                    note.text = NoteText(data, list.Count, more);
                    var rt = note.GetComponent<RectTransform>();
                    if (rt != null)
                        rt.anchoredPosition = new Vector2(261.8f, list.Count == 0 ? -60f : -219f);
                }
                else
                    Strip(v, list.Count, true);
            }
            else
            {
                if (title != null)
                    title.text = LocalizationManager.GetTextById("astral_ascension_rewards_header", Category.None);
                note?.gameObject.SetActive(false);
                Strip(v, list.Count, false);
            }
        }
        catch (Exception x)
        {
            Warn(x);
        }
    }

    // the cards' strip: sideways scrolling from the first card when our cards do not fit (-> true), else as the prefab made it
    static bool Strip(UIRogueLiteViewComponent v, int cards, bool ours)
    {
        var hl = v.BountyContentHorizontalLayoutGroup;
        var sr = hl != null ? hl.GetComponentInParent<ScrollRect>() : null;
        var content = sr != null ? sr.content : null;
        if (sr == null || content == null)
            return false;
        if (!strips.TryGetValue(sr.Pointer, out var own))
        {
            if (strips.Count > 32)
                strips.Clear();
            strips[sr.Pointer] = own = (sr.horizontal, sr.scrollSensitivity);
        }
        float cardW = 120f;
        var tmpl = v.BountyItemButton != null ? v.BountyItemButton.GetComponent<RectTransform>() : null;
        if (tmpl != null && tmpl.rect.width > 1f)
            cardW = tmpl.rect.width;
        var pad = hl.padding;
        float w = (pad != null ? pad.left + pad.right : 0) + cards * cardW + Math.Max(0, cards - 1) * hl.spacing;
        var view = sr.viewport != null ? sr.viewport : sr.GetComponent<RectTransform>();
        float vw = view != null ? view.rect.width : 390f;
        bool scroll = ours && w > vw + 0.5f;
        if (scroll)
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);   // the new width now: ScrollRect's LateUpdate must not see the old one
        sr.StopMovement();                                          // (its elastic pull-back and inertia would move the cards off the first)
        sr.horizontal = scroll || own.horizontal;
        sr.scrollSensitivity = scroll ? WHEEL : own.wheel;
        var p = content.anchoredPosition;
        p.x = scroll ? (w - vw) / 2f : 0f;               // the content is centred (pivot 0.5): its left edge at the viewport's
        content.anchoredPosition = p;
        return scroll;
    }

    // the note under the cards: a copy of the REWARDS tab's description (same font and wrapping), made once per window
    static TMP_Text Note(UIRogueLiteViewComponent v, bool make)
    {
        var parent = v.BountyViewImage != null ? v.BountyViewImage.transform : null;
        if (parent == null)
            return null;
        var t = parent.Find(NOTE);
        if (t != null)
            return t.GetComponent<TMP_Text>();
        var src = v.RewardLabel5TextMeshProUGUI;
        if (!make || src == null)
            return null;
        var go = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
        go.name = NOTE;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(463.44f, 52.32f);
        var tx = go.GetComponent<TMP_Text>();
        if (tx != null)
        {
            float size = tx.fontSize > 1f ? tx.fontSize : 10f;
            tx.enableWordWrapping = true;
            tx.fontSizeMax = size;
            tx.fontSizeMin = Math.Min(size, 7f);
            tx.enableAutoSizing = true;                   // a long text gets smaller instead of running out of the window
        }
        return tx;
    }

    static string Gate((string kind, bool frenzied) k)
    {
        string n = k.kind switch
        {
            "weapon" => Lang.L("Weapon gate", "Врата оружия"),
            "generator" => Lang.L("Generator gate", "Врата генераторов"),
            "ammunition" => Lang.L("Ammunition gate", "Врата боеприпасов"),
            "booster" => Lang.L("Booster gate", "Врата бустеров"),
            "module" => Lang.L("Module gate", "Врата модулей"),
            "source" => Lang.L("Resource gate", "Врата ресурсов"),
            "hp" => Lang.L("HP gate", "Врата прочности"),
            _ => k.kind,
        };
        return k.frenzied ? Lang.F("{0} (frenzied)", "{0} (неистовые)", n) : n;
    }

    static string NoteText(Data d, int cards, bool more)
    {
        var k0 = d.Kinds.Count > 0 ? Gate(d.Kinds[0]) : "";
        var k1 = d.Kinds.Count > 1 ? Gate(d.Kinds[1]) : "";
        string t = d.Kinds.Count > 0 ? d.Kinds[0].kind : "";
        string s;
        switch (d.St)
        {
            case "idle":
                s = Lang.L("No run yet. A run's rifts can give these bounties: after a weapon, generator, module or booster rift you pick 1 of 3; an ammunition rift gives 2 kinds of ammo, a resource rift Atlas Shards (paid when the run ends), an HP rift repairs 50% of the hull. Frenzied gates: +3 levels, 1.5x amounts.",
                           "Забег не начат. Рифты забега могут дать эти награды: после рифта оружия, генераторов, модулей или бустеров вы выбираете 1 из 3; рифт боеприпасов даёт 2 вида боеприпасов, рифт ресурсов — осколки Атласа (выдаются в конце забега), рифт прочности чинит 50% корпуса. Неистовые врата: уровень +3, количество в 1,5 раза больше.");
                break;
            case "first":
                s = Lang.F("Rift {0} has no bounty. When it is cleared two gates open: the gate you take decides the next rift's bounty, one of these.",
                           "За рифт {0} награды нет. После него откроются двое врат: от выбранных врат зависит награда следующего рифта — одна из этих.", d.Rift);
                break;
            case "rift":
                s = t == "ammunition" ? Lang.F("Rift {0}: {1}. Clear it to get 2 of these kinds of ammo.", "Рифт {0}: {1}. Пройдите его и получите 2 из этих видов боеприпасов.", d.Rift, k0)
                    : t == "source" ? (cards > 0 ? Lang.F("Rift {0}: {1}. Clear it for Atlas Shards (paid when the run ends).", "Рифт {0}: {1}. Пройдите его и получите осколки Атласа (выдаются в конце забега).", d.Rift, k0)
                                                 : Lang.F("Rift {0}: {1}. The panel's reward multiplier is 0: no Atlas Shards are paid.", "Рифт {0}: {1}. Множитель наград в панели равен 0: осколки Атласа не выдаются.", d.Rift, k0))
                    : Lang.F("Rift {0}: {1}. Clear it to pick 1 of 3 of these.", "Рифт {0}: {1}. Пройдите его и выберите 1 из 3 этих наград.", d.Rift, k0);
                break;
            case "hp":
                s = Lang.F("Rift {0}: {1}. Clearing it repairs 50% of your hull; no item bounty.", "Рифт {0}: {1}. После него корпус восстановится на 50%; предметов в награду нет.", d.Rift, k0);
                break;
            case "gates":
                s = d.Kinds.Count >= 2 ? Lang.F("Rift {0} is next. Gate 1: {1}. Gate 2: {2}. The gate you take decides its bounty.", "Следующий — рифт {0}. Врата 1: {1}. Врата 2: {2}. От выбранных врат зависит его награда.", d.Rift, k0, k1)
                    : Lang.F("Rift {0} is next. The gate you take decides its bounty, one of these.", "Следующий — рифт {0}. От выбранных врат зависит его награда — одна из этих.", d.Rift);
                break;
            case "final":
                s = Lang.F("Rift {0} is the final boss: no bounty. The run ends with the payout of the {1} tab.", "Рифт {0} — финальный босс, награды за рифт нет. Забег закончится выплатой со вкладки «{1}».", d.Rift, RewardsTab());
                break;
            default:
                s = "";
                break;
        }
        if (Math.Abs(d.M - 1) > 1e-6 && shown.Exists(r => r.Loot == ATLAS))
        {
            string m = d.M.ToString("0.##", CultureInfo.InvariantCulture);
            s += " " + Lang.F("Atlas Shards with the panel's reward multiplier (x{0}).", "Осколки Атласа — с множителем наград из панели (x{0}).",
                              Lang.Code() == "en" ? m : m.Replace('.', ','));
        }
        if (more)
            s += " " + Lang.L("More cards: mouse wheel or drag.", "Остальные карточки — колесом мыши или перетаскиванием.");
        return s;
    }

    // the REWARDS tab's own label (RegisterUIEvent: 'tieredArena_tab_rewards')
    static string RewardsTab()
    {
        string s = null;
        try { s = LocalizationManager.GetTextById("tieredArena_tab_rewards", Category.None); } catch (Exception) { }
        return string.IsNullOrEmpty(s) ? Lang.L("REWARDS", "НАГРАДЫ") : s;
    }

    // ------------------------------------------------------------ A6 the open window
    static void Shown(UIRogueLite __0)
    {
        ui = __0;
        Redraw(true);                                     // a line that came while the window was closed
    }

    static void Hidden(UIRogueLite __0)
    {
        if (ui != null && __0 != null && ui.Pointer == __0.Pointer)
            ui = null;
    }

    // ------------------------------------------------------------ LiveCheck (part "astral")
    internal static string OpenTab()
    {
        var u = ui;
        var t = u?.View?.BountyTabToggle;
        if (t == null)
            return "no window";
        if (!t.isOn)
            t.isOn = true;                                 // the toggle group calls the client's own handler (A2, A3)
        else
            t.onValueChanged.Invoke(true);                 // already on: its handler once more, as a click on the tab
        return "tab on";
    }

    internal static Transform Root() => ui?.View?.UITransform;

    internal static string ScrollEnd()
    {
        var hl = ui?.View?.BountyContentHorizontalLayoutGroup;
        var sr = hl != null ? hl.GetComponentInParent<ScrollRect>() : null;
        if (sr == null)
            return "no strip";
        sr.horizontalNormalizedPosition = 1f;
        return "strip at the end";
    }

    // (2026-12-19, option "long") the longest card names of the 8 languages that the running font can draw (Latin; adlar_es/pt/en) on the
    // last cards (the ones on the screen after ScrollEnd), the last one longer than any real name (its "…"); OpenTab() puts the names back
    static readonly string[] LONG = { "Propulsor de pontos de vida", "G3N-7900 speed generator", "Potenciador de puntos de vida",
                                      "Potenciador de puntos de vida y de reparación" };

    internal static string LongNames()
    {
        var hl = ui?.View?.BountyContentHorizontalLayoutGroup;
        var content = hl != null ? hl.transform : null;
        if (content == null)
            return "no strip";
        var cards = new List<TMP_Text>();
        for (int i = 0; i < content.childCount && i < MAX_CARDS; i++)
        {
            var c = content.GetChild(i);
            if (c != null && c.gameObject.activeSelf && c.childCount > 4)
                cards.Add(c.GetChild(3).GetComponent<TMP_Text>());
        }
        int from = Math.Max(0, cards.Count - LONG.Length), n = 0;
        for (int i = from; i < cards.Count; i++)
            if (cards[i] != null)
                cards[i].text = LONG[n++];
        return $"long names on the last {n} of {cards.Count} cards";
    }

    internal static string Report()
    {
        var b = new StringBuilder();
        b.Append(data == null ? "no line" : $"line {data.St} rift {data.Rift} kinds [{string.Join(",", data.Kinds.ConvertAll(k => k.kind + (k.frenzied ? "*" : "")))}] {data.Items.Count} rows m {data.M}");
        b.Append($"; version {version} drawn {drawn}");
        var u = ui;
        if (u == null)
            return b.Append("; no window").ToString();
        try
        {
            var v = u.View;
            var rl = u.RlComponent;
            b.Append($"; open {u.IsOpen} tab {(v?.BountyTabToggle != null && v.BountyTabToggle.isOn)} warning {(v?.WarningViewImage != null && v.WarningViewImage.gameObject.activeSelf)} view {(v?.BountyViewImage != null && v.BountyViewImage.gameObject.activeSelf)}");
            if (rl?.RewardList != null)
                b.Append($"; list {rl.RewardList.Count} ours {Ours(rl)} waiting {Waiting(rl)} chosen '{rl.RewardSelectLootID}'");
            if (v?.BountyLabel1TextMeshProUGUI != null)
                b.Append($"; title '{v.BountyLabel1TextMeshProUGUI.text}'");
            var note = v != null ? Note(v, false) : null;
            if (note != null)
                b.Append($"; note {(note.gameObject.activeSelf ? "on" : "off")} size {note.fontSize:0.#} '{note.text}'");
            var hl = v?.BountyContentHorizontalLayoutGroup;
            var sr = hl != null ? hl.GetComponentInParent<ScrollRect>() : null;
            if (sr != null && sr.content != null)
                b.Append($"; strip horizontal {sr.horizontal} wheel {sr.scrollSensitivity} x {sr.content.anchoredPosition.x:0.#} width {sr.content.rect.width:0.#}");
            var content = hl != null ? hl.transform : null;
            if (content != null)
            {
                b.Append("; cards:");
                for (int i = 0; i < content.childCount && i < MAX_CARDS; i++)
                {
                    var c = content.GetChild(i);
                    if (c == null || !c.gameObject.activeSelf || c.childCount < 5)
                        continue;
                    var name = c.GetChild(3).GetComponent<TMP_Text>();
                    var lv = c.GetChild(4).GetComponent<TMP_Text>();
                    var btn = c.GetComponent<Button>();
                    b.Append($" [{(name != null ? name.text + FitInfo(name) : "?")} | {(lv != null && lv.gameObject.activeSelf ? lv.text + FitInfo(lv) : "-")}{(btn != null && btn.interactable ? " | click" : "")}{(c.childCount > 5 && c.GetChild(5).gameObject.activeSelf ? " | dark" : "")}]");
                }
            }
        }
        catch (Exception x)
        {
            b.Append("; report error " + x.Message);
        }
        return b.ToString();
    }
}
