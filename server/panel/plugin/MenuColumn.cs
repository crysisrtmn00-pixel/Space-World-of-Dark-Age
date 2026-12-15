// The mode and event windows of the top menu in a column at the screen's left edge (user request 2026-12-13: «поставь их тут», with a
// screenshot: the 9 icons at the end of the second menu row, right after the update_engine gear, and an arrow to the left edge below the
// menu, top to bottom).
//   * These items are the server's: the first row had no room for them, so player_profile.py ('@arayuz') moves the mode windows
//     (MODE_WINDOWS) and the event windows (EVENT_WINDOWS) to the end of the second row (featureBar 3). COLUMN below lists the first-row
//     items it moves; keep it in step with those lists.
//   * The client lays both rows out in FeatureBar.RefreshMenuItems (the _leftMenu bar: items are children of the bar, anchored and pivoted
//     top-left, 38 x 38, anchoredPosition set directly, no tween) after every menu refresh, visibility change, rotation and resolution
//     change. A postfix puts these items one under another below the lowest row (one row-step down), at the left edge of the bar, touching
//     like neighbours in a row, in the row's order (left to right becomes top to bottom); what stays in the second row closes up to the
//     left. Only while the bar is laid out horizontally (the player's rotate button gives a vertical bar: then the client's layout stays).
//   * The items themselves move (reparenting nothing): the client's Button and its click (OnClickMenuBtn), the tooltip, the red dot and
//     the counter (children 'notification', 'notificationNum'), the open look (SetMenuItemState) and the flight of an opening window
//     (GetMenuitemPos reads the item's place) go with them. The bar has no mask, so an item below its rect still shows and takes clicks.
//   * Once a second (Update, no Unity call on the other frames) the places are checked again: the rotate button's tweens (DOLocalMove) or
//     anything else that put an item back is undone (the item's tweens killed first).
//   * The buff timers panel (BuffPanel.cs) stands right of the column by default (it stood at x 10 under the menu).
//   * (2026-12-15, the user's screenshot: the Target window's icon under the column's last icon) The Target window's icon (TargetWindow.ITEM,
//     the plugin's own item at the end of the second row: TargetWindow.Inject, not one the server moves) is in the column too, always its
//     last. Hidden (its panel setting off) it is skipped like any inactive item: the column closes up, and takes it back when it shows.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

public class MenuColumn : MonoBehaviour
{
    public MenuColumn(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;

    // the first-row items the server moves to the end of the second row (2026-12-13: player_profile.py MODE_WINDOWS and EVENT_WINDOWS
    // found in featureBar 1, in its order). The event windows that are the second row's own (apotheosis, return_of_hero, recallBattlePass,
    // left of update_engine) stay in the row: the user's box held only the windows after the gear (live check menu10 had apotheosis on top)
    static readonly HashSet<string> COLUMN = new()
    {
        "trinityTrials", "expedition", "strikeAndExit", "eternal_blacklight", "spaceball", "invasion", "ctb", "tdm", "infiltration",
        "word_puzzle", "sectorcontrol", "plutus", "chrominEvent", "pvp_summer", "battle_pass", "frozen_labyrinth", "npc_event",
        "payload_escort", "agatus_event", "rogue_lite", "preBlackFridaySales", "ship_boost_event", "diminish_quests", "titleFrenzy",
        "publicWorldBoss", "voyagers", "space_search", "birthday_2025",
        TargetWindow.ITEM,          // (2026-12-15) "target_window", the plugin's Target window icon (not the server's): always the last
    };

    static readonly Dictionary<IntPtr, (RectTransform rt, Vector2 at)> want = new();     // item object -> its place (the last layout)
    static FeatureBar bar;                                     // the bar the last layout was for
    static int layouts, fixes, said;
    static string last = "no layout yet";
    static float nextCheck;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(FeatureBar), nameof(FeatureBar.RefreshMenuItems));
        if (m == null)
            throw new MissingMethodException("FeatureBar.RefreshMenuItems");
        h.Patch(m, postfix: new HarmonyMethod(typeof(MenuColumn), nameof(Laid)));
    }

    // the client has just placed every item of a bar
    static void Laid(FeatureBar __instance)
    {
        try
        {
            Layout(__instance);
        }
        catch (Exception e)
        {
            if (said++ < 6)
                Log?.LogWarning("menu column: " + e.Message);
        }
    }

    static void Layout(FeatureBar b)
    {
        if (b == null)
            return;
        var parent = b._currentTransform;
        var mc = b._mainCenter;
        if (parent == null || mc == null || mc.MenuItemDic == null)
            return;
        if (b._barType == "genericFeaturesBar")
            return;                                        // the right bar (shop, settings ...): not ours
        var vo = FeatureMenuHelper.GetFeatureBarById(b._barType);
        string order = vo != null ? vo.GetMenuOrder() : null;
        if (order != null && order.StartsWith("Vertical", StringComparison.Ordinal))
        {
            Forget(b, "the bar is laid out vertically (" + order + "): the client's layout stays");
            return;
        }
        // the bar's items as the client placed them
        var all = new List<(string id, RectTransform rt, Vector2 p)>();
        foreach (var kv in mc.MenuItemDic)
        {
            var go = kv.Value;
            if (go == null || !go.activeSelf)
                continue;
            var t = go.transform;
            if (t == null || t.parent == null || t.parent.Pointer != parent.Pointer)
                continue;
            var rt = t.TryCast<RectTransform>();
            if (rt != null)
                all.Add((kv.Key, rt, rt.anchoredPosition));
        }
        var mine = all.FindAll(x => COLUMN.Contains(x.id));
        if (mine.Count == 0)
        {
            Forget(b, $"none of the column's windows in this bar ({all.Count} items)");
            return;
        }
        // rows: the distinct heights (top-down), the spacing from the client's own places
        var rows = new List<float>();
        foreach (var x in all)
            if (!rows.Exists(y => Math.Abs(y - x.p.y) < 1f))
                rows.Add(x.p.y);
        rows.Sort((a, c) => c.CompareTo(a));                    // top first (y down is negative)
        // (2026-12-13, menu10: a 57-unit step made 10 items reach y 664) the first item a row-step below the lowest row (the rows' own gap
        // of 19 units), the items 38 apart, touching like neighbours in a row: 9 items from y 114 to 456, as the user's box (100-480)
        float stepX = Step(all, rows[0]), rowStep = rows.Count > 1 ? rows[0] - rows[1] : stepX;
        if (stepX <= 0f)
            stepX = 38f;
        if (rowStep <= 0f)
            rowStep = stepX;
        float left = float.MaxValue;
        foreach (var x in all)
            left = Math.Min(left, x.p.x);
        // what stays in the rows the column's items leave closes up to the left (the slots the client gave that row, in order)
        foreach (float y in rows)
        {
            var row = all.FindAll(x => Math.Abs(x.p.y - y) < 1f);
            if (!row.Exists(x => COLUMN.Contains(x.id)))
                continue;
            row.Sort((a, c) => a.p.x.CompareTo(c.p.x));
            var slots = row.ConvertAll(x => x.p.x);
            int k = 0;
            foreach (var x in row)
                if (!COLUMN.Contains(x.id))
                    Put(x.rt, new Vector2(slots[k++], y));
        }
        // the lowest row that keeps an item (or the first row): the column starts one step below it
        float bottom = rows[0];
        foreach (var x in all)
            if (!COLUMN.Contains(x.id))
                bottom = Math.Min(bottom, x.p.y);
        mine.Sort((a, c) =>                                     // the client's order; (2026-12-15) the Target window's icon the last
        {
            bool ta = a.id == TargetWindow.ITEM, tc = c.id == TargetWindow.ITEM;
            if (ta != tc)
                return ta ? 1 : -1;
            return Math.Abs(a.p.y - c.p.y) >= 1f ? c.p.y.CompareTo(a.p.y) : a.p.x.CompareTo(c.p.x);
        });
        want.Clear();
        for (int i = 0; i < mine.Count; i++)
        {
            var at = new Vector2(left, bottom - rowStep - stepX * i);
            want[mine[i].rt.Pointer] = (mine[i].rt, at);
            Put(mine[i].rt, at);
        }
        bar = b;
        layouts++;
        string now = $"{mine.Count} windows in a column at x {left:0}, from y {bottom - rowStep:0} down by {stepX:0} ({string.Join(", ", mine.ConvertAll(x => x.id))})";
        if (now != last && said++ < 40)
            Log?.LogInfo("menu column: " + now);
        last = now;
    }

    static float Step(List<(string id, RectTransform rt, Vector2 p)> all, float y)
    {
        var xs = all.FindAll(x => Math.Abs(x.p.y - y) < 1f).ConvertAll(x => x.p.x);
        xs.Sort();
        float best = 0f;
        for (int i = 1; i < xs.Count; i++)
        {
            float d = xs[i] - xs[i - 1];
            if (d > 1f && (best == 0f || d < best))
                best = d;
        }
        return best;
    }

    static void Put(RectTransform rt, Vector2 at)
    {
        var p = rt.anchoredPosition;
        if (Math.Abs(p.x - at.x) < 0.5f && Math.Abs(p.y - at.y) < 0.5f)
            return;
        DG.Tweening.ShortcutExtensions.DOKill(rt, false);        // a tween of the client's (the rotate button) would put it back
        rt.anchoredPosition = at;
    }

    static void Forget(FeatureBar b, string why)
    {
        if (bar != null && b != null && bar.Pointer == b.Pointer)
            want.Clear();
        if (why != last && said++ < 40)
            Log?.LogInfo("menu column: " + why);
        last = why;
    }

    // once a second: an item the client moved back (a tween, a layout without our postfix) goes to its place again
    void Update()
    {
        float now = HudKit.Now();
        if (now < nextCheck || want.Count == 0)
            return;
        nextCheck = now + 1f;
        try
        {
            var gone = new List<IntPtr>();
            foreach (var kv in want)
            {
                var rt = kv.Value.rt;
                if (rt == null)
                {
                    gone.Add(kv.Key);                              // destroyed with a menu rebuild: the next layout gives it again
                    continue;
                }
                var p = rt.anchoredPosition;
                if (Math.Abs(p.x - kv.Value.at.x) >= 0.5f || Math.Abs(p.y - kv.Value.at.y) >= 0.5f)
                {
                    Put(rt, kv.Value.at);
                    fixes++;
                }
            }
            foreach (var k in gone)
                want.Remove(k);
        }
        catch (Exception e)
        {
            want.Clear();
            if (said++ < 6)
                Log?.LogWarning("menu column: " + e.Message);
        }
    }

    // LiveCheck: what the last layout did
    internal static string Report() => $"menu column: {last}; {layouts} layouts, {fixes} items put back later, {want.Count} kept";
}
