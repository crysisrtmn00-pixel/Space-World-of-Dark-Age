// LiveCheck part of the auto-lock (2026-12-20, Autolock.cs, server world.autolock / chain_go; only when named, like every part since
// 2026-11-27):
//   qlock    "presses" times (default 1), "every" s apart (default 1.5): what the Q key does (AutolockKeys.Send: the LegacyModule "ALQ"),
//            without a real key press; after each press the client's target (TargetReport: unit type and id, the selected ship) and a
//            screenshot (shots=0: none).
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Autolock1220(HashSet<string> only)
    {
        if (!only.Contains("qlock"))
            return;
        int presses = Math.Max(1, (int)ArgF("presses", 1));
        float every = Math.Max(0.2f, ArgF("every", 1.5f));
        bool shots = Arg("shots", "1") != "0";
        steps.Add(() => { TargetReport("qlock before"); return 0.3f; });
        for (int i = 1; i <= presses; i++)
        {
            int k = i;
            steps.Add(() =>
            {
                AutolockKeys.Send();
                Log?.LogInfo($"live check: qlock press {k}/{presses}: ALQ sent as the Q key sends it");
                return every;
            });
            steps.Add(() =>
            {
                TargetReport($"qlock {k}");
                if (shots)
                    Shot($"qlock_{k:00}");
                return 0.3f;
            });
        }
    }
}
