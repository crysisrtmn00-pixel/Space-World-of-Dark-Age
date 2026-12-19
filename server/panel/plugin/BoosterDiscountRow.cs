// The pilot's Shop Discount in the in-game Boosters window (user report 2026-12-19, "не видно в списке скидка в 25 процент"):
// the Shop Discount (daily login reward resource_shop-discount-*, server shop.py: profile shop_discount = its end time, uridium purchases
// 25 % cheaper) is not a booster for the client. The client's booster list knows only the lootIds of its own hard-coded table
// (Booster.Initialize: booster_* with an attribute category each; no discount category exists), so no server line can make a row for it
// (a row for an item outside the table threw NullReferenceException in AttributeBoosterUpdateCommandHandler, live log 2026-11-15).
// Here: after the client fills the left list (UIBoostersSystem.RefreshLeftBoosterItems) a copy of one of its rows is added at the end of the
// list while the discount runs: the item's own picture (shop-discount-week-1), "Shop discount", "-25.00%", the time left as the client
// writes it (hours:minutes:seconds), counted down every second. The copy has no click (no arrow, no category on the right).
// Data: shop_discount (end, unix seconds) and shop_discount_pct (default 25) from the save's profile.json (next to the settings file named
// in BepInEx/openorbit/settings_path.txt, as JackpotRow reads Premium), read again every 30 s while the window is open.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public class BoosterDiscountRow : MonoBehaviour
{
    public BoosterDiscountRow(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const string ROW = "openorbit_shop_discount";
    const string LOOT = "resource_shop-discount-week-1";      // its picture in the client's Items atlas: shop-discount-week-1_100x100
    static UIBoosters window;
    static GameObject row;
    static TextMeshProUGUI timeText;
    static double until, pct = 25;
    static float readAt = -100f;
    static bool warned, logged;
    float next;

    internal static void Apply(Harmony h)
    {
        var left = AccessTools.Method(typeof(UIBoostersSystem), nameof(UIBoostersSystem.RefreshLeftBoosterItems));
        Plugin.Find(left);
        h.Patch(left, postfix: new HarmonyMethod(typeof(BoosterDiscountRow), nameof(Filled)));
    }

    static void Read()
    {
        readAt = Time.unscaledTime;
        try
        {
            string pointer = Path.Combine(Paths.BepInExRootPath, "openorbit", "settings_path.txt");
            string dir = File.Exists(pointer) ? Path.GetDirectoryName(File.ReadAllText(pointer, Encoding.UTF8).Trim()) : null;
            string p = dir != null ? Path.Combine(dir, "profile.json") : null;
            until = 0;
            if (p == null || !File.Exists(p))
                return;
            using var doc = JsonDocument.Parse(File.ReadAllText(p, Encoding.UTF8));
            var r = doc.RootElement;
            if (r.TryGetProperty("shop_discount", out var u) && u.ValueKind == JsonValueKind.Number)
                until = u.GetDouble();
            pct = r.TryGetProperty("shop_discount_pct", out var k) && k.ValueKind == JsonValueKind.Number && k.GetDouble() > 0 ? k.GetDouble() : 25;
        }
        catch (Exception e)
        {
            Log?.LogWarning("shop discount row (save): " + e.Message);
        }
    }

    static double Left() => until - DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    // the client's countdown look in this list: total hours, minutes, seconds ("73:03:34", "07:52:21")
    static string Clock(double left)
    {
        long s = Math.Max(0, (long)left);
        return $"{s / 3600:00}:{s % 3600 / 60:00}:{s % 60:00}";
    }

    static string PathOf(Transform t, Transform root)
    {
        string p = null;
        for (var x = t; x != null && x != root; x = x.parent)
            p = p == null ? x.name : x.name + "/" + p;
        return p;
    }

    // the same child in the copy as the original component's in the template row
    static T Twin<T>(Component orig, Transform srcRoot, Transform copy) where T : Component
    {
        if (orig == null)
            return null;
        string p = PathOf(orig.transform, srcRoot);
        var t = p == null ? copy : copy.Find(p);
        return t != null ? t.GetComponent<T>() : null;
    }

    static void Filled(UIBoosters __0)
    {
        try
        {
            if (__0 == null)
                return;
            window = __0;
            if (Time.unscaledTime - readAt > 5f)
                Read();
            Place(__0);
        }
        catch (Exception e)
        {
            if (!warned)
                Log?.LogWarning("shop discount row: " + e);
            warned = true;
        }
    }

    static void Place(UIBoosters w)
    {
        var v = w.View;
        var content = v != null && v.LeftItemListContentVerticalLayoutGroup != null ? v.LeftItemListContentVerticalLayoutGroup.transform : null;
        if (content == null)
            return;
        bool on = Left() > 0;
        if (row != null && row.transform.parent != content)       // a new window: the old copy went with the old one
            row = null;
        if (row == null && on)
            row = Make(w, content);
        if (row == null)
            return;
        if (row.activeSelf != on)
            row.SetActive(on);
        if (!on)
            return;
        row.transform.SetAsLastSibling();
        if (timeText != null)
            timeText.text = Clock(Left());
        LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
        try { UIBoostersSystem.CheckRollBtnStats(w); } catch (Exception) { }      // the list's up / down buttons know the longer list
    }

    static GameObject Make(UIBoosters w, Transform content)
    {
        var list = w.UILeftBoosterList;
        UIBoosterItem src = null;
        if (list != null)
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                if (it != null && it.GameObject != null && it.View != null && it.GameObject.transform.parent == content)
                {
                    src = it;
                    if (it.GameObject.activeSelf)
                        break;
                }
            }
        if (src == null)
            return null;                    // no row to copy the look from (no booster at all): nothing is drawn
        var sv = src.View;
        var srcRoot = src.GameObject.transform;
        var go = UnityEngine.Object.Instantiate(src.GameObject, content, false);
        go.name = ROW;
        go.SetActive(true);
        var copy = go.transform;
        foreach (var b in go.GetComponentsInChildren<Button>(true))     // the copy's buttons do nothing (no category on the right)
            b.interactable = false;
        var arrow = Twin<Button>(sv.LookBtnButton, srcRoot, copy);
        if (arrow != null)
            arrow.gameObject.SetActive(false);
        var arrowImg = Twin<Image>(sv.ArrowImage, srcRoot, copy);
        if (arrowImg != null)
            arrowImg.gameObject.SetActive(false);
        var sel = Twin<Image>(sv.SelectImgImage, srcRoot, copy);
        if (sel != null)
            sel.gameObject.SetActive(false);
        var name = Twin<TextMeshProUGUI>(sv.NameTextMeshProUGUI, srcRoot, copy);
        if (name != null)
            name.text = Lang.L("Shop discount", "Скидка в магазине");
        var factor = Twin<TextMeshProUGUI>(sv.FactorTextMeshProUGUI, srcRoot, copy);
        if (factor != null)
            factor.text = "-" + pct.ToString("0.00", CultureInfo.InvariantCulture) + "%";
        var num = Twin<TextMeshProUGUI>(sv.NumTextMeshProUGUI, srcRoot, copy);
        if (num != null)
            num.text = "1";
        timeText = Twin<TextMeshProUGUI>(sv.CountDownTextMeshProUGUI, srcRoot, copy);
        var icon = Twin<Image>(sv.IconImage, srcRoot, copy);
        var sp = EventWindow.ItemIcon(LOOT);
        if (icon != null && sp != null)
        {
            icon.sprite = sp;
            icon.preserveAspect = true;
        }
        if (!logged)
        {
            logged = true;
            Log?.LogInfo($"shop discount row: copied from '{src.CurrentBuffType}', name {name != null}, factor {factor != null}, time {timeText != null}, icon {icon != null && sp != null}, {pct}% {Clock(Left())}");
        }
        return go;
    }

    void Update()
    {
        if (Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + 1f;
        try
        {
            if (row == null || window == null)
                return;
            if (window.View == null || !row.activeInHierarchy)
            {
                if (row != null && row.activeSelf && Left() <= 0)
                    row.SetActive(false);
                return;
            }
            if (Time.unscaledTime - readAt > 30f)
                Read();
            if (Left() <= 0)
            {
                Place(window);                       // the discount ended (or the save says so now): the row goes
                return;
            }
            if (timeText != null)
                timeText.text = Clock(Left());
        }
        catch (Exception e)
        {
            if (!warned)
                Log?.LogWarning("shop discount row (tick): " + e.Message);
            warned = true;
            next = Time.unscaledTime + 5f;
        }
    }
}
