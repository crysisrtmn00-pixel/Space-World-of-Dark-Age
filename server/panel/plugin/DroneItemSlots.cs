// More item cells on a drone row of the in-game hangar (player report 2026-12-08: "laser slots 3 and 4 on Apis and Zeus aren't shown in the
// game"; the World Editor gives a drone up to 4 item slots, Dark Age gives Apis and Zeus 4). The server fits them (shop.py: a drone takes
// items up to its slot count) and ItemSlots raises the client's own count (Slot.Size), but the row the client builds has two "default" cells
// under its "item" box (live dump 2026-12-08: drone_N { item 70x70 { icon (the drone's picture), default @60,17, default @60,-20 }, lvText,
// effectText, damageText, upgradeText @-54, designText @56 { visual, design }, shieldText }). UINewHangarSystem.CreateItemInfo (run by the
// Drones tab: OnClickTab -> CreateTabSlot -> CreateItemInfo, and after every hangar change) fills a drone's items into the box's children by
// index, so the 3rd item of a 4-slot drone threw "Transform child out of bounds": the Apis's 3rd and 4th laser, its texts and designs and the
// whole Zeus row (and every row after the first such drone) stayed empty. A prefix adds the missing cells before the client fills them:
// copies of the row's own cell (named "default" like it, picture emptied), under the drone's picture two by two, so the client draws the
// items into them itself.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

static class DroneItemSlots
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int prepared, made;
    static readonly HashSet<string> told = new();

    // LiveCheck
    internal static string Report() => $"drones with own counts {ItemSlots.DroneItems.Count} ({string.Join(", ", ItemSlots.DroneItems)}), " +
                                       $"rows prepared {prepared}, cells made {made}, rows made taller {grows}";

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(UINewHangarSystem), nameof(UINewHangarSystem.CreateItemInfo), new[] { typeof(UINewHangar) });
        if (m == null)
            throw new MissingMethodException("UINewHangarSystem.CreateItemInfo");
        h.Patch(m, prefix: new HarmonyMethod(typeof(DroneItemSlots), nameof(Before)), postfix: new HarmonyMethod(typeof(DroneItemSlots), nameof(After)));
    }

    // ---- the row made taller (user 2026-12-08 with a screenshot: "Не видно нормально, целиком, исправь": the cells under the drone's picture
    // went past the row's bottom, half hidden under the next drone's title bar): the row's background grows downwards by what the cells need,
    // its contents stay where they are, everything after it in the list moves down as much and the list grows, so the last row scrolls fully
    // into view. Once per row object (the client makes new rows when it rebuilds the tab).
    // row -> how much it was made taller: the client reuses row objects (user screenshot 2026-12-21: an Iris row after an Apis kept the
    // Apis's height, an empty grey band over the next title), so a row that shows two cells again is put back
    static readonly Dictionary<int, float> grown = new();
    static int grows;

    static void After(UINewHangar __0)
    {
        try
        {
            var root = __0?.View?.UITransform;
            if (root == null || ItemSlots.DroneItems.Count == 0)
                return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name.StartsWith("drone_") && t.Find("designText") != null)
                    Grow(t.TryCast<RectTransform>());
        }
        catch (Exception e)
        {
            Log?.LogWarning("drone item cells (row height): " + e.Message);
        }
    }

    // the list (_Content) is laid out by a VerticalLayoutGroup with a ContentSizeFitter (live 2026-12-08): the row only needs to be taller,
    // the layout moves the rows after it and grows the list. Measured in the row's own space (the layout has not run yet in the postfix).
    static void Grow(RectTransform row)
    {
        if (row == null)
            return;
        var box = row.Find("item")?.TryCast<RectTransform>();
        var content = row.parent != null ? row.parent.TryCast<RectTransform>() : null;
        if (box == null || content == null)
            return;
        float low = float.MaxValue;
        int cells = 0;
        for (int i = 0; i < box.childCount; i++)
        {
            var c = box.GetChild(i).TryCast<RectTransform>();
            if (c == null || c.name != "default" || !c.gameObject.activeSelf)
                continue;
            cells++;
            float bottom = box.localPosition.y + (c.localPosition.y + c.rect.yMin * c.localScale.y) * box.localScale.y;
            low = Math.Min(low, bottom);
        }
        int id = row.GetInstanceID();
        if (grown.TryGetValue(id, out float was))
        {
            if (cells > 2)
                return;                                            // still a 4-cell drone: stays as it is
            grown.Remove(id);
            Resize(row, content, -was);                            // two cells again: back to the client's own height
            return;
        }
        if (cells <= 2 || low == float.MaxValue)
            return;
        float extra = row.rect.yMin - low + 8f;                    // what sticks out below the row, and a margin
        if (extra <= 0f)
            return;
        grown[id] = extra;
        Resize(row, content, extra);
        if (grows++ < 4)
            Log?.LogInfo($"drone item cells: {row.name} {row.rect.height - extra:0} -> {row.rect.height:0} tall (cells reach {low:0})");
    }

    // the row taller (extra > 0) or back (extra < 0)
    static void Resize(RectTransform row, RectTransform content, float extra)
    {
        // the row's contents keep their distance from its top (the layout keeps the top in place): a child anchored at height a of the row
        // moves with (1 - a) of the growth
        for (int i = 0; i < row.childCount; i++)
        {
            var k = row.GetChild(i).TryCast<RectTransform>();
            if (k != null && Mathf.Approximately(k.anchorMin.y, k.anchorMax.y))
                k.anchoredPosition += new Vector2(0f, (1f - k.anchorMin.y) * extra);
        }
        float h = row.rect.height;
        var vl = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (vl != null && vl.childControlHeight)
        {
            var le = row.GetComponent<UnityEngine.UI.LayoutElement>() ?? row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = h + extra;
            le.preferredHeight = h + extra;
        }
        row.sizeDelta += new Vector2(0f, extra);
        UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(content);
    }

    static void Before(UINewHangar __0)
    {
        try
        {
            if (__0 == null || ItemSlots.DroneItems.Count == 0)
                return;
            var root = __0.View?.UITransform;
            if (root == null)
                return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || !t.name.StartsWith("drone_") || t.Find("designText") == null)
                    continue;
                Prepare(t);
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("drone item cells: " + e.Message);
        }
    }

    // cells under the drone's picture (relative to the item box: the picture fills it, 70x70), two to a line
    static Vector2 Place(int k) => new(-18.5f + ((k - 3) % 2) * 37f, -54.5f - ((k - 3) / 2) * 37f);

    static void Prepare(Transform row)
    {
        var loot = DroneDesignSlots.LootOf(row);
        var box = row.Find("item");
        if (box == null || loot == null)
            return;
        int want = ItemSlots.DroneItems.TryGetValue(loot, out int w) ? w : 0;
        if (int.TryParse(row.name.Substring("drone_".Length), out int n))
        {
            var msg = DroneDesignSlots.info != null && DroneDesignSlots.hangar != null ? DroneDesignSlots.DroneMsg(n - 1) : null;
            if (msg != null && msg.defaults != null)
                want = Math.Max(want, msg.defaults.Count);          // items fitted beyond the count (a world changed back): a cell each
        }
        Transform first = null;
        int own = 0;
        for (int i = 0; i < box.childCount; i++)
        {
            var c = box.GetChild(i);
            if (c.name != "default")
                continue;
            own++;
            first ??= c;
            // (2026-12-21) a reused row: the cells this plugin added (3rd, 4th) show only when this drone has them
            if (own > 2 && c.gameObject.activeSelf != (own <= want))
                c.gameObject.SetActive(own <= want);
        }
        prepared++;
        if (first == null || own >= want)
            return;
        for (int k = own + 1; k <= want; k++)
        {
            var go = UnityEngine.Object.Instantiate(first.gameObject, box);
            go.name = "default";
            var rt = go.GetComponent<RectTransform>();
            if (rt != null)
                rt.anchoredPosition = Place(k);
            var img = go.transform.Find("Image")?.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
                img.sprite = null;                        // the client only sets the sprite (an empty cell of its own is enabled, sprite none)
            made++;
        }
        if (told.Add(loot))
            Log?.LogInfo($"drone item cells: {loot} {want} slots, the row had {own}: {want - own} added");
    }
}
