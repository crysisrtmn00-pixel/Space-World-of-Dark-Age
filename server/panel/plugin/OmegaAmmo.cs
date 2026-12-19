// Omega AutoTactic window, PREPARATION tab: every laser ammo and rocket the shop sells (user request 2026-12-19 with a screenshot of the
// tab, "добавь все боеприпасы в омега": the tab offered 4 laser ammo kinds and 6 rockets only).
// The client's prefab (UIAssistant > body > PreparationPanel > setting) has a fixed row under each text: _boxPanel (View.BoxPanelTransform:
// LCB-10, MCB-25, MCB-50, SAB-50) and _rocketPanel (View.RocketPanelTransform: R-310, ECO-10, HSTRM-01, PLT-2026, PLT-2021, PLT-3030), each
// kind a 30x40 Toggle NAMED BY ITS LOOT ID (icon in Image/icon, check box in Background) laid out by a HorizontalLayoutGroup (spacing 5) that
// a ContentSizeFitter sizes. The client's own code is generic over those children (1.1.120): UIAssistantSystem.UpdatePreparation (from
// UpdateInfo, on every showing) ticks each child whose name the settings' Lasers / Rockets list holds and gives it the item's tooltip;
// ApplySetting (SAVE) writes the ticked names back (every child, hidden ones too) into PlayerPrefs AutoAFKData and the server's save; the
// autopilot buys the item bar's SELECTED ammo when its list holds it (HangUpAI.HandleAutoBuy: laser ammo under 1,000 -> 10,000, rockets
// and launcher rockets under 100 -> 500, as the tab's texts say). So a toggle more, named by its loot id, is all a kind needs.
// The server (autopilot.ammo_msgs) sends the kinds its shop sells now in a LegacyModule line "0|OO|OMEGA|{"l": [...], "r": [...]}" right
// before each answered AutopilotInfoCommand (also at login): its own prefix on LegacyModuleHandler.Handle takes it (BigNumbers.Line passes
// lines it does not know).
//   O1 prefix on UpdatePreparation: before the client ticks the toggles, each panel gets a copy of its first toggle for every sold kind it
//      lacks (named by the loot id, its picture as the prefab's own toggles have it: the Items atlas's "<last part>_30x30"); kinds the shop
//      does not sell now (an event's ammo after the event, a product the World Editor took off sale) are hidden, their choice kept as it is.
//      The prefab's kinds stay first in their order, the others follow in the shop's order. Rows of at most PER_ROW toggles (35 px apart, as
//      the prefab), centred where the prefab's row was centred; the layout group and the fitter are switched off for that. Rows past the
//      first move the rocket text and row, and the skill section under them, down as much (ROW each; the tab has room for two extra rows
//      above SAVE / APPLY&START).
//   O2 the line while the window is open (the server answers the window's own request after the client drew the tab): the panels are made
//      again, the new toggles ticked from the window's data (the client's next UpdatePreparation gives them their tooltips).
// Without a line (an older server) the tab stays the client's own.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class OmegaAmmo
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string TAG = "0|OO|OMEGA|";
    const int PER_ROW = 13;                     // 13 x 35 - 5 = 450 px in the 500 px tab (the server's 12 rockets fit one row)
    const float STEP = 35f, ROW = 46f;          // the prefab's step (30 px toggle + spacing 5) and row (its panels are 46.35 high)

    static string[] lasers, rockets;            // the server's last line (null: none yet, the prefab's rows stay)
    static int lines, made, said, warned;
    static UIAssistant ui;                      // the window UpdatePreparation last ran for (O2)
    static readonly HashSet<string> noIcon = new();

    sealed class Place                          // a window's prefab places, taken before anything moved them
    {
        internal float LaserCentre, RocketCentre, RocketTextY, RocketPanelY, SkillY;
        internal RectTransform RocketText, Skill;
    }

    static readonly Dictionary<int, Place> places = new();

    internal static void Apply(Harmony h)
    {
        var prep = AccessTools.Method(typeof(UIAssistantSystem), nameof(UIAssistantSystem.UpdatePreparation), new[] { typeof(UIAssistant) });
        var line = AccessTools.Method(typeof(LegacyModuleHandler), nameof(LegacyModuleHandler.Handle));
        Plugin.Find(prep, line);
        h.Patch(prep, prefix: new HarmonyMethod(typeof(OmegaAmmo), nameof(Prep)));
        h.Patch(line, prefix: new HarmonyMethod(typeof(OmegaAmmo), nameof(Line)));
    }

    // ------------------------------------------------------------ the server's line
    static bool Line(LegacyModule __0)
    {
        string text;
        try
        {
            text = __0?.message;
        }
        catch (Exception)
        {
            return true;
        }
        if (text == null || !text.StartsWith(TAG, StringComparison.Ordinal) || text.Length <= TAG.Length || text[TAG.Length] != '{')
            return true;                                          // (rv7) the tag's MAPS / ON lines are OmegaGate's (every prefix runs)
        Take(text.Substring(TAG.Length));
        return false;
    }

    internal static void Take(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            lasers = Read(doc.RootElement, "l");
            rockets = Read(doc.RootElement, "r");
            lines++;
            if (said++ < 4)
                Log?.LogInfo($"omega ammo: the shop sells {lasers.Length} laser ammo kinds, {rockets.Length} rockets " +
                             $"({string.Join(" ", Short(lasers))} | {string.Join(" ", Short(rockets))})");
        }
        catch (Exception e)
        {
            Warn("line", e);
            return;
        }
        try
        {
            if (ui != null && ui.IsOpen && ui.View != null)
                Build(ui, true);                                  // O2
        }
        catch (Exception e)
        {
            Warn("open window", e);
        }
    }

    static string[] Read(JsonElement e, string key)
    {
        var list = new List<string>();
        if (e.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var x in a.EnumerateArray())
                if (x.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(x.GetString()) && !list.Contains(x.GetString()))
                    list.Add(x.GetString());
        return list.ToArray();
    }

    static IEnumerable<string> Short(string[] loots)
    {
        foreach (var l in loots)
            yield return l.Substring(l.LastIndexOf('_') + 1);
    }

    // ------------------------------------------------------------ O1
    static void Prep(UIAssistant __0)
    {
        try
        {
            ui = __0;
            Build(__0, false);
        }
        catch (Exception e)
        {
            Warn("tab", e);
        }
    }

    // fresh: tick the toggles made now from the window's data (O2; in O1 the client ticks every toggle right after)
    static void Build(UIAssistant a, bool fresh)
    {
        var v = a?.View;
        if (v == null || lasers == null || rockets == null)
            return;
        var lp = v.BoxPanelTransform?.TryCast<RectTransform>();
        var rp = v.RocketPanelTransform?.TryCast<RectTransform>();
        if (lp == null || rp == null)
            return;
        var p = PlaceOf(v, lp, rp);
        var data = fresh ? a.Data : null;
        int rowsL = Fill(lp, lasers, p.LaserCentre, data?.Lasers);
        int rowsR = Fill(rp, rockets, p.RocketCentre, data?.Rockets);
        float dl = (rowsL - 1) * ROW, dr = (rowsR - 1) * ROW;
        MoveY(p.RocketText, p.RocketTextY - dl);
        MoveY(rp, p.RocketPanelY - dl);
        MoveY(p.Skill, p.SkillY - dl - dr);
    }

    static Place PlaceOf(UIAssistantViewComponent v, RectTransform lp, RectTransform rp)
    {
        int id = lp.GetInstanceID();
        if (places.TryGetValue(id, out var p))
            return p;                                             // never taken again: the parts have moved since
        p = new Place
        {
            LaserCentre = lp.anchoredPosition.x + lp.sizeDelta.x / 2f,
            RocketCentre = rp.anchoredPosition.x + rp.sizeDelta.x / 2f,
            RocketPanelY = rp.anchoredPosition.y,
            RocketText = lp.parent?.Find("RocketText")?.TryCast<RectTransform>(),
            Skill = v.PreparationPanelTransform?.Find("skillsetting")?.TryCast<RectTransform>(),
        };
        p.RocketTextY = p.RocketText != null ? p.RocketText.anchoredPosition.y : 0f;
        p.SkillY = p.Skill != null ? p.Skill.anchoredPosition.y : 0f;
        places[id] = p;                                           // one per window object (a few per session)
        Log?.LogInfo($"omega ammo: the tab's rows centred at x {p.LaserCentre:0.#} / {p.RocketCentre:0.#}, rocket text y {p.RocketTextY:0.#}, " +
                     $"rocket row y {p.RocketPanelY:0.#}, skills y {p.SkillY:0.#}" + (p.RocketText == null || p.Skill == null ? " (a part not found)" : ""));
        return p;
    }

    static void MoveY(RectTransform t, float y)
    {
        if (t != null && Math.Abs(t.anchoredPosition.y - y) > 0.01f)
            t.anchoredPosition = new Vector2(t.anchoredPosition.x, y);
    }

    // the panel's toggles = the sold kinds; laid out in rows; -> the number of rows
    static int Fill(RectTransform panel, string[] want, float centre, Il2CppSystem.Collections.Generic.List<string> data)
    {
        Transform first = null;
        var have = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < panel.childCount; i++)
        {
            var c = panel.GetChild(i);
            have.Add(c.name);
            if (first == null && c.GetComponent<Toggle>() != null)
                first = c;
        }
        if (first == null)
            return 1;
        foreach (var loot in want)
        {
            if (have.Contains(loot))
                continue;
            var sp = Icon(loot);
            if (sp == null)
                continue;                                         // no picture: a blank toggle would say nothing (logged once)
            var go = UnityEngine.Object.Instantiate(first.gameObject, panel, false);
            go.name = loot;
            var icon = go.transform.Find("Image/icon")?.GetComponent<Image>();
            if (icon != null)
                icon.sprite = sp;
            var t = go.GetComponent<Toggle>();
            if (t != null)
                t.isOn = data != null && data.Contains(loot);
            have.Add(loot);
            made++;
        }
        var sold = new HashSet<string>(want, StringComparer.Ordinal);
        var shown = new List<RectTransform>();
        for (int i = 0; i < panel.childCount; i++)
        {
            var c = panel.GetChild(i);
            bool on = sold.Contains(c.name) && c.GetComponent<Toggle>() != null;
            if (c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
            var rt = on ? c.TryCast<RectTransform>() : null;
            if (rt != null)
                shown.Add(rt);
        }
        var lg = panel.GetComponent<LayoutGroup>();
        if (lg != null && lg.enabled)
            lg.enabled = false;
        var fit = panel.GetComponent<ContentSizeFitter>();
        if (fit != null && fit.enabled)
            fit.enabled = false;
        int n = shown.Count, rows = Math.Max(1, (n + PER_ROW - 1) / PER_ROW), per = Math.Max(1, (n + rows - 1) / rows);
        float width = n > 0 ? Math.Min(n, per) * STEP - (STEP - 30f) : 0f;
        panel.sizeDelta = new Vector2(width, rows * ROW);
        panel.anchoredPosition = new Vector2(centre - width / 2f, panel.anchoredPosition.y);
        for (int k = 0; k < n; k++)
        {
            int r = k / per, col = k % per, inRow = Math.Min(per, n - r * per);
            float rowWidth = inRow * STEP - (STEP - 30f);
            shown[k].anchoredPosition = new Vector2((width - rowWidth) / 2f + col * STEP, -r * ROW);
        }
        return rows;
    }

    // the kind's picture as the prefab's own toggles have it: the Items atlas's "<the loot id's last part>_30x30" (the prefab's LCB-10 icon
    // is lcb-10_30x30, R-310's r-310_30x30; ItemVo.GetLoot30X30 names them so), else the item bar's (atlas itemControlmenu, sprite = the
    // loot id; UIItemSystem.SplitIconIdToSprite); every laser ammo and rocket of 1.1.120 has both
    static Sprite Icon(string loot)
    {
        Sprite s = null;
        for (int way = 0; way < 2 && s == null; way++)
        {
            try
            {
                s = way == 0 ? IconHelper.LoadIconSprite("Items", loot.Substring(loot.LastIndexOf('_') + 1) + "_30x30")
                             : UIItemSystem.SplitIconIdToSprite(loot);
            }
            catch (Exception e)
            {
                if (warned++ < 4)
                    Log?.LogWarning("omega ammo: icon " + loot + ": " + e.Message);
            }
        }
        if (s == null)
            s = EventWindow.ItemIcon(loot);                       // any atlas by the panel's names as the last way
        if (s == null && noIcon.Add(loot))
            Log?.LogWarning("omega ammo: no picture for " + loot + ": not offered on the tab");
        return s;
    }

    static void Warn(string where, Exception e)
    {
        if (warned++ < 8)
            Log?.LogWarning($"omega ammo ({where}): {e.Message}");
    }

    // ------------------------------------------------------------ LiveCheck (part "omegaammo")
    internal static UIAssistant Window() => ui;

    internal static string Report()
    {
        var sb = new StringBuilder();
        sb.Append($"lines {lines}, toggles made {made}, server lasers {(lasers == null ? "none" : string.Join(",", Short(lasers)))}, " +
                  $"rockets {(rockets == null ? "none" : string.Join(",", Short(rockets)))}");
        var v = ui?.View;
        if (v == null)
            return sb.Append("; no window").ToString();
        try
        {
            sb.Append($"; window open {ui.IsOpen}, tab shown {v.PreparationPanelTransform?.gameObject.activeInHierarchy}");
            foreach (var (label, t) in new[] { ("lasers", v.BoxPanelTransform), ("rockets", v.RocketPanelTransform) })
            {
                var rt = t?.TryCast<RectTransform>();
                if (rt == null)
                    continue;
                sb.Append($"; {label} panel at ({rt.anchoredPosition.x:0.#},{rt.anchoredPosition.y:0.#}) {rt.sizeDelta.x:0.#}x{rt.sizeDelta.y:0.#}:");
                for (int i = 0; i < rt.childCount; i++)
                {
                    var c = rt.GetChild(i);
                    var cr = c.TryCast<RectTransform>();
                    var tg = c.GetComponent<Toggle>();
                    var ic = c.Find("Image/icon")?.GetComponent<Image>();
                    string nm = c.name.Substring(c.name.LastIndexOf('_') + 1);
                    sb.Append($" [{nm} {(c.gameObject.activeSelf ? "shown" : "hidden")} {(tg != null && tg.isOn ? "ticked" : "-")} " +
                              $"@{cr?.anchoredPosition.x:0.#},{cr?.anchoredPosition.y:0.#} icon {(ic?.sprite != null ? ic.sprite.name : "none")}]");
                }
            }
            var rtx = v.BoxPanelTransform?.parent?.Find("RocketText")?.TryCast<RectTransform>();
            var sk = v.PreparationPanelTransform?.Find("skillsetting")?.TryCast<RectTransform>();
            sb.Append($"; rocket text y {rtx?.anchoredPosition.y:0.#}, skills y {sk?.anchoredPosition.y:0.#}");
            var d = ui.Data;
            if (d != null)
                sb.Append($"; window data Lasers [{Join(d.Lasers)}] Rockets [{Join(d.Rockets)}]");
        }
        catch (Exception e)
        {
            sb.Append("; report: " + e.Message);
        }
        return sb.ToString();
    }

    internal static string Join(Il2CppSystem.Collections.Generic.List<string> l)
    {
        if (l == null)
            return "";
        var parts = new List<string>();
        for (int i = 0; i < l.Count; i++)
            parts.Add(l[i]);
        return string.Join(",", Short(parts.ToArray()));
    }
}
