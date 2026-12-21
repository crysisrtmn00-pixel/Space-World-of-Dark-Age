// The hangar tooltip's "Base damage" of a particle cannon shows the server's exact number (user 2026-12-20 «доделай в плагине»).
//   The client (TooltipPreparerFactory.GetCannonBaseDamage(ItemVo), 1.1.120 and 1.1.121) shows round(B + B * SafeInt(extAttributes
//   'baseDamage') / 100) with B = its own item data's base: whole percents only, so star / upgrade-level steps could be off by up to half a
//   percent of the base. The server (particle.hangar_fields) also sends extAttributes 'baseDamageExact' = base x star x upgrade level; this
//   postfix puts it in place of the client's result when the tooltip's item (TooltipPreparerFactory._itemInfo, set by Create) is the same
//   cannon. Without that attribute (an older server) the client's own figure stays.
using System;
using System.Globalization;
using DarkOrbit;
using HarmonyLib;

namespace OpenOrbit;

static class CannonExactDamage
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int warned;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(TooltipPreparerFactory), "GetCannonBaseDamage");
        if (m == null)
            throw new MissingMethodException("TooltipPreparerFactory.GetCannonBaseDamage");
        h.Patch(m, postfix: new HarmonyMethod(typeof(CannonExactDamage), nameof(After)));
    }

    static void After(ItemVo __0, ref int __result)
    {
        try
        {
            var it = TooltipPreparerFactory._itemInfo;
            if (it == null || it.extAttributes == null)
                return;
            if (__0 != null && !string.IsNullOrEmpty(__0.LootID) && !string.IsNullOrEmpty(it.lootId) && __0.LootID != it.lootId)
                return;
            foreach (var a in it.extAttributes)
            {
                if (a == null || a.param0 != "baseDamageExact")
                    continue;
                if (long.TryParse(a.param1, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v > 0)
                    __result = (int)Math.Min(v, int.MaxValue);
                return;
            }
        }
        catch (Exception e)
        {
            if (warned++ < 3)
                Log?.LogWarning($"cannon exact damage: {e.Message}");
        }
    }
}
