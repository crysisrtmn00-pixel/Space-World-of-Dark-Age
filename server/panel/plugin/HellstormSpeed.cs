// The Hellstorm rocket launcher's salvo flies twice as fast on the screen (user 2026-12-21: "мне кажется слишком медленно вылетает ракеты
// хелсторм (анимация)"). RocketComponentSystem.InitRocketCurve (1.1.121 disassembly) sets the rocket's flight time Duration = max(1,
// distance / 500) (+0.3 on a curve) and its Speed = distance / Duration; with the panel's longer launcher range a salvo took over 2 s. A postfix
// halves Duration and doubles Speed for the launcher's ammunition (rocketType 21 and up: ECO-10, HSTRM-01, UBR-100, SAR, CBR, PIR ...; the single
// rockets R-310, PLT-2021 ... are 1-18 and stay as they are). The server lands the salvo's damage at the same moment (combat_items
// LAUNCHER_HIT_DELAY 1.9 -> 1.0 s).
using System;
using DarkOrbit;
using HarmonyLib;

namespace OpenOrbit;

static class HellstormSpeed
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const float FACTOR = 0.5f;               // flight time x this
    const int FIRST_LAUNCHER_TYPE = 21;
    static int said;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(RocketComponentSystem), nameof(RocketComponentSystem.InitRocketCurve));
        if (m == null)
            throw new MissingMethodException("RocketComponentSystem.InitRocketCurve");
        h.Patch(m, postfix: new HarmonyMethod(typeof(HellstormSpeed), nameof(After)));
    }

    // InitRocketCurve(self, attacker, target, hit, heatSeeking, smokeType, isAirstrike, delay, showExplosion, rocketType)
    static void After(RocketComponent __0, int __9)
    {
        try
        {
            if (__0 == null || __9 < FIRST_LAUNCHER_TYPE || __0.Duration <= 0f)
                return;
            __0.Duration *= FACTOR;
            __0.Speed /= FACTOR;
            if (said++ < 2)
                Log?.LogInfo($"Hellstorm rocket: type {__9}, flight {__0.Duration:0.00} s");
        }
        catch (Exception e)
        {
            if (said++ < 4)
                Log?.LogWarning("Hellstorm rocket speed: " + e.Message);
        }
    }
}
