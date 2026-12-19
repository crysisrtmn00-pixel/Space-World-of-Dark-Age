// The client's own labels that its code never puts into the player's language (in-game check 2026-12-19, Russian client: the shop's
// green button read "Buy", the amount box "Quantity"). The UIShop prefab's right column holds "Buy" (_rightBuyBtn/Text), "Quantity"
// (_quantityPanel/Text) and "Level" (_levelPanel/Text) as fixed English text: unlike the prefab's other labels they have no localization
// component (category + textId), and UIShopSystem never writes them (1.1.120: no buy / quantity key in its code; '_rightBuyBtn' is read
// only by UIShopViewComponentAwakeSystem.Awake). When the shop window opens they get the client's own words from its language files
// (LocalizationManager, every language the client has): resource shop_kaufen "Купить" (flashres sp_buy-button if missing), flashres
// lab_count "Кол-во", resource_system header_level_tooltip "Уровень" (resource hangar_overview_level if missing). The hook is
// UIShopSystem.ShopWindowInfo: 1.1.120's UIShopEventHandler.OnShowWindow calls it directly on every opening (UpdateWindow too), while
// UIShopSystem.ShowWindow has no caller in the client's code at all.
// A label that holds anything else than the prefab's English or our last word (the client or another patch wrote it) is left alone.
// (The clan window's title "Clan" is the server's menu key: player_profile.MENU_TEXT_KEYS.)
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

static class ClientTexts
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static readonly Dictionary<string, string> last = new();          // the prefab's English -> the word this patch put there last
    static string said;                                                // the words last logged (one line per language)

    // the prefab's English -> the client's keys of the same word (the first one the client has wins)
    static readonly (string key, Category cat)[] BUY = { ("shop_kaufen", Category.Resource), ("sp_buy-button", Category.None) },
        QUANTITY = { ("lab_count", Category.None), ("quantity", Category.Resource_equipment_ui) },
        LEVEL = { ("header_level_tooltip", Category.Resource_system), ("hangar_overview_level", Category.Resource) };

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(UIShopSystem), "ShopWindowInfo");
        if (m == null)
            throw new MissingMethodException("UIShopSystem.ShopWindowInfo");
        h.Patch(m, postfix: new HarmonyMethod(typeof(ClientTexts), nameof(ShopShown)));
    }

    static void ShopShown(UIShop self)
    {
        try
        {
            var v = self?.View;
            if (v == null)
                return;
            string a = Set(Child(v.RightBuyBtnButton != null ? v.RightBuyBtnButton.transform : null), "Buy", BUY),
                b = Set(Child(v.QuantityPanelTransform), "Quantity", QUANTITY),
                c = Set(Child(v.LevelPanelTransform), "Level", LEVEL);
            string now = $"Buy -> '{a}', Quantity -> '{b}', Level -> '{c}'";
            if (now != said)
            {
                said = now;
                Log?.LogInfo("client texts: shop " + now);
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("client texts: shop labels not set: " + e.Message);
        }
    }

    // the label: the child "Text" of the button / panel (the prefab's layout)
    static TextMeshProUGUI Child(Transform t)
    {
        var x = t != null ? t.Find("Text") : null;
        return x != null ? x.GetComponent<TextMeshProUGUI>() : null;
    }

    // the label in the client's language when it still holds the prefab's English (or our last word); what it shows after
    static string Set(TextMeshProUGUI t, string en, (string key, Category cat)[] keys)
    {
        if (t == null)
            return "-";
        string now = t.text;
        if (now != en && !(last.TryGetValue(en, out var mine) && now == mine))
            return now;                                                 // the client's own text: not ours to change
        string s = Client(keys) ?? en;
        if (s != now)
            t.text = s;
        last[en] = s;
        return s;
    }

    static string Client((string key, Category cat)[] keys)
    {
        foreach (var (key, cat) in keys)
            try
            {
                if (!LocalizationManager.HasTranslation(key, cat))
                    continue;
                string s = LocalizationManager.GetTextById(key, cat);
                if (!string.IsNullOrWhiteSpace(s) && s != key && s.IndexOf('%') < 0)
                    return s.Trim();
            }
            catch (Exception)
            {
            }
        return null;
    }
}
