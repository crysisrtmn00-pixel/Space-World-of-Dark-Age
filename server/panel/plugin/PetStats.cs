// The shop's level text of a P.E.T. gear / protocol with the world's values (user screenshot 2026-12-21: "в описании механизмов не видно
// моих изменений": G-KK1 showed "Радиус: 163", the client's own number, while the world gives 550 / 650 / 750 and 3X 850).
// UIShopSystem.ReturnPetEquipmentAttributes(<lootId><level>, levels) writes those lines from the client's item data; a postfix puts the
// world's lines there (BepInEx/openorbit/pet_stats.json {lootId: {level: {lang: [lines]}}}, written by the panel on PLAY from the server's
// pet_stats.py) in the client's language. "3X" is level 4. Nothing changes for an item the file does not have.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BepInEx;
using DarkOrbit;
using HarmonyLib;

namespace OpenOrbit;

static class PetStats
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static Dictionary<string, Dictionary<string, Dictionary<string, string[]>>> table;
    static int said;

    internal static void Apply(Harmony h)
    {
        string p = Path.Combine(Paths.BepInExRootPath, "openorbit", "pet_stats.json");
        if (!File.Exists(p))
            return;
        table = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, string[]>>>>(File.ReadAllText(p));
        var m = AccessTools.Method(typeof(UIShopSystem), "ReturnPetEquipmentAttributes");
        if (m == null)
            throw new MissingMethodException("UIShopSystem.ReturnPetEquipmentAttributes");
        h.Patch(m, postfix: new HarmonyMethod(typeof(PetStats), nameof(After)));
        Log?.LogInfo($"P.E.T. item stats: {table.Count} items");
    }

    static void After(string __0, ref string __result)
    {
        try
        {
            if (table == null || string.IsNullOrEmpty(__0))
                return;
            string best = null;
            foreach (var k in table.Keys)
                if (__0.StartsWith(k, StringComparison.Ordinal) && (best == null || k.Length > best.Length))
                    best = k;
            if (best == null)
                return;
            string suffix = __0.Substring(best.Length);
            int lv = suffix.EndsWith("X", StringComparison.OrdinalIgnoreCase) ? 4 : int.TryParse(suffix, out int n) ? n : 1;
            if (lv <= 0)
                lv = 1;
            var levels = table[best];
            if (!levels.TryGetValue(lv.ToString(), out var langs))
                return;
            string c = Lang.Code();
            if (!langs.TryGetValue(c, out var lines) && !langs.TryGetValue("en", out lines))
                return;
            __result = string.Join("\n", lines);
            if (said++ < 3)
                Log?.LogInfo($"P.E.T. item stats: {best} level {lv} ({c})");
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("P.E.T. item stats: " + e.Message);
        }
    }
}
