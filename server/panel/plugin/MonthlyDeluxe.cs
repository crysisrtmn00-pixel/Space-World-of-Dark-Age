// The "Monthly Deluxe" (VIP pack of the month) window bought with the bonus-box euro jackpot (user request 2026-12-18: "добавить за евро
// джекпот"). The window (UIMonthlyDeluxeSystem.RefView) shows the buy view while no subscription runs: the overlay text and the Buy button;
// the button opens the payment page, which the server answers by opening the shop on the Monthly Deluxe Pack (server payment.py) priced in
// euro of the jackpot (Game Setting monthly_deluxe_price, shop.DELUXE_PACKAGE). Here the button says that price ("BUY · 10 €") and the
// overlay text gets a line on what pays it, both again on every RefView (the price can change while the game runs: the save's settings
// file, PanelSettings). With a subscription running the client shows its rewards, claim button and end time itself.
// Extend (in-game check 2026-12-19: while a pass runs RefView hides the buy view, Buy with it, so one more pack, +30 days, was only to be
// had from the shop's Extras tab): under Claim, in the group the client shows only while a pass runs (the claim button's parent, with
// the end time), a copy of the Buy button (its look and font) says "EXTEND · 10 €". Its click is the hidden Buy button's own (its
// listener: JavascriptHelper.OpenWebUrl PAY_TYPE MonthlyDeluxe), so the purchase goes the same way as Buy: the payment page, the server
// opens the shop on the pack, the shop's Buy and the client's confirmation. Prefab UIMonthlyDeluxe: body 608 x 676, the claim group at
// (23.67, -214.54) 315 x 99, Claim (-23.18, -29.84) 174 x 39 in it: under Claim 74 px of the body are free, the copy takes 39 + 8.
using System;
using System.Globalization;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

static class MonthlyDeluxePrice
{
    internal static BepInEx.Logging.ManualLogSource Log;
    const string SETTING = "monthly_deluxe_price";
    const int STANDARD = 10;                              // settings.py SCHEMA default
    const string SEP = " · ";
    const string TIP = "\n<size=85%>";                // the overlay text's added line (TextMeshPro rich text)
    internal const string EXTEND = "openorbit_deluxe_extend";      // the Extend button (a copy of Buy) under Claim
    const float GAP = 8f;                                 // between Claim and Extend (prefab units)
    static bool logged, warned, extendMade, extendWarned;
    static string shown;                                  // the last state logged
    static string extendShown;                            // the Extend label logged last

    internal static void Apply(Harmony h)
    {
        var target = AccessTools.Method(typeof(UIMonthlyDeluxeSystem), nameof(UIMonthlyDeluxeSystem.RefView));
        Plugin.Find(target);
        h.Patch(target, postfix: new HarmonyMethod(typeof(MonthlyDeluxePrice), nameof(After)));
    }

    static string Euro() => Math.Max(0, PanelSettings.Level(SETTING, STANDARD)).ToString(CultureInfo.InvariantCulture) + " €";

    static void After(UIMonthlyDeluxe self)
    {
        try
        {
            var c = self?.MonthlyDeluxeComponent;
            var v = self?.View;
            if (c == null || v == null)
                return;
            // the window's state in the log when it changes (the live check: subscription, claimable, the 30 days, seconds left)
            string state = $"pass {c.HasPass}, claimable {c.Claimable}, rows {(c.Rewards == null ? -1 : c.Rewards.Count)}, ends in {c.Timer} s";
            if (state != shown)
            {
                shown = state;
                Log?.LogInfo("Monthly Deluxe window: " + state);
            }
            string euro = Euro();
            if (c.HasPass)
            {
                Extend(v, euro);
                return;
            }
            var label = v.BuyLabelTextMeshProUGUI;
            if (label != null)
            {
                string own = label.text ?? "";
                int cut = own.IndexOf(SEP, StringComparison.Ordinal);       // set by an earlier RefView: the client's own word stays
                label.text = (cut >= 0 ? own.Substring(0, cut) : own) + SEP + euro;
            }
            var tip = v.ButTipTextMeshProUGUI;
            if (tip != null)
            {
                string line = Lang.F("Price: {0} from the euro jackpot.", "Цена: {0} из евро-джекпота.", euro);
                string own = tip.text ?? "";
                int cut = own.IndexOf(TIP, StringComparison.Ordinal);       // the line of an earlier RefView
                tip.text = (cut >= 0 ? own.Substring(0, cut) : own) + TIP + line + "</size>";
            }
            if (!logged)
            {
                logged = true;
                Log?.LogInfo("Monthly Deluxe window: buy for " + euro + " of the euro jackpot");
            }
        }
        catch (Exception e)
        {
            if (!warned)
            {
                warned = true;
                Log?.LogWarning("Monthly Deluxe window price: " + e.Message);
            }
        }
    }

    // the Extend button of a window, made on the first RefView with a pass (null: not made yet, or the window lacks Buy / Claim)
    internal static UnityEngine.UI.Button ExtendButton(UIMonthlyDeluxeViewComponent v)
    {
        var parent = v?.ClaimButton != null ? v.ClaimButton.transform.parent : null;
        var found = parent != null ? parent.Find(EXTEND) : null;
        return found != null ? found.GetComponent<UnityEngine.UI.Button>() : null;
    }

    // with a pass: the Extend button under Claim (made once per window), its place and its label with the price
    static void Extend(UIMonthlyDeluxeViewComponent v, string euro)
    {
        try
        {
            var claim = v.ClaimButton;
            var buy = v.BuyButton;
            var group = claim != null ? claim.transform.parent : null;   // shown by the client only while a pass runs (RefView)
            if (group == null || buy == null)
                return;
            var btn = ExtendButton(v);
            if (btn == null)
            {
                var go = UnityEngine.Object.Instantiate(buy.gameObject, group, false);
                go.name = EXTEND;
                btn = go.GetComponent<UnityEngine.UI.Button>();
                if (btn == null)
                {
                    UnityEngine.Object.Destroy(go);
                    return;
                }
                btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();            // none of the client's listeners copied
                var hidden = buy;
                btn.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)(() => Clicked(hidden)));
                btn.interactable = true;
                var label = go.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null)
                {
                    float size = label.fontSize > 1f ? label.fontSize : 15f;      // Buy's own size (prefab: 15)
                    label.enableWordWrapping = false;                    // a long word gets smaller, it does not wrap (the button is 174 wide)
                    label.fontSizeMax = size;                            // never larger than Buy's text
                    label.fontSizeMin = size * 0.6f;
                    label.enableAutoSizing = true;
                }
                go.SetActive(true);
                if (!extendMade)
                {
                    extendMade = true;
                    Log?.LogInfo("Monthly Deluxe window: Extend button made under Claim (a copy of Buy; its click is Buy's own)");
                }
            }
            Place(btn.GetComponent<RectTransform>(), claim.GetComponent<RectTransform>());
            var text = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                string want = Lang.F("EXTEND · {0}", "ПРОДЛИТЬ · {0}", euro);
                if (text.text != want)
                    text.text = want;
                if (want != extendShown)
                {
                    extendShown = want;
                    Log?.LogInfo("Monthly Deluxe window: extend for " + euro + " of the euro jackpot, label '" + want + "'");
                }
            }
        }
        catch (Exception e)
        {
            if (!extendWarned)
            {
                extendWarned = true;
                Log?.LogWarning("Monthly Deluxe window: Extend button: " + e.Message);
            }
        }
    }

    // Claim's size and anchors, one button height + GAP lower (inside the claim group, like Claim)
    static void Place(RectTransform rt, RectTransform claim)
    {
        if (rt == null || claim == null)
            return;
        rt.anchorMin = claim.anchorMin;
        rt.anchorMax = claim.anchorMax;
        rt.pivot = claim.pivot;
        rt.sizeDelta = claim.sizeDelta;
        rt.localScale = claim.localScale;
        var p = claim.anchoredPosition;
        rt.anchoredPosition = new Vector2(p.x, p.y - claim.rect.height - GAP);
    }

    // the hidden Buy button's own click: the payment page, which the server answers with the shop on the pack (payment.py)
    static void Clicked(UnityEngine.UI.Button buy)
    {
        try
        {
            Log?.LogInfo("Monthly Deluxe window: Extend pressed (" + Euro() + "): the window's Buy -> payment page -> the shop on the pack");
            if (buy != null)
                buy.onClick.Invoke();
        }
        catch (Exception e)
        {
            Log?.LogWarning("Monthly Deluxe window: Extend click: " + e.Message);
        }
    }
}
