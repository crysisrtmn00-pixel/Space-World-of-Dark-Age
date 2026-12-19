// LiveCheck part of the Target window's kill rewards (2026-12-19, TargetWindow.cs "the kill rewards", server/target_rewards.py; only when
// named, like every part since 2026-11-27):
//   trew     the nearest alien named like "name" (default "Streuner"; "frac" as in twin) clicked without real input, so the client sends its
//            ShipSelectRequest and the server its '0|OO|LOOT|' line: the window's report (TargetWindow.Report: each reward cell's number,
//            place, size, picture, and the line the plugin keeps for the selected id) and a screenshot; then the panel setting
//            "target_rewards" off (the cells must hide within a second, the bars stay) and on again (back); with "pilot": a text of a pilot's
//            (bot's) name, that ship is clicked next and reported (experience and honor, or the penalty in red for one of one's own
//            company; nothing for one's own clan). The setting is left as it was found.
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Rewards1219t(HashSet<string> only)
    {
        if (!only.Contains("trew"))
            return;
        string name = Arg("name", "Streuner"), pilot = Arg("pilot", "");
        float frac = ArgF("frac", 0.3f);
        bool was = PanelSettings.Flag(TargetWindow.REWARDS, true);
        steps.Add(() => { CloseOthers(); Log?.LogInfo("live check: trew before: " + TargetWindow.Report()); return 0.5f; });
        steps.Add(() => { ClickNpc(name, frac); return 2f; });
        steps.Add(() => { TargetReport("trew"); Log?.LogInfo("live check: trew alien: " + TargetWindow.Report()); Shot("trew_alien"); return 0.5f; });
        steps.Add(() =>
        {
            if (!was)
                Log?.LogInfo("live check: trew: the setting was off: on now " + PanelSettings.Toggle(TargetWindow.REWARDS, true));
            Log?.LogInfo("live check: trew setting now " + PanelSettings.Toggle(TargetWindow.REWARDS, true));
            return 1.6f;
        });
        steps.Add(() =>
        {
            Log?.LogInfo("live check: trew setting off: " + TargetWindow.Report());
            Shot("trew_off");
            Log?.LogInfo("live check: trew setting now " + PanelSettings.Toggle(TargetWindow.REWARDS, true));
            return 1.6f;
        });
        steps.Add(() => { Log?.LogInfo("live check: trew setting on again: " + TargetWindow.Report()); Shot("trew_on"); return 0.5f; });
        if (!string.IsNullOrEmpty(pilot))
        {
            steps.Add(() => { ClickNpc(pilot, frac); return 2f; });
            steps.Add(() => { TargetReport("trew pilot"); Log?.LogInfo("live check: trew pilot: " + TargetWindow.Report()); Shot("trew_pilot"); return 0.5f; });
        }
        if (!was)
            steps.Add(() => { Log?.LogInfo("live check: trew: the setting back off " + PanelSettings.Toggle(TargetWindow.REWARDS, true)); return 1f; });
    }
}
