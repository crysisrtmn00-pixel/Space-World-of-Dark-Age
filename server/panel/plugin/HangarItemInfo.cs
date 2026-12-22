// The hangar's item tooltip shows the item's description too (user screenshot 2026-12-21: "добавь описание ко всем предметам в ангаре при
// наведение мышкой"; LF-P01 showed only "Название: LF-P01"). TooltipPreparerFactory.Create(item, kind) builds the tooltip text; a postfix
// adds the client's own description of the item (TextHelper.GetTranslationByType(lootId, 4), the same text the shop and the Assembly window
// show, in the client's language), wrapped to short lines, unless the tooltip already holds it or the item has none.
using System;
using System.Text;
using DarkOrbit;
using HarmonyLib;

namespace OpenOrbit;

static class HangarItemInfo
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static System.Reflection.MethodInfo translate;
    static object kind;
    static int said;
    const int LINE = 42;                   // characters per line: the tooltip box grows with its longest line

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(TooltipPreparerFactory), nameof(TooltipPreparerFactory.Create));
        if (m == null)
            throw new MissingMethodException("TooltipPreparerFactory.Create");
        h.Patch(m, postfix: new HarmonyMethod(typeof(HangarItemInfo), nameof(After)));
    }

    static string Description(string loot)
    {
        translate ??= typeof(TextHelper).GetMethod(nameof(TextHelper.GetTranslationByType));
        if (translate == null)
            return null;
        kind ??= Enum.ToObject(translate.GetParameters()[1].ParameterType, 4);     // ReplacementType 4: the description (darkorbit-protocol.dll)
        return translate.Invoke(null, new object[] { loot, kind }) as string;
    }

    static void After(ref string __result)
    {
        try
        {
            var info = TooltipPreparerFactory._itemInfo;          // the item Create was given (its type is in darkorbit-protocol.dll)
            string loot = info?.lootId;
            if (string.IsNullOrEmpty(loot) || __result == null)
                return;
            // (2026-12-21, user: "не видно урона, сделай описание короче, название и характеристики") the server's characteristics
            // (shop.item_stats: damage, shield, absorption, speed ... with the upgrade level) right under the name line
            string stats = null;
            if (info.extAttributes != null)
                foreach (var a in info.extAttributes)
                    if (a != null && a.param0 == "ooStats" && !string.IsNullOrEmpty(a.param1))
                        stats = a.param1;
            string text = __result.TrimEnd();
            if (stats != null && !text.Contains(stats, StringComparison.Ordinal))
            {
                int nl = text.IndexOf('\n');
                text = nl < 0 ? text + "\n" + stats : text.Substring(0, nl) + "\n" + stats + text.Substring(nl);
            }
            string d = Description(loot);
            if (!string.IsNullOrWhiteSpace(d) && d != loot && !d.StartsWith("items_", StringComparison.Ordinal))
            {
                d = Short(d);
                string probe = d.Length > 24 ? d.Substring(0, 24) : d;
                if (!text.Contains(probe, StringComparison.Ordinal))
                    text += "\n\n" + Wrap(d);
            }
            __result = text;
            if (said++ < 3)
                Log?.LogInfo($"hangar tooltip: {loot}{(stats != null ? " with its characteristics" : "")}");
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("hangar tooltip: " + e.Message);
        }
    }

    // the description in one paragraph, cut after the sentence that passes SHORT characters (the client's own line breaks dropped)
    const int SHORT = 110;

    static string Short(string d)
    {
        d = System.Text.RegularExpressions.Regex.Replace(d.Replace("<br />", " ").Replace("<br/>", " ").Replace("<br>", " "), @"\s+", " ").Trim();
        if (d.Length <= SHORT)
            return d;
        for (int i = 0; i < Math.Min(d.Length - 1, SHORT + SHORT / 2); i++)          // a first sentence up to 165 characters stays whole
            if ((d[i] == '.' || d[i] == '!' || d[i] == '?') && d[i + 1] == ' ' && i >= 40)
                return d.Substring(0, i + 1);
        int cut = d.LastIndexOf(' ', Math.Min(d.Length - 1, SHORT));
        return (cut > 40 ? d.Substring(0, cut) : d.Substring(0, SHORT)) + "…";
    }

    // breaks at spaces so that no line is longer than LINE (the client's own lines stay as they are); markup tags are not counted
    static string Wrap(string s)
    {
        var sb = new StringBuilder();
        foreach (var para in s.Split('\n'))
        {
            int col = 0;
            bool tag = false;
            var word = new StringBuilder();
            int wordLen = 0;
            void Flush()
            {
                if (word.Length == 0)
                    return;
                if (col > 0 && col + 1 + wordLen > LINE)
                {
                    sb.Append('\n');
                    col = 0;
                }
                else if (col > 0)
                {
                    sb.Append(' ');
                    col++;
                }
                sb.Append(word);
                col += wordLen;
                word.Clear();
                wordLen = 0;
            }
            foreach (char c in para)
            {
                if (c == '<') tag = true;
                if (c == ' ' && !tag) { Flush(); continue; }
                word.Append(c);
                if (!tag) wordLen++;
                if (c == '>') tag = false;
            }
            Flush();
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }
}
