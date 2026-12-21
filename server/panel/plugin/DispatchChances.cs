// The Expedition (Dispatch) window's "Chance" popup of a retriever (player screenshot 52, 2026-12-20: the Amount column showed white
// squares for Solidus, EP, Diametrion, Polychromium … and a gold coin for Permit / Permit Plus / Prime Coupon instead of amounts).
//   How the 1.1.121 client fills a row (UIChanceItemSystem.Initialization(item, DispatchRewardVo), disassembled): the amount is only a
//   picture, sprite "dispatch_amount_{amount}_30x30" of the Dispatch atlas into View.AmountImage (a handful exist: 1 = the gold coin;
//   any other number = no sprite = a white square), the chance a word, "dispatch_tooltip_description_dropChance-{chance}" (class 1..5)
//   into View.ChanceTextMeshProUGUI. The server (dispatch.reward_package) now sends the real amount and the chance class; this postfix
//   hides the picture and writes the amount as text in its place, in the chance column's font: "150", "1.000", an event item's range
//   (sent as -(min << 16 | max)) as "65 - 80".
//   The row cells are reused (UIDispatchChanceSystem.GetChanceItem): our text child is found again by its name and rewritten each time.
// The retriever row's "Dispatch drop chances" tooltip is an English literal in the client's code (UIDispatchInfoItemSystem.Initialization
// -> ToolTipComponentSystem.ShowTooltipOnMouse); the client has the same text in every language as "dispatch_label_chances_retriever"
// (ru "Шанс получить (экспедиция)"): a prefix swaps the literal for it.
using System;
using System.Globalization;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

static class DispatchChances
{
    internal static BepInEx.Logging.ManualLogSource Log;
    const string CHILD = "oo_amount";
    const string TOOLTIP_EN = "Dispatch drop chances";
    static int warned;
    static string tooltip;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(UIChanceItemSystem), "Initialization");
        if (m == null)
            throw new MissingMethodException("UIChanceItemSystem.Initialization");
        h.Patch(m, postfix: new HarmonyMethod(typeof(DispatchChances), nameof(After)));
        int tips = 0;
        foreach (var t in AccessTools.GetDeclaredMethods(typeof(ToolTipComponentSystem)))
        {
            if (t.Name != "ShowTooltipOnMouse")
                continue;
            var ps = t.GetParameters();
            int i = Array.FindIndex(ps, p => p.Name == "message" && p.ParameterType == typeof(string));
            if (i != 1 && i != 2)
                continue;
            h.Patch(t, prefix: new HarmonyMethod(typeof(DispatchChances), i == 1 ? nameof(Tip1) : nameof(Tip2)));
            tips++;
        }
        Log?.LogInfo($"dispatch chances: amount column as text, tooltip translated ({tips} tooltip methods)");
    }

    static void After(UIChanceItem __0, DispatchRewardVo __1)
    {
        try
        {
            var mod = __1?.RewardModule;
            var v = __0?.View;
            if (mod == null || v == null)
                return;
            var img = v.AmountImage;
            var src = v.ChanceTextMeshProUGUI;
            if (img == null || src == null)
                return;
            img.enabled = false;                                // the picture (white square / coin); its children still draw
            var tr = img.transform.Find(CHILD);
            TextMeshProUGUI t;
            if (tr == null)
            {
                var go = new GameObject(CHILD);
                go.layer = img.gameObject.layer;
                var rt = go.AddComponent<RectTransform>();
                rt.SetParent(img.transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                t = go.AddComponent<TextMeshProUGUI>();
                t.font = src.font;
                t.fontSharedMaterial = src.fontSharedMaterial;
                t.fontSize = src.fontSize;
                t.fontStyle = src.fontStyle;
                t.color = src.color;
                t.alignment = TextAlignmentOptions.Center;
                t.enableWordWrapping = false;
                t.overflowMode = TextOverflowModes.Overflow;
                t.raycastTarget = false;
            }
            else
                t = tr.GetComponent<TextMeshProUGUI>();
            if (t != null)
                t.text = Amount(mod.amount);
        }
        catch (Exception e)
        {
            if (warned++ < 3)
                Log?.LogWarning("dispatch chances: amount text failed: " + e.Message.Split('\n')[0]);
        }
    }

    // an amount; a range min..max comes as -(min << 16 | max) (dispatch.range_amount)
    static string Amount(int n)
    {
        if (n >= 0)
            return Num(n);
        int x = -n;
        return Num(x >> 16) + " - " + Num(x & 0xFFFF);
    }

    static string Num(long n) => n.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

    static void Tip1(ref string __1) => Swap(ref __1);
    static void Tip2(ref string __2) => Swap(ref __2);

    static void Swap(ref string message)
    {
        if (message != TOOLTIP_EN)
            return;
        if (tooltip == null)                                    // looked up until the client's texts answer (then kept)
        {
            foreach (var cat in new[] { (Category)11, Category.Resource, Category.None })
                try
                {
                    string s = LocalizationManager.GetTextById("dispatch_label_chances_retriever", cat);
                    if (!string.IsNullOrWhiteSpace(s) && s != "dispatch_label_chances_retriever")
                    {
                        tooltip = s.Trim();
                        break;
                    }
                }
                catch (Exception)
                {
                }
        }
        if (tooltip != null)
            message = tooltip;
    }
}
