// Galaxy Gates window: the parts needed from the server, a 1,000 energy amount, Kronos's list in the client's language (2026-12-20).
// Player screenshots 2026-12-20 (shots_1220 55, 57, 58):
//  1. Hermes "406 / 264" with 999 parts set in the World Editor ("в редакторе поставил 999 частей а отображается в игре 264 почини и если я
//     поменяю число частей то пусть поменяется автоматом и в космосе"). The client takes a gate's total from its own code:
//     GalaxyGateComponentSystem.GetGateMaxPartsCount (a switch with the original numbers; ParseInitUserData builds every GateVo with it, the
//     window's "n / total" is RefProgress with GateVo.PartsTotal), and GateTwelve gave Hermes a fixed 264. The server now sends every
//     gate's total in a LegacyModule line "0|OO|GGPARTS|<gate id>:<parts>;..." right before each builder info it answers
//     (galaxy_gates.parts_line; a World Editor change reaches the running server through game.watch_world -> refresh_parts, and the info is
//     sent again on the next opening); Line keeps it, Max answers GetGateMaxPartsCount with it for all 12 gates (GateTwelve: Need).
//  2. The energy amount list (1 / 5 / 10 / 100 энергозарядов) gets "1 000 энергозарядов". The client fills TMP_Dropdown '_Dropdown' in
//     UIGalaxyGatesSystem.InitGateBtn (1.1.121 disassembly): options cleared, then "spinamount_s" and "spinamount_p" with %VALUE% = 5, 10,
//     100. The chosen row's index picks the amount from the server's list (SendDropDownChange: SpinAmount = SpinAmounts[index]; the server's
//     gates.json spin_amounts is now 1, 5, 10, 100, 1000), and RefreshDropDownSelect shows SpinAmounts.IndexOf(SpinAmount). Amounts adds
//     the fifth row in the client's own words ("spinamount_p", the number grouped as the language writes it).
//  3. Kronos's info box ("слишком большой текст и не переведен на рус"): the description '_kronosDes' (212.7 x 92, 12 pt in the prefab)
//     ran out of its rect over the list below it (Scroll View starts 4 units under it) in Russian; the list's names are the server's
//     names lower-cased by the client (GateVo.ParseGateProgress: ToLower), "alpha" ... "lambda". Now the description is auto-sized into its
//     rect (down to 7 pt) and the names are the gates' names in the client's language (Альфа, Бета ...; plugin_texts.json for the others).
//  4. The count was capped at the need ("если прошел зету 2 раза то чтоб было 2/1 и тд"): the server now sends the parts over the need too
//     (galaxy_gates.kronos_part 'over'); the client writes "{0} / {1}" and colours a row yellow only when the two are equal, so a row over
//     its need is coloured yellow here as well.
//  5. (later 2026-12-20, player screenshots shots_1220b: "после «Гермеса» альфа и другие порты показывает его красное кольцо": after the
//     Hermes Gate every gate showed Hermes' red ring, "0 / 999", "Волна 0 / 15" and Уридиум 0 / Доп. энергия 0) the amount 1000 does not
//     fit the protocol (GalaxyGateBuilderInfoCommand.spinAmounts is a List<sbyte>, spinamount_selected and the requests' spinAmount sbyte):
//     the server could not encode the builder info and never sent it ("could not encode, not sent ... field sbyte cannot hold value 1000"),
//     so the window had no gate data: no uridium, and OnClickGate (1.1.121 disassembly: GetGateVo, then nothing when it is null) refreshed
//     nothing for a gate without its GateVo, leaving Hermes' door, counter and waves. The server now sends 1000 as its low byte, -24
//     (galaxy_gates.wire_spin); ParseInitUserData stores it sign-extended (movsx) in the client's List<int> SpinAmounts and in SpinAmount,
//     and Wire turns it back into 1000 there, so the price label counts 1000 and the requests (the client's int stored into an sbyte: -24
//     again) are read as 1000 by the server (galaxy_gates.read_spin).
//  7. (2026-12-21, shots_1220c a_hermes_counter: "21 / 999" while the log listed new Hermes parts, "не обновляется части если они выпали")
//     the spin reply (GalaxyGateBuilderMultiEnergyCommand) hands ParseOutputList its spinamount_selected as usedSpins, read as an sbyte
//     (movsx): 1000 arrives as -24, and ParseOutputList (1.1.121 disassembly) loads the part pictures only when usedSpins > 0
//     (LoadGateImage(com, gate, gatePartIds, false)); with -24 it skipped them and only gave the energy button back. The pictures loaded are
//     what counts the parts in the window (HandleGateImageLoaded -> GateProgress -> RefreshSelect; for Hermes GateTwelve.NoPartImages):
//     after a 1 000 energy spin no gate's counter moved, Hermes' stayed at the count of its last opening. The server's numbers were right
//     (gs.log: part hermes 580 / 675 / 763 ... /999, gatePartIds the whole list). Output gives ParseOutputList 1000 again (Unwire).
//  8. (2026-12-21, "если нажать использовать 1000 прокрутов то зависает на несколько секунд а для 100 не зависает") ParseOutputList
//     publishes one MaterializeNewOutput per log line, and each (UIGalaxyGatesSystem.RefreshLogView) inserts the line at the top of the
//     window's LogDataList, then LoopListView.SetListItemCount and RefreshAllShownItem: every shown row built again (its texts, two
//     IconHelper.LoadIconSprite look-ups). A 1 000 energy spin brings 110-170 lines (Hermes: one per part), so the shown rows were built
//     about 1 500 times in one frame (100 energy: 15-25 lines). While ParseOutputList runs, the log list's count and refresh are held
//     (LogCount / LogShown) and done once at its end (OutputAfter); the lines are the same, in the same order. (The server's own part of
//     the wait is fixed in galaxy_gates.draw: 1-2 s of Python with Hermes' 999 parts.)
//  6. The amount list showed four rows (Template 153 x 76.49 in the prefab, rows 19.21 high: tools/uatree dump; its Viewport masks the
//     rest, no scroll bar): the fifth row "1 000 энергозарядов" was cut off under the list (shots_1220b c_dropdown_1000_cut). The template
//     is made as tall as its rows (TMP_Dropdown only shrinks a list that is taller than its rows, never grows it).
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

internal static class GateParts
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string TAG = "0|OO|GGPARTS|";
    const int AMOUNT = 1000;
    static readonly Dictionary<int, int> totals = new();
    static int said;

    internal static void Apply(Harmony h)
    {
        Type g = typeof(GalaxyGateComponentSystem), w = typeof(UIGalaxyGatesSystem);
        var line = AccessTools.Method(typeof(LegacyModuleHandler), nameof(LegacyModuleHandler.Handle));
        var max = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GetGateMaxPartsCount));
        var btn = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.InitGateBtn));
        var kronos = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.RefKronos));
        var info = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.ParseInitUserData));
        Plugin.Find(line, max, btn, kronos, info);
        h.Patch(info, postfix: Y(nameof(Wire)));
        h.Patch(line, prefix: Y(nameof(Line)));
        h.Patch(max, postfix: Y(nameof(Max)));
        h.Patch(btn, postfix: Y(nameof(Amounts)));
        h.Patch(kronos, postfix: Y(nameof(Kronos)));
        // 7, 8: the spin reply's lines (2026-12-21)
        var output = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.ParseOutputList));
        var count = AccessTools.Method(typeof(LoopListView), nameof(LoopListView.SetListItemCount));
        var refresh = AccessTools.Method(typeof(LoopListView), nameof(LoopListView.RefreshAllShownItem));
        Plugin.Find(output, count, refresh);
        if (output != null)
            h.Patch(output, prefix: Y(nameof(Output)), finalizer: Y(nameof(OutputAfter)));
        if (count != null)
            h.Patch(count, prefix: Y(nameof(LogCount)));
        if (refresh != null)
            h.Patch(refresh, prefix: Y(nameof(LogShown)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(GateParts), name);

    static void Say(string s)
    {
        if (said++ < 30)
            Log?.LogInfo("gate parts: " + s);
    }

    // ------------------------------------------------------------ 1. the parts needed
    internal static int Total(int gateId, int fallback) => totals.TryGetValue(gateId, out int n) && n > 0 ? n : fallback;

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
        if (text == null || !text.StartsWith(TAG, StringComparison.Ordinal))
            return true;
        try
        {
            int changed = 0;
            foreach (var pair in text.Substring(TAG.Length).Split(';'))
            {
                int c = pair.IndexOf(':');
                if (c <= 0 || !int.TryParse(pair.Substring(0, c), out int id) || !int.TryParse(pair.Substring(c + 1), out int n) || n <= 0)
                    continue;
                if (!totals.TryGetValue(id, out int old) || old != n)
                {
                    totals[id] = n;
                    changed++;
                }
            }
            if (changed > 0)
                Say($"the server's parts needed: {text.Substring(TAG.Length)}");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate parts: line: " + e.Message);
        }
        return false;
    }

    static void Max(int __0, ref int __result)
    {
        if (totals.TryGetValue(__0, out int n) && n > 0)
            __result = n;
    }

    // ------------------------------------------------------------ 2. 1,000 energy
    static UIGalaxyGates shown;                     // the window last built (InitGateBtn), for Wire's refresh

    static void Amounts(UIGalaxyGates __0)
    {
        try
        {
            shown = __0;
            var dd = __0?.View?.DropdownTMPDropdown;
            var opts = dd != null ? dd.options : null;
            if (opts == null)
                return;
            if (opts.Count == 4)                            // the client's four rows (a fifth one is there already: nothing to add)
            {
                string word = Text("spinamount_p");
                if (word.IndexOf("%VALUE%", StringComparison.Ordinal) < 0)
                    word = Lang.L("%VALUE% energy", "%VALUE% энергозарядов");
                opts.Add(new TMP_Dropdown.OptionData(word.Replace("%VALUE%", Thousand())));
                dd.RefreshShownValue();
                Say($"energy amounts: fifth row '{word.Replace("%VALUE%", Thousand())}' added");
            }
            Tall(dd, opts.Count);
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate parts: amounts: " + e.Message);
        }
    }

    // 6. the list as tall as its rows: Template (anchored to the dropdown's bottom edge, pivot at its top) gets rows x the row's height
    // ("Item", 19.21 in the prefab) and the 0.35 the prefab has less than its four rows take is not taken off, so the last row is whole
    internal static float ListHeight, RowHeight;

    static void Tall(TMP_Dropdown dd, int rows)
    {
        var tpl = dd.template;
        if (tpl == null || rows <= 0)
            return;
        var itemText = dd.itemText;
        var item = itemText != null && itemText.transform.parent != null ? itemText.transform.parent.TryCast<RectTransform>() : null;
        float row = item != null ? item.rect.height : 0f;
        if (row < 5f)
            row = 19.21f;
        float want = rows * row + 1f;
        RowHeight = row;
        if (tpl.sizeDelta.y + 0.01f < want)
        {
            float was = tpl.sizeDelta.y;
            tpl.sizeDelta = new Vector2(tpl.sizeDelta.x, want);
            Say($"energy amounts: list {was:0.##} -> {want:0.##} high ({rows} rows of {row:0.##})");
        }
        ListHeight = tpl.sizeDelta.y;
        // one line per row, shrunk to its width: "1 000 ЭНЕРГОЗАРЯДОВ" is wider than the row and wrapped onto two lines over the row above
        // (live check 2026-12-20, 04_gg_amounts_crop); the rows are copies of the template's text, the caption shows the chosen one
        OneLine(itemText);
        OneLine(dd.captionText);
    }

    static void OneLine(TMP_Text t)
    {
        if (t == null)
            return;
        if (t.enableWordWrapping)
            t.enableWordWrapping = false;
        if (!t.enableAutoSizing)
        {
            float size = t.fontSize;
            t.fontSizeMax = size;
            t.fontSizeMin = Math.Max(6f, size * 0.6f);
            t.enableAutoSizing = true;
        }
    }

    // 5. the server's -24 (1000 in an sbyte) back to 1000 in the client's amounts and its chosen amount
    static int wireSaid;

    internal static int Unwire(int n) => n != AMOUNT && (sbyte)n == unchecked((sbyte)AMOUNT) ? AMOUNT : n;

    static void Wire(GalaxyGateComponent __0)
    {
        try
        {
            if (__0 == null)
                return;
            int fixedN = 0;
            var list = __0.SpinAmounts;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                {
                    int v = list[i], u = Unwire(v);
                    if (u != v)
                    {
                        list[i] = u;
                        fixedN++;
                    }
                }
            int s = __0.SpinAmount, su = Unwire(s);
            if (su != s)
            {
                __0.SpinAmount = su;
                fixedN++;
            }
            if (fixedN == 0)
                return;
            if (wireSaid++ < 3)
                Say($"energy amounts from the server: {fixedN} value(s) -{256 - (AMOUNT & 0xFF)} read as {AMOUNT} (the protocol's sbyte), chosen {__0.SpinAmount}");
            var w = shown;
            if (!GateTokens.Gone(w) && w.View != null && w.View.DropdownTMPDropdown != null)
            {
                UIGalaxyGatesSystem.RefreshDropDownSelect(w);
                UIGalaxyGatesSystem.RefreshEnergyPrice(w);
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate parts: amounts from the server: " + e.Message);
        }
    }

    // ------------------------------------------------------------ 7, 8. the spin reply's lines (2026-12-21)
    static IntPtr heldView;                         // the Galaxy Gates log list while ParseOutputList runs (IntPtr.Zero: nothing held)
    static UIGalaxyGates heldWin;
    static bool heldCount, heldRefresh;
    static int outputSaid, heldLines, heldSaid;

    // ParseOutputList(self, outputListArray, usedSpins, gatePartIds, cached): usedSpins is the reply's sbyte amount
    static void Output(ref int __2)
    {
        try
        {
            int was = __2, u = Unwire(was);
            if (u != was)
            {
                __2 = u;
                if (outputSaid++ < 3)
                    Say($"spin reply: used energy {was} read as {u} (the protocol's sbyte): the parts are counted and their pictures loaded");
            }
            Hold();
        }
        catch (Exception e)
        {
            heldView = IntPtr.Zero;
            Log?.LogWarning("gate parts: spin reply: " + e.Message);
        }
    }

    static void Hold()
    {
        heldView = IntPtr.Zero;
        heldCount = heldRefresh = false;
        heldLines = 0;
        var w = shown;
        if (GateTokens.Gone(w) || !w.IsOpen)
            return;
        var lv = w.View != null ? w.View.LogScrollLoopListView : null;
        if (lv == null)
            return;
        heldWin = w;
        heldView = lv.Pointer;
    }

    static bool LogCount(LoopListView __instance)
    {
        if (heldView == IntPtr.Zero || __instance == null || __instance.Pointer != heldView)
            return true;
        heldCount = true;
        heldLines++;
        return false;                               // done once at the end (OutputAfter)
    }

    static bool LogShown(LoopListView __instance)
    {
        if (heldView == IntPtr.Zero || __instance == null || __instance.Pointer != heldView)
            return true;
        heldRefresh = true;
        return false;
    }

    // always after ParseOutputList (an exception in it included): the log list gets its count and its shown rows once
    static void OutputAfter()
    {
        if (heldView == IntPtr.Zero)
            return;
        heldView = IntPtr.Zero;
        bool count = heldCount, refresh = heldRefresh;
        heldCount = heldRefresh = false;
        var w = heldWin;
        heldWin = null;
        if (!count && !refresh)
            return;
        try
        {
            if (GateTokens.Gone(w) || w.View == null)
                return;
            var lv = w.View.LogScrollLoopListView;
            var data = w.LogDataList;
            if (lv == null)
                return;
            if (count && data != null)
                lv.SetListItemCount(data.Count, false);
            lv.RefreshAllShownItem();
            if (heldSaid++ < 5)
                Say($"spin reply: {heldLines} log lines, the log list refreshed once ({(data != null ? data.Count : -1)} lines in it)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate parts: log list: " + e.Message);
        }
    }

    // LiveCheck
    internal static string AmountsReport(GalaxyGateComponent com)
    {
        try
        {
            var l = com?.SpinAmounts;
            var sb = new System.Text.StringBuilder("amounts [");
            for (int i = 0; l != null && i < l.Count; i++)
                sb.Append(i > 0 ? "," : "").Append(l[i]);
            sb.Append("] chosen ").Append(com != null ? com.SpinAmount : 0).Append($", list {ListHeight:0.##} high, rows {RowHeight:0.##}");
            return sb.ToString();
        }
        catch (Exception e)
        {
            return "amounts error " + e.Message;
        }
    }

    // 1000 as the client's language groups it ("1 000" in Russian, as the user wrote it)
    static string Thousand()
    {
        switch (Lang.Code())
        {
            case "ru": case "fr": case "pl": return "1 000";
            case "de": case "tr": case "es": case "pt": return "1.000";
            default: return AMOUNT.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    static string Text(string key)
    {
        try
        {
            return (LocalizationManager.GetTextById(key, Category.Resource_galaxyGates) ?? "").Trim();
        }
        catch (Exception)
        {
            return "";
        }
    }

    // ------------------------------------------------------------ 3, 4. Kronos's box
    static readonly Color DONE = new(1f, 0.92f, 0.016f, 1f);       // the yellow of a row the client counts as done

    static void Kronos(UIGalaxyGates __0)
    {
        try
        {
            var v = __0?.View;
            if (v == null || v.KgroupTransform == null || !v.KgroupTransform.gameObject.activeSelf)
                return;
            var des = v.KronosDesTextMeshProUGUI;
            if (des != null && !des.enableAutoSizing)
            {
                float size = des.fontSize;
                des.enableWordWrapping = true;
                des.fontSizeMax = size;
                des.fontSizeMin = Math.Min(size, 7f);
                des.enableAutoSizing = true;                        // the text shrinks into its own rect, over the list no more
                Say($"Kronos description auto-sized ({size:0.#} pt at most, 7 at least)");
            }
            var content = v.ProgressContentVerticalLayoutGroup != null ? v.ProgressContentVerticalLayoutGroup.transform : null;
            if (content == null)
                return;
            int rows = 0;
            for (int i = 0; i < content.childCount; i++)
            {
                var row = content.GetChild(i);
                if (row == null)
                    continue;
                var name = row.GetComponent<TMP_Text>();
                if (name != null)
                {
                    string shown = GateName(name.text);
                    if (shown != null && shown != name.text)
                        name.text = shown;
                }
                var value = row.childCount > 0 ? row.GetChild(0).GetComponent<TMP_Text>() : null;
                string s = value != null ? value.text : null;
                int slash = s != null ? s.IndexOf('/') : -1;
                if (slash > 0 && int.TryParse(s.Substring(0, slash).Trim(), out int have) && int.TryParse(s.Substring(slash + 1).Trim(), out int need)
                    && need > 0 && have > need)
                    value.color = DONE;                             // "2 / 1": over the need, done like "1 / 1"
                rows++;
            }
            if (rows > 0)
                Say($"Kronos list: {rows} rows in the client's language");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate parts: Kronos: " + e.Message);
        }
    }

    // "alpha" (the server's name lower-cased by the client) -> the gate's name in the client's language
    internal static string GateName(string shown)
    {
        switch ((shown ?? "").Trim().ToLowerInvariant())
        {
            case "alpha": return Lang.L("Alpha", "Альфа");
            case "beta": return Lang.L("Beta", "Бета");
            case "gamma": return Lang.L("Gamma", "Гамма");
            case "delta": return Lang.L("Delta", "Дельта");
            case "epsilon": return Lang.L("Epsilon", "Эпсилон");
            case "zeta": return Lang.L("Zeta", "Зета");
            case "kappa": return Lang.L("Kappa", "Каппа");
            case "lambda": return Lang.L("Lambda", "Лямбда");
            case "kronos": return Lang.L("Kronos", "Кронос");
            case "hades": return Lang.L("Hades", "Хейдс");
            case "kuiper": return Lang.L("Kuiper", "Койпер");
            default: return null;
        }
    }
}
