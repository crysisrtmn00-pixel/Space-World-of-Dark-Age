// LiveCheck part of the 2026-12-19 Omega-through-the-gates round (OmegaGate.cs, server/omega_gates.py; only when named; called from Run in
// LiveCheck.cs right after Round1219b):
//   omegagg  the state, as a line "live check: omegagg <tag>: ...": the server's gate maps (OmegaGate.Report), MapInfo.IsGalaxyMap /
//            IsGalaxyGateFight, Omega on (Settings.IsOpenAutoAFK), the hero's HangUpAI (present, IsGalaxyGate, the portal it would take:
//            GetJumpgateCreateCommand), the client's jump gates (CP19.Gates). "f12": true switches Omega on first the F12 way
//            (KeyBoardExecuteEvent.AutoAFKActionExecute) when it is off; "watch": N reports again every "every" s (default 5), N times (a wave's
//            end, the jump to the next wave, the next wave), each with a screenshot.
using System;
using System.Collections.Generic;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void RoundOmegaGG(HashSet<string> only)
    {
        if (!only.Contains("omegagg"))
            return;
        bool f12 = Arg("f12", "false") == "true";
        int watch = int.TryParse(Arg("watch", "0"), out int w) ? w : 0;
        float every = float.TryParse(Arg("every", "5"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                                     out float e) ? Math.Max(1f, e) : 5f;
        steps.Add(() => { Log?.LogInfo("live check: omegagg start: " + OmegaGG.State()); Shot("omegagg_start"); return 1f; });
        if (f12)
            steps.Add(() =>
            {
                if (!Settings.IsOpenAutoAFK)
                {
                    new KeyBoardExecuteEvent().AutoAFKActionExecute();
                    Log?.LogInfo("live check: omegagg: F12 (KeyBoardExecuteEvent.AutoAFKActionExecute)");
                }
                else
                    Log?.LogInfo("live check: omegagg: Omega already on, F12 not pressed");
                return 3f;
            });
        for (int i = 0; i < watch; i++)
        {
            int k = i + 1;
            steps.Add(() => { Log?.LogInfo($"live check: omegagg {k}: " + OmegaGG.State()); Shot("omegagg_" + k); return every; });
        }
        steps.Add(() => { Log?.LogInfo("live check: omegagg end: " + OmegaGG.State()); return 1f; });
    }
}

static class OmegaGG
{
    internal static string State()
    {
        var parts = new List<string> { OmegaGate.Report() };
        try
        {
            parts.Add($"IsGalaxyMap {MapInfo.IsGalaxyMap()}, IsGalaxyGateFight {MapInfo.IsGalaxyGateFight()}, ship destroyed {Hero.IsKilled}");
        }
        catch (Exception x)
        {
            parts.Add("map checks failed: " + x.Message);
        }
        try
        {
            var unit = UnitHelper.GetMyUnitFromZoneScene(Game.ZoneScene);
            var go = unit != null ? unit.GameObject : null;
            var ai = go != null ? go.GetComponent<HangUpAI>() : null;
            if (ai == null)
                parts.Add("HangUpAI: none on the hero");
            else
            {
                var c = ai.GetJumpgateCreateCommand();
                parts.Add($"HangUpAI: present, IsGalaxyGate {ai.IsGalaxyGate()}, portal it takes " +
                          (c != null ? $"{c.gateId} design {c.designId} at {c.x},{c.y}" : "none"));
            }
        }
        catch (Exception x)
        {
            parts.Add("HangUpAI check failed: " + x.Message);
        }
        parts.Add(CP19.Gates());
        return string.Join("; ", parts);
    }
}
