// The target's HP / shield line on a key (player request 2026-12-08 "How can I turn this off?", user: "добавь кнопки включение и отключения
// онфы об прочки и щита"): I switches the panel setting "target_info" (Interface > Target HP and shield in numbers) on or off in the save's
// settings file; the game server (world.target_info_tick) follows within a second and says on screen which way it went. I is free in the
// client's key bindings (defaults: 0-9, C, D, E, F, H, J, L, R, Tab, Enter, Ctrl, Space, F12, = and -) and among the plugin's keys (Q, Z, X,
// the kamikaze key K/G/B/N/V/M/T/F, + / -). Not while a text field such as the chat has the focus, not with Ctrl / Shift / Alt.
using System;
using UnityEngine;

namespace OpenOrbit;

public class TargetInfoKey : MonoBehaviour
{
    public TargetInfoKey(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal const KeyCode KEY = KeyCode.I;
    static int switched;

    void Update()
    {
        try
        {
            if (!Input.GetKeyDown(KEY) || Zoom.Typing())
                return;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftShift)
                || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                return;
            Switch();
        }
        catch (Exception e)
        {
            Log?.LogWarning("target info key: " + e.Message);
        }
    }

    internal static void Switch()
    {
        var now = PanelSettings.Toggle("target_info", true);
        if (now == null)
            Log?.LogWarning("target info key: settings_path.txt is missing (start the game from the panel)");
        else if (switched++ < 20)
            Log?.LogInfo("target info key: target HP / shield line " + (now.Value ? "on" : "off"));
    }

    // LiveCheck
    internal static string Report() => $"key {KEY}, switched {switched} times, setting now {(PanelSettings.Flag("target_info", true) ? "on" : "off")}";
}
