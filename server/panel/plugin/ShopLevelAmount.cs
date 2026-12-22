// A quantity for the shop's P.E.T. gears and protocols (user screenshot 2026-12-21: AI-LM1 level 4, "добавь количество при покупке").
// The client's buy panel shows either the level buttons (_levelPanel) or the quantity (_quantityPanel), never both, and a level item is
// always bought as 1. The server already sells any amount of a level (shop.buy: price x amount, one item each, up to 1,000). This adds a
// "- N +" row under the level buttons; the chosen N goes into the ShopItemBuyRequest just before it is written (a prefix on its write),
// and the two price texts show the level's price x N (re-read from the shop's own level data whenever the client changes them).
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module.porting.shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class ShopLevelAmount
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int qty = 1;
    static string loot;                     // the level item the row is for
    static UIShop shop;
    static RectTransform row;
    static TextMeshProUGUI label;
    static int said;
    const int MAX = 1000;                   // shop.EQUIPMENT_MAX
    static readonly Regex NUM = new(@"\d[\d,.\u00a0 ]*\d|\d", RegexOptions.CultureInvariant);

    internal static void Apply(Harmony h)
    {
        var set = AccessTools.Method(typeof(UIShopSystem), nameof(UIShopSystem.SetRightNumberLevel));
        var click = AccessTools.Method(typeof(UIShopSystem), nameof(UIShopSystem.ClickToggle));
        var write = AccessTools.Method(typeof(ShopItemBuyRequest), nameof(ShopItemBuyRequest.write));
        if (set == null || click == null || write == null)
            throw new MissingMethodException("UIShopSystem.SetRightNumberLevel / ClickToggle / ShopItemBuyRequest.write");
        h.Patch(set, postfix: new HarmonyMethod(typeof(ShopLevelAmount), nameof(AfterSet)));
        h.Patch(click, postfix: new HarmonyMethod(typeof(ShopLevelAmount), nameof(AfterClick)));
        h.Patch(write, prefix: new HarmonyMethod(typeof(ShopLevelAmount), nameof(BeforeWrite)));
    }

    static bool LevelItem(string l) => l != null && (l.StartsWith("equipment_petgear_", StringComparison.Ordinal)
                                                     || l.StartsWith("equipment_aiprotocol_", StringComparison.Ordinal));

    static void AfterSet(UIShop __0) => Refresh(__0, true);

    static void AfterClick(UIShop __0) => Refresh(__0, false);

    static void Refresh(UIShop s, bool newItem)
    {
        try
        {
            var v = s?.View;
            string l = s?.ShopItemInfo?.lootId;
            var panel = v?.LevelPanelTransform;
            bool on = panel != null && panel.gameObject.activeInHierarchy && LevelItem(l);
            if (!on)
            {
                if (row != null)
                    row.gameObject.SetActive(false);
                loot = null;
                qty = 1;
                return;
            }
            shop = s;
            if (newItem && l != loot)
                qty = 1;
            loot = l;
            if (row == null || row.parent != panel)
                Build(panel);
            row.gameObject.SetActive(true);
            Show();
        }
        catch (Exception e)
        {
            if (said++ < 5)
                Log?.LogWarning("shop quantity: " + e.Message);
        }
    }

    static void Build(Transform panel)
    {
        if (row != null)
            UnityEngine.Object.Destroy(row.gameObject);
        // under the level buttons and their arrows (the list starts 67 below the panel's top, 4 buttons of 17 + 3 and the arrow row)
        row = HudKit.Box(panel, "oo_quantity", 4, 168, 112, 20);
        Btn(row, 0, "−", () => Change(qty >= 10 && Input.GetKey(KeyCode.LeftShift) ? -10 : -1));
        label = HudKit.Text(row, "n", 24, 0, 64, 20, 13, Color.white, TextAlignmentOptions.Center, true);
        Btn(row, 90, "+", () => Change(Input.GetKey(KeyCode.LeftShift) ? 10 : 1));
    }

    static void Btn(Transform p, float x, string text, Action click)
    {
        var img = HudKit.Img(p, "b" + text, x, 0, 22, 20, null, new Color(0.12f, 0.32f, 0.45f, 0.95f), true);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;
        b.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)(() =>
        {
            try { click(); }
            catch (Exception e) { Log?.LogWarning("shop quantity (click): " + e.Message); }
        }));
        var t = HudKit.Text(img.transform, "t", 0, 0, 22, 20, 14, Color.white, TextAlignmentOptions.Center, true);
        t.text = text;
    }

    static void Change(int d)
    {
        qty = Math.Max(1, Math.Min(MAX, qty + d));
        Show();
    }

    // the count and the prices: the level's own price (the shop's level data) x the count
    static void Show()
    {
        if (label != null)
            label.text = "× " + qty;
        var v = shop?.View;
        if (v == null)
            return;
        double unit = 0;
        try
        {
            var data = shop.Data;
            string lv = shop.ItemLevel;
            if (data != null && lv != null && data.ContainsKey(lv))
                unit = data[lv].price;
        }
        catch (Exception) { }
        if (unit <= 0)
            return;
        string total = ((long)Math.Round(unit * qty)).ToString("N0", CultureInfo.InvariantCulture);
        Put(v.RightPriceTextTextMeshProUGUI, total);
        Put(v.MidPriceTextTextMeshProUGUI, total);
    }

    static void Put(TextMeshProUGUI t, string n)
    {
        if (t == null || string.IsNullOrEmpty(t.text))
            return;
        var m = NUM.Match(t.text);
        if (m.Success)
            t.text = t.text.Substring(0, m.Index) + n + t.text.Substring(m.Index + m.Length);
    }

    // the count into the purchase request of the item the row is for
    static void BeforeWrite(ShopItemBuyRequest __instance)
    {
        try
        {
            if (__instance == null || qty <= 1 || loot == null || __instance.lootId != loot || row == null || !row.gameObject.activeInHierarchy)
                return;
            if (said++ < 5)
                Log?.LogInfo($"shop quantity: {loot} level {__instance.level} x{qty}");
            __instance.amount = qty;
        }
        catch (Exception e)
        {
            if (said++ < 5)
                Log?.LogWarning("shop quantity (request): " + e.Message);
        }
    }
}
