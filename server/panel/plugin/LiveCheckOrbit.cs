// LiveCheck part of the 2026-12-19 Omega circle (OmegaOrbit.cs; only when named; called from Run in LiveCheck.cs after Round1219b):
//   orbit   Omega's fight movement round its target. "all": "1" (default) puts "attack all aliens" into the client's Omega data (PlayerPrefs
//           AutoAFKData: AttackAllNPCs on, DoNotAttackNPCs / AttackSelectedNPCs off; the old text goes back at the end; starting
//           sends it to the server as AutopilotInfoSaveRequest, so the save copy keeps "attack all"); "start": "1" (default) starts
//           Omega the F12 way (KeyBoardExecuteEvent.AutoAFKActionExecute) unless it runs, and stops it at the end the way a click on
//           space does (Settings.IsOpenAutoAFK off + UnitHelper.RefreshAutoState); "sec"
//           (default 60) how long it runs; every "every" s (default 2) a line: the ship's place, the selected target, OmegaOrbit's last
//           sample (ship, target, distance, circle); screenshots at the start, the middle and the end; at the end OmegaOrbit.Report() (the
//           fights: laps round the target, distance kept, how far the target itself went) and its last "samples" (default 60) samples.
//           Expect: "laps" growing while a target is fought, distance near the circle, "the target moved" a few hundred units at most.
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    static string keptAfk;
    static bool orbitStarted;

    [HideFromIl2Cpp]
    void Orbit1219(HashSet<string> only)
    {
        if (!only.Contains("orbit"))
            return;
        bool all = Arg("all", "1") == "1", start = Arg("start", "1") == "1";
        float sec = Math.Max(5f, ArgF("sec", 60f)), every = Math.Max(0.5f, ArgF("every", 2f));
        int keep = Math.Max(1, (int)ArgF("samples", 60));
        steps.Add(() =>
        {
            CloseOthers();
            if (all)
                OrbitAttackAll();
            Log?.LogInfo("live check: orbit: before " + OmegaOrbit.Report());
            orbitStarted = false;
            if (start && !Settings.IsOpenAutoAFK)
            {
                new KeyBoardExecuteEvent().AutoAFKActionExecute();
                orbitStarted = true;
                Log?.LogInfo($"live check: orbit: Omega started (KeyBoardExecuteEvent.AutoAFKActionExecute, as F12): on {Settings.IsOpenAutoAFK}");
            }
            else
                Log?.LogInfo($"live check: orbit: Omega on {Settings.IsOpenAutoAFK} (not started by the check)");
            Shot("orbit_start");
            return every;
        });
        int n = (int)Math.Ceiling(sec / every);
        for (int i = 1; i <= n; i++)
        {
            int k = i;
            steps.Add(() =>
            {
                var h = MyUnit();
                Vector3 p = h != null ? h.RealPosition : Vector3.zero;
                string last = OmegaOrbit.Samples(1).Trim();
                Log?.LogInfo($"live check: orbit {k}/{n}: ship {p.x:0},{p.y:0},{p.z:0}, target {TargetText()}, last sample: {(last.Length > 0 ? last : "none")}");
                if (k == n / 2)
                    Shot("orbit_middle");
                return every;
            });
        }
        steps.Add(() =>
        {
            Shot("orbit_end");
            Log?.LogInfo("live check: orbit: after " + OmegaOrbit.Report());
            Log?.LogInfo("live check: orbit: samples (time, ship, target, distance, circle):\n" + OmegaOrbit.Samples(keep));
            if (orbitStarted)
            {
                Settings.IsOpenAutoAFK = false;
                UnitHelper.RefreshAutoState(false);
                orbitStarted = false;
                Log?.LogInfo($"live check: orbit: Omega stopped (as a click on space): on {Settings.IsOpenAutoAFK}");
            }
            if (all)
                OrbitAttackAllBack();
            return 2f;
        });
    }

    // "attack all aliens" in the client's Omega data (HangUpAI.get_Data decodes PlayerPrefs AutoAFKData on every read)
    static void OrbitAttackAll()
    {
        try
        {
            keptAfk = PlayerPrefs.GetString("AutoAFKData", "");
            var o = (string.IsNullOrEmpty(keptAfk) ? null : JsonNode.Parse(keptAfk) as JsonObject) ?? new JsonObject();
            o["AttackAllNPCs"] = true;
            o["DoNotAttackNPCs"] = false;
            o["AttackSelectedNPCs"] = false;
            PlayerPrefs.SetString("AutoAFKData", o.ToJsonString());
            Log?.LogInfo($"live check: orbit: Omega set to attack all aliens (AutoAFKData {keptAfk.Length} -> {o.ToJsonString().Length} characters)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: orbit: Omega data not changed: " + e.Message);
            keptAfk = null;
        }
    }

    static void OrbitAttackAllBack()
    {
        if (keptAfk == null)
            return;
        PlayerPrefs.SetString("AutoAFKData", keptAfk);
        Log?.LogInfo("live check: orbit: Omega data put back");
        keptAfk = null;
    }
}
