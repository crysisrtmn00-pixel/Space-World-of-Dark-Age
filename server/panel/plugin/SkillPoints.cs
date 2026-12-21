// Pilot dossier > SKILL TREE: the world's most pilot points instead of the client's 50 (user report 2026-12-20, screenshot h_skill_points:
// "исправь, в панели я поставил 99 пунктов а в игре 50 ограничение"; the window said "Использовано очков прогресса: 50 из 50" and ОБМЕНЯТЬ
// stayed grey with 2,161,777 log disks and 3,522 needed for the 51st point).
//   The server already allowed the world's number (skills.json log_disk = the World Editor's Economy > Pilot points card: its length is
//   the most points; the 51st point cost 3,522 log disks there), the client 1.1.121 has the original 50 in its own code (disassembly with
//   tools/il2cpp/symbols.py; SkillTreeData.ResearchMaxCount is a const, inlined as 0x32, three places in all of the skill tree's code):
//    - UIPilotSheetSystem.SatisfyExchange(self, isSatisfy): enabled = isSatisfy && SkillTreeData.ResearchPoints (statics +0x10) +
//      SkillTreeData.GetUserResearchPointCount() < 50 (cmp eax, 0x32; setl); it then picks the arrows' / button's sprites, sets
//      ExchangeBtnButton.interactable (view +0x58) and the button text's colour (+0x5c). isSatisfy is LOGFiles >= Required.
//    - UIPilotSheetSystem.RefreshPointsUsed(self, used) and RefreshUIPilotSheet(self) (inlined copy): UserPointsCountTextMeshProUGUI
//      (view +0x6c) = GetTextById("skilltree_researchPointsUsed", Resource_skillTree = 13) with %VALUE1% = used and %VALUE2% = 50.
//   The server sends the world's number in a LegacyModule line "0|OO|SKILLS|<n>" right before every skill tree answer that refreshes the
//   window (list, conversion, reset; skill_tree.max_line). Line keeps it. SatisfyExchange: for that one call ResearchPoints is lowered by
//   (n - 50) so the client's own "< 50" means "< n" (put back right after; the method reads it nowhere else). The two text writers: the
//   text is written again afterwards with %VALUE2% = n. Without the line (an older server) nothing changes.
using System;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;

namespace OpenOrbit;

internal static class SkillPoints
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string TAG = "0|OO|SKILLS|";
    const int CLIENT_MAX = 50;                   // SkillTreeData.ResearchMaxCount (const, inlined)
    const Category TEXT_CATEGORY = Category.Resource_skillTree;   // 13, the one RefreshPointsUsed asks with (push 0xd)
    static int most;                             // the server's number; 0: no line yet -> the client's own 50
    static int shift;                            // SatisfyExchange: how much ResearchPoints is lowered for the call (Before / After)
    static int said;

    internal static void Apply(Harmony h)
    {
        Type w = typeof(UIPilotSheetSystem);
        var line = AccessTools.Method(typeof(LegacyModuleHandler), nameof(LegacyModuleHandler.Handle));
        var satisfy = AccessTools.Method(w, "SatisfyExchange");
        var used = AccessTools.Method(w, "RefreshPointsUsed");
        var sheet = AccessTools.Method(w, "RefreshUIPilotSheet");
        Plugin.Find(line, satisfy, used, sheet);
        h.Patch(line, prefix: Y(nameof(Line)));
        h.Patch(satisfy, prefix: Y(nameof(Before)), postfix: Y(nameof(After)));
        h.Patch(used, postfix: Y(nameof(UsedText)));
        h.Patch(sheet, postfix: Y(nameof(SheetText)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(SkillPoints), name);

    static void Say(string s)
    {
        if (said++ < 20)
            Log?.LogInfo("skill points: " + s);
    }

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
        if (int.TryParse(text.Substring(TAG.Length), out int n) && n > 0 && n != most)
        {
            most = n;
            Say($"the server's most pilot points: {n}");
        }
        return false;
    }

    static void Before()
    {
        shift = 0;
        if (most <= 0 || most == CLIENT_MAX)
            return;
        try
        {
            shift = most - CLIENT_MAX;
            SkillTreeData.ResearchPoints -= shift;
        }
        catch (Exception e)
        {
            shift = 0;
            Log?.LogWarning("skill points: exchange: " + e.Message);
        }
    }

    static void After()
    {
        if (shift == 0)
            return;
        try
        {
            SkillTreeData.ResearchPoints += shift;
        }
        catch (Exception e)
        {
            Log?.LogWarning("skill points: exchange (back): " + e.Message);
        }
        shift = 0;
    }

    static void UsedText(UIPilotSheet __0, int __1) => Write(__0, __1);

    static void SheetText(UIPilotSheet __0)
    {
        if (most <= 0 || most == CLIENT_MAX)
            return;
        int used;
        try
        {
            used = SkillTreeData.GetUserResearchPointCount();
        }
        catch (Exception)
        {
            return;
        }
        Write(__0, used);
    }

    static void Write(UIPilotSheet sheet, int used)
    {
        if (most <= 0 || most == CLIENT_MAX || sheet == null)
            return;
        try
        {
            var label = sheet.View?.UserPointsCountTextMeshProUGUI;
            string s = LocalizationManager.GetTextById("skilltree_researchPointsUsed", TEXT_CATEGORY);
            if (label == null || string.IsNullOrEmpty(s))
                return;
            label.text = s.Replace("%VALUE1%", used.ToString()).Replace("%VALUE2%", most.ToString());
        }
        catch (Exception e)
        {
            if (said++ < 20)
                Log?.LogWarning("skill points: text: " + e.Message);
        }
    }
}
