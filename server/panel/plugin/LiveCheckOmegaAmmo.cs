// LiveCheck part of the 2026-12-19 Omega ammo round (OmegaAmmo.cs; only when named; called from Run in LiveCheck.cs):
//   omegaammo  the Omega AutoTactic window from its menu icon (like the player's click), its PREPARATION tab: what the server's line said,
//              every toggle of the laser and the rocket row (kind, shown / hidden, ticked, place, icon sprite), the rows' places, the rocket
//              text's and the skill section's y, the window's Lasers / Rockets and the saved ones (PlayerPrefs AutoAFKData); a screenshot.
//              "pick": loot ids (or their last parts: "rsb-75,pib-100,ubr-100") ticked like clicks, then SAVE (the client's ApplySetting:
//              PlayerPrefs + AutopilotInfoSaveRequest to the server), the window closed and opened again and the tab reported again (the
//              ticks expected back); "restore": "1" (default) puts the saved choice back as it was at the start and saves again at the end.
//              The window is closed at the end.
using System;
using System.Collections.Generic;
using System.Text.Json;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void OmegaAmmo1219(HashSet<string> only)
    {
        if (!only.Contains("omegaammo"))
            return;
        var pick = new List<string>();
        foreach (var x in (Arg("pick", "") ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
            pick.Add(x.Trim());
        bool restore = Arg("restore", "1") != "0";
        List<string> savedL = null, savedR = null;
        steps.Add(() =>
        {
            (savedL, savedR) = OA19.Saved();
            Log?.LogInfo($"live check: omegaammo: saved at the start Lasers [{string.Join(",", savedL)}] Rockets [{string.Join(",", savedR)}]");
            CloseOthers();
            if (IsOpen(WindowId.WindowIDAssistant))
                MenuClick(WindowId.WindowIDAssistant);
            return 2f;
        });
        steps.Add(() => { MenuClick(WindowId.WindowIDAssistant); return 5f; });
        steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OA19.Tab()); return 2f; });
        steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OmegaAmmo.Report()); Shot("omegaammo_tab"); return 1f; });
        if (pick.Count > 0)
        {
            steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OA19.Tick(pick, true)); return 1f; });
            steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OA19.Save()); return 3f; });
            steps.Add(() =>
            {
                var (l, r) = OA19.Saved();
                Log?.LogInfo($"live check: omegaammo: saved after SAVE Lasers [{string.Join(",", l)}] Rockets [{string.Join(",", r)}]");
                Shot("omegaammo_saved");
                MenuClick(WindowId.WindowIDAssistant);           // closed
                return 3f;
            });
            steps.Add(() => { MenuClick(WindowId.WindowIDAssistant); return 5f; });
            steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OA19.Tab()); return 2f; });
            steps.Add(() => { Log?.LogInfo("live check: omegaammo: opened again " + OmegaAmmo.Report()); Shot("omegaammo_again"); return 1f; });
            if (restore)
            {
                steps.Add(() => { Log?.LogInfo("live check: omegaammo: restore " + OA19.Set(savedL, savedR)); return 1f; });
                steps.Add(() => { Log?.LogInfo("live check: omegaammo: " + OA19.Save()); return 3f; });
                steps.Add(() =>
                {
                    var (l, r) = OA19.Saved();
                    Log?.LogInfo($"live check: omegaammo: saved after the restore Lasers [{string.Join(",", l)}] Rockets [{string.Join(",", r)}]");
                    return 1f;
                });
            }
        }
        steps.Add(() => { if (IsOpen(WindowId.WindowIDAssistant)) MenuClick(WindowId.WindowIDAssistant); return 2f; });
    }
}

// helpers of the omegaammo part (static: no IL2CPP class of their own)
static class OA19
{
    static BepInEx.Logging.ManualLogSource Log => OmegaAmmo.Log;

    // the window's PREPARATION tab like the player's click on it
    internal static string Tab()
    {
        var v = OmegaAmmo.Window()?.View;
        if (v == null)
            return "no Omega window";
        var t = v.PreparationToggle;
        if (t == null)
            return "no Preparation toggle";
        t.isOn = true;
        return $"Preparation tab: toggle on {t.isOn}, panel shown {v.PreparationPanelTransform?.gameObject.activeInHierarchy}";
    }

    static IEnumerable<Toggle> Toggles(UIAssistantViewComponent v)
    {
        foreach (var p in new[] { v.BoxPanelTransform, v.RocketPanelTransform })
            for (int i = 0; p != null && i < p.childCount; i++)
            {
                var tg = p.GetChild(i).GetComponent<Toggle>();
                if (tg != null)
                    yield return tg;
            }
    }

    static bool Match(string name, IEnumerable<string> list)
    {
        foreach (var x in list)
            if (name == x || name.EndsWith("_" + x, StringComparison.Ordinal))
                return true;
        return false;
    }

    // tick (on) the named kinds' toggles, as clicks would (shown ones only)
    internal static string Tick(List<string> names, bool on)
    {
        var v = OmegaAmmo.Window()?.View;
        if (v == null)
            return "tick: no window";
        var done = new List<string>();
        foreach (var tg in Toggles(v))
            if (tg.gameObject.activeInHierarchy && Match(tg.name, names))
            {
                tg.isOn = on;
                done.Add(tg.name);
            }
        return $"ticked {(on ? "on" : "off")}: {string.Join(",", done)} ({done.Count} of {names.Count})";
    }

    // every toggle exactly as the lists say (the choice at the start)
    internal static string Set(List<string> l, List<string> r)
    {
        var v = OmegaAmmo.Window()?.View;
        if (v == null || l == null || r == null)
            return "set: no window or no saved choice";
        var all = new HashSet<string>(l);
        all.UnionWith(r);
        int n = 0;
        foreach (var tg in Toggles(v))
        {
            tg.isOn = all.Contains(tg.name);
            n++;
        }
        return $"{n} toggles set back to the saved choice";
    }

    internal static string Save()
    {
        var v = OmegaAmmo.Window()?.View;
        var b = v?.SaveBtnButton;
        if (b == null)
            return "save: no SAVE button";
        b.onClick.Invoke();
        return $"SAVE pressed (usable {b.interactable})";
    }

    // the choice the client keeps (PlayerPrefs AutoAFKData, the JSON it sends the server)
    internal static (List<string>, List<string>) Saved()
    {
        var l = new List<string>();
        var r = new List<string>();
        try
        {
            string s = PlayerPrefs.GetString("AutoAFKData", "");
            if (!string.IsNullOrEmpty(s))
            {
                using var doc = JsonDocument.Parse(s);
                foreach (var (key, list) in new[] { ("Lasers", l), ("Rockets", r) })
                    if (doc.RootElement.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array)
                        foreach (var x in a.EnumerateArray())
                            list.Add(x.GetString() ?? "");
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: omegaammo: AutoAFKData " + e.Message);
        }
        return (l, r);
    }
}
