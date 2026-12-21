// Auto-lock (user request 2026-11-13): Q selects the nearest target to the ship. Not while a text field such as the chat has the focus.
// Since 2026-12-20 («сделай автолок на клавише Q для ботов и для НПС самого близкого, чтобы брал, и если мочишь кого-то, то автоматом
// берёт в лок следующую цель и бьёт непрерывно») the server picks it: Q sends the LegacyModule "ALQ" and the server (world.autolock)
// selects the nearest target the pilot may attack there - an alien and, with the Game Setting "Q locks enemy ships too", an enemy bot
// ship or player (never the own company, clan or group, nor a ship in its safe zone); Q again: the next nearest. The client selects it
// from the server's ShipSelectionCommand as after a click (UnitHelper.SelectTarget only sends ShipSelectRequest; the selection itself
// always comes from the server). Before, the plugin chose among the client's aliens only (UnitComponentSystem.GetNPCDict, Unit.IsNpc):
// it knew nothing of companies, clans, safe zones or the attack rules. The chain after a kill (the next target locked and fired at
// without Ctrl) is the server's alone (world.chain_go).
using System;
using DarkOrbit;
using UnityEngine;

namespace OpenOrbit;

// Q belongs to the auto-lock only (user request 2026-11-13): the client does not see Q at all. Its key bindings read keys through
// InputHelper.GetKeyDown/GetKeyUp(int) and its built-in debug hotkeys through ClientDebugHelper.RunAttack(KeyCode); UnityEngine.Input.GetKey*
// (KeyCode) is the raw read. All of them answer "not pressed" for Q, except the auto-lock's own read (Own) and while a text field has the focus
// (typing a Q in the chat still works).
static class QOnly
{
    static bool own;
    const int Q = (int)KeyCode.Q, Q_JS = 81;            // Unity KeyCode, browser key code (the client's binding codes)

    internal static void Apply(HarmonyLib.Harmony h)
    {
        var down = HarmonyLib.AccessTools.Method(typeof(InputHelper), nameof(InputHelper.GetKeyDown), new[] { typeof(int) });
        var up = HarmonyLib.AccessTools.Method(typeof(InputHelper), nameof(InputHelper.GetKeyUp), new[] { typeof(int) });
        var debug = HarmonyLib.AccessTools.Method(typeof(ClientDebugHelper), nameof(ClientDebugHelper.RunAttack), new[] { typeof(KeyCode) });
        Plugin.Find(down, up, debug);
        h.Patch(down, prefix: new HarmonyLib.HarmonyMethod(typeof(QOnly), nameof(BlockInt)));
        h.Patch(up, prefix: new HarmonyLib.HarmonyMethod(typeof(QOnly), nameof(BlockIntUp)));
        h.Patch(debug, prefix: new HarmonyLib.HarmonyMethod(typeof(QOnly), nameof(BlockDebug)));
        foreach (var name in new[] { nameof(Input.GetKeyDown), nameof(Input.GetKey), nameof(Input.GetKeyUp) })
        {
            try                                              // the raw Unity read: if it cannot be patched the bindings above still are
            {
                var m = HarmonyLib.AccessTools.Method(typeof(Input), name, new[] { typeof(KeyCode) });
                if (m != null)
                    h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(QOnly), name == nameof(Input.GetKeyUp) ? nameof(BlockKeyUp) : nameof(BlockKey)));
            }
            catch (Exception e)
            {
                AutolockKeys.Log?.LogWarning("autolock: Input." + name + " not patched: " + e.Message);
            }
        }
    }

    static bool Blocked() => !own && !Zoom.Typing();

    const int Z = (int)KeyCode.Z, Z_JS = 90;

    static bool BlockInt(int __0, ref bool __result)
    {
        if ((__0 == Z || __0 == Z_JS) && GmHotkey.FakeZ)
        {
            __result = true;                                 // Ctrl+Shift: the GM console's Z (GmHotkey)
            return false;
        }
        if ((__0 == Q || __0 == Q_JS) && Blocked())
        {
            __result = false;
            return false;
        }
        return true;
    }

    static bool BlockKey(KeyCode __0, ref bool __result)
    {
        if (__0 == KeyCode.Z && GmHotkey.FakeZ)
        {
            __result = true;                                 // Ctrl+Shift: the GM console's Z (GmHotkey)
            return false;
        }
        if (__0 == KeyCode.Q && Blocked())
        {
            __result = false;
            return false;
        }
        return true;
    }

    static bool BlockDebug(KeyCode __0) => !(__0 == KeyCode.Q && Blocked());

    // the "released" reads: only Q is blocked (the GM console's fake Z is a press, never a release)
    static bool BlockIntUp(int __0, ref bool __result)
    {
        if ((__0 == Q || __0 == Q_JS) && Blocked())
        {
            __result = false;
            return false;
        }
        return true;
    }

    static bool BlockKeyUp(KeyCode __0, ref bool __result)
    {
        if (__0 == KeyCode.Q && Blocked())
        {
            __result = false;
            return false;
        }
        return true;
    }

    // the auto-lock's own read of Q
    internal static bool Pressed()
    {
        own = true;
        try
        {
            return Input.GetKeyDown(KeyCode.Q);
        }
        finally
        {
            own = false;
        }
    }
}

public class AutolockKeys : MonoBehaviour
{
    public AutolockKeys(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;

    void Update()
    {
        try
        {
            if (!QOnly.Pressed() || Zoom.Typing())
                return;
            Send();
        }
        catch (Exception e)
        {
            Log?.LogWarning("autolock: " + e.Message);
        }
    }

    internal static int sent;

    // the server picks and selects (world.autolock); also LiveCheck's "qlock" part (the same call as the key)
    internal static void Send()
    {
        if (Game.ZoneScene == null)
            return;
        // (2026-12-21, user: «на ё отключение на Q включение») Q also switches the auto-lock on (Ё only switches it off: AutolockSwitch)
        try
        {
            if (!PanelSettings.Flag("autolock_on", true) && PanelSettings.Toggle("autolock_on", true, true) == true)
                AutolockSwitch.Note("on (Q)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("autolock: Q could not switch the auto-lock on: " + e.Message);
        }
        var parts = new Il2CppSystem.Collections.Generic.List<string>();
        parts.Add("ALQ");
        NetConnectionHelper.SendLegacyModule(parts);
        if (sent++ < 5)
            Log?.LogInfo("autolock: Q -> the server picks the nearest target (ALQ)");
    }
}

// The auto-lock switch (user request 2026-12-20: «сделай отключение автолока на клавишу „ ... если автолок отключен то корабль не должен
// прыгать на другие цели как сейчас происходит, после слива моба например я должен нажать мышкой на цель что бы сразу начался огонь»):
// the key chosen on the panel (Game Settings > Combat and aliens > "Auto-lock on/off key": off, ' ; [ ] \ P U Y O; ' by default, the key
// the user wrote as „, which is "Э" on the Russian layout: Unity's KeyCode follows the key, not the letter) switches the Game Setting
// autolock_on in the save's settings file (PanelSettings.Toggle, as I does for target_info), so the state is kept between sessions and
// the panel shows it. The game server (world.autolock_tick) says on screen «Автолок: вкл / выкл» within a second and, off, never chains
// onto the next target after a kill (world.chain_note / chain_go). None of these keys is in the client's key bindings (Flash codes 186,
// 219, 220, 221, 222, 79, 80, 85, 89 are unused) nor among the plugin's other keys. Not while a text field such as the chat has the
// focus, not with Ctrl / Shift / Alt.
public class AutolockSwitch : MonoBehaviour
{
    public AutolockSwitch(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal const int DEFAULT = 10;          // ` (Ё on the Russian layout, user request 2026-12-21: «Нужна на клавише Ё»; Flash code 192 is not bound)
    static readonly KeyCode[] KEYS = { KeyCode.None, KeyCode.Quote, KeyCode.Semicolon, KeyCode.LeftBracket, KeyCode.RightBracket,
                                       KeyCode.Backslash, KeyCode.P, KeyCode.U, KeyCode.Y, KeyCode.O, KeyCode.BackQuote };
    static int switched;

    internal static int Choice() => PanelSettings.Level("autolock_key", DEFAULT);

    void Update()
    {
        try
        {
            int i = Choice();
            if (i <= 0 || i >= KEYS.Length || !Input.GetKeyDown(KEYS[i]) || Zoom.Typing())
                return;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftShift)
                || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                return;
            Switch();
        }
        catch (Exception e)
        {
            Log?.LogWarning("autolock switch: " + e.Message);
        }
    }

    // also LiveCheck's way in (the same call as the key). (2026-12-21, user: «на ё отключение на Q включение») the key only switches the
    // auto-lock OFF; Q switches it on (AutolockKeys.Send). LiveCheck's `alsw` passes on: true to switch it back on.
    internal static void Switch(bool on = false)
    {
        var now = PanelSettings.Toggle("autolock_on", true, on);
        if (now == null)
            Log?.LogWarning("autolock switch: settings_path.txt is missing (start the game from the panel)");
        else
            Note(now.Value ? "on" : "off");
    }

    internal static void Note(string what)
    {
        if (switched++ < 20)
            Log?.LogInfo("autolock switch: auto-lock " + what);
    }

    // LiveCheck
    internal static string Report()
    {
        int c = Choice();
        return $"key {(c > 0 && c < KEYS.Length ? KEYS[c].ToString() : "off")}, switched {switched} times, setting now "
               + (PanelSettings.Flag("autolock_on", true) ? "on" : "off");
    }
}
