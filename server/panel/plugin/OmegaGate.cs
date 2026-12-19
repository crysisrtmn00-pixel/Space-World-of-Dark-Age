// Omega AutoTactic through every gate (user request 2026-12-19, screenshot 37: «и возможность проходить все GG»; server/omega_gates.py).
// The client's autopilot (HangUpAI) plays a galaxy gate by itself on the maps of its own gate list (XMLComponent.GateMapIDs, from
// maps-config.xml: a map whose missionName, or else its name, holds "GG"): there it fights every alien that has no Insta-Shield (the
// selection lists do not count) and, with nothing left, flies to the first portal that is not a "Standard portal" (the server's next-wave
// portal; the exit is design 1) and jumps. Two client rules stopped it (1.1.120 disassembly):
//   O1 maps missing from its list: Kuiper (300-304, missionName "Kuiper Gate") and the event gates on Gauntlet of Plutus, Quarantine Zone,
//      Permafrost Fissure, Compromising Invasion and Devolarium Attack maps. There Omega fought only its selection list, never took the
//      next wave's portal (HandleAutoGate: HangUpAI.IsGalaxyGate) and stopped at every map change. MapInfo.IsGalaxyMap (used only by the
//      autopilot: GetNpcUnits, GetAutoFightTarget, the patrol radius, the Omega window's list) and HangUpAI.IsGalaxyGate now also say true on
//      the server's gate maps: the line "0|OO|OMEGA|MAPS|<map ids>" (with every ready bundle; an empty list switches this off).
//   O2 a map load keeps Omega on only between two gate maps (<LoadAndCreate>b__1: MapInfo.IsGalaxyGateFight() && Settings.IsOpenAutoAFK,
//      otherwise IsOpenAutoAFK = false, then UnitHelper.RefreshAutoState), and the ship's destruction switches it off. IsGalaxyGateFight
//      (only that lambda calls it) also says true when the map and the one before it are both on the server's list, and after the line
//      "0|OO|OMEGA|ON" (the server takes the ship into a gate: from X-1 with Omega on, or back in after the repair that followed a death)
//      the next load of a gate map within ARM_SEC switches Omega on (Settings.IsOpenAutoAFK) before the client decides, so RefreshAutoState
//      adds HangUpAI and sends AutopilotStatus START as after a gate-to-gate jump. Only if Omega's settings were ever saved (PlayerPrefs
//      AutoAFKData: HangUpAI reads them on every step) and the ship is not destroyed.
// LiveCheck part "omegagg" (LiveCheckOmegaGG.cs) reports this state.
using System;
using System.Collections.Generic;
using System.Globalization;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;
using UnityEngine;

namespace OpenOrbit;

static class OmegaGate
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string TAG = "0|OO|OMEGA|";
    const float ARM_SEC = 60f;
    const string DATA = "AutoAFKData";
    static readonly HashSet<int> maps = new();
    static float armedUntil = -1f;
    static int saidMaps, saidOn, saidKept, kept, switched;

    internal static void Apply(Harmony h)
    {
        var line = AccessTools.Method(typeof(LegacyModuleHandler), nameof(LegacyModuleHandler.Handle));
        var map = AccessTools.Method(typeof(MapInfo), nameof(MapInfo.IsGalaxyMap));
        var fight = AccessTools.Method(typeof(MapInfo), nameof(MapInfo.IsGalaxyGateFight));
        var gate = AccessTools.Method(typeof(HangUpAI), nameof(HangUpAI.IsGalaxyGate));
        Plugin.Find(line, map, fight, gate);
        h.Patch(line, prefix: Y(nameof(Line)));
        h.Patch(map, postfix: Y(nameof(GateMap)));
        h.Patch(gate, postfix: Y(nameof(GateMap)));
        h.Patch(fight, postfix: Y(nameof(Fight)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(OmegaGate), name);

    // ------------------------------------------------------------ the server's lines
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
            Take(text.Substring(TAG.Length));
        }
        catch (Exception e)
        {
            Log?.LogWarning("Omega gates: line not read: " + e.Message);
        }
        return false;
    }

    static void Take(string rest)
    {
        if (rest.StartsWith("MAPS|", StringComparison.Ordinal))
        {
            maps.Clear();
            foreach (var p in rest.Substring(5).Split(','))
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                    maps.Add(id);
            if (saidMaps++ < 2)
                Log?.LogInfo($"Omega gates: {maps.Count} gate maps from the server (Omega fights every alien there and takes the next wave's portal)");
        }
        else if (rest == "ON")
        {
            armedUntil = Time.realtimeSinceStartup + ARM_SEC;
            if (saidOn++ < 20)
                Log?.LogInfo($"Omega gates: the server takes the ship into a gate, Omega on at the next gate map load (within {ARM_SEC:0} s); " +
                             $"now map {Map()}, Omega {(On() ? "on" : "off")}");
        }
    }

    static int Map()
    {
        try
        {
            return Settings.MapID;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    static bool On()
    {
        try
        {
            return Settings.IsOpenAutoAFK;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static bool Listed(int id) => maps.Contains(id);

    internal static string Report() =>
        $"{maps.Count} server gate maps, this map {Map()} listed {Listed(Map())}, last map {Last()} listed {Listed(Last())}, " +
        $"armed {(armedUntil > Time.realtimeSinceStartup ? "yes" : "no")}, kept on {kept}x, switched on {switched}x, Omega {(On() ? "on" : "off")}";

    static int Last()
    {
        try
        {
            return Settings.LastMapID;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    // ------------------------------------------------------------ O1 the autopilot's gate maps
    static void GateMap(ref bool __result)
    {
        if (__result || maps.Count == 0)
            return;
        try
        {
            if (maps.Contains(Settings.MapID))
                __result = true;
        }
        catch (Exception)
        {
        }
    }

    // ------------------------------------------------------------ O2 Omega kept / switched on at a gate map's load
    static void Fight(ref bool __result)
    {
        try
        {
            int now = Settings.MapID, last = Settings.LastMapID;
            bool gateNow = __result || maps.Contains(now) || MapInfo.IsGalaxyMap();
            if (!__result && maps.Contains(now) && maps.Contains(last))
            {
                __result = true;                            // Kuiper / an event gate's map to the next one: as between two GG maps
                if (On() && saidKept++ < 5)
                    Log?.LogInfo($"Omega gates: Omega kept on from gate map {last} to {now}");
            }
            if (armedUntil < 0f)
                return;
            if (Time.realtimeSinceStartup > armedUntil)
            {
                armedUntil = -1f;
                Log?.LogInfo("Omega gates: no gate map loaded in time, the server's ON is dropped");
                return;
            }
            if (!gateNow)
                return;                                     // still the map before the gate (or a reload there): wait for the gate's load
            armedUntil = -1f;
            if (Hero.IsKilled || !PlayerPrefs.HasKey(DATA))
            {
                Log?.LogInfo($"Omega gates: Omega not switched on at gate map {now} (ship destroyed {Hero.IsKilled}, " +
                             $"Omega settings saved {PlayerPrefs.HasKey(DATA)})");
                return;
            }
            if (!Settings.IsOpenAutoAFK)
            {
                Settings.IsOpenAutoAFK = true;
                switched++;
            }
            else
                kept++;
            __result = true;
            Log?.LogInfo($"Omega gates: Omega on at gate map {now} (from map {last}); the client's map load starts it (HangUpAI, AutopilotStatus START)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("Omega gates: map load check failed: " + e.Message);
        }
    }
}
