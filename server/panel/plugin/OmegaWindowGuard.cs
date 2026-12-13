// The Omega AutoTactic window opening by itself (user report 2026-11-27: "fix this bcz every time window open itself"). The client's
// UIAssistant (WindowIDAssistant) came up in every session without the player opening it (client logs: its resources are released at every
// logout). It now opens only from the player's own way: its top-menu icon (UIMainCenterNewSystem.OnClickMenuBtn, item "assistant") or the
// autopilot key F12 shortly before. Any other opening is skipped before the window is shown (a prefix on UIComponentSystem.RealShowWindow):
// the window stays loaded and hidden, and the next click opens it normally. The first few skipped openings write their call stack to the
// BepInEx log, so the trigger can be found; later ones are counted once a minute.
//   Live check 2026-11-27: the first version let the window open and hid it on the next frame (HideWindow). The client then showed it
//   again at once from its own window queue, the window asked the server for its settings on every showing (UIWindowUpdateRequest +
//   AutopilotInfoRequest, up to 40 a second) and flashed on the screen; skipping the showing itself leaves nothing to show again.
//   2026-11-28 ("почему снова открывается окно омега"): in the first session on a fresh save copy the window was on screen although the skip
//   had worked in other sessions, so something showed it past RealShowWindow. Second guard: twice a second, a visible Omega window (under
//   WindowRoot, active) that the player did not open is switched off by its own object (the window system is not told, so there is no queue
//   to loop) and logged with what was known (live: "on screen without the player ... open False, 68 s after the start"); a click on its icon
//   switches it on again and the client's toggle then opens or closes it as the client counts it. F12 lets the client toggle as before.
//   2026-12-09 (live, after a jump on the map): on a map change the client restores the window through its own menu item
//   (OnClickMenuBtn "assistant", no mouse), which the guard took for the player's click and switched the window on again. A click now
//   counts only with the mouse button going down / up in that frame (or the live check's own clicks, Simulate).
//   2026-12-13 ("окно омега хочет открыться много раз за секунды, как будто кто-то автокликером щелкает по иконке"; live check logs: 4000
//   to 13000 skipped openings a minute, rising with every jump; the server got UIWindowUpdateRequest "assistant" + AutopilotInfoRequest
//   and answered up to 590 times in one second). The
//   loop, from the client's code (1.1.120): AutopilotlnfoCommandHandler.Handle stores the settings (PlayerPrefs AutoAFKData, Hero.LaserRange,
//   PremiumTime) and then OPENS the window whenever its object is not active (UIMainCenterNewSystem.OpenWindow "assistant", with the icon's
//   fly animation). Opening runs PlayFlyEndOpen: ShowWindowAsync (-> RealShowWindow, skipped here), then UIWindowUpdateRequest (maximized)
//   and ToOpenMenuUI, which sends AutopilotInfoRequest for this window; the server answers AutopilotInfoCommand, and since the guard kept
//   the window from becoming active, that answer opened it again: a ping-pong at the speed of the connection. That is also the 11-27
//   report: the first AutopilotInfoRequest of a session comes from AccountStatusChangeCommandHandler (the server's Premium state after
//   login) and its answer opened the window; later rounds started from the menu's restore on a map change (InitWindows re-opens maximized
//   items whose window is not open, OnClickMenuBtn without a mouse). The root guard: OpenWindow for "assistant" runs only inside the
//   player's own click on its icon (the frame of OnClickMenuBtn with the mouse, or Simulate); any other opening is refused before anything
//   runs (no animation, no requests) and the menu item is left closed (FeatureWindowVo.Maximized false, the closed look), so InitWindows
//   has nothing to restore. The handler's own work (the settings) is untouched. RealShowWindow and the on-screen check stay as backstops;
//   the on-screen check now closes the menu item too, and a click no longer switches the hidden object on by itself: the client's own
//   opening does that (RealShowWindow). A real click is the mouse released or pressed in that frame (Button.onClick fires on release); a
//   button held down (flying with the mouse) no longer counts. Other ways the player's own input reaches OpenWindow (a quest's or mail's
//   link button, the key that hides and shows all windows) pass when the mouse was released or a key pressed in that frame, unless the
//   asker is one of the two automatic ones (the handler, InitWindows: watched with a prefix / postfix only to tell them apart).
using System;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

public class OmegaWindowGuard : MonoBehaviour
{
    public OmegaWindowGuard(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const string ITEM = "assistant";
    const float GRACE = 10f;                // a click's window may take a moment to load
    static float asked = -100f;
    static int clickFrame = -1;             // the frame of the player's own click on the icon (the client's OpenWindow runs inside it)
    static bool allowed;                    // the window on screen is the player's (icon / F12 within GRACE before it showed)
    static GameObject hidden;               // the window object this guard switched off (second guard)
    static int said, skipped, caught, unclicked;
    static int refused, refusedSaid;        // openings refused at OpenWindow (this minute, the first few logged)
    static readonly int[] by = new int[3], byTotal = new int[3];       // refused by asker: other client code, AutopilotInfoCommand, restore
    static int via, viaFrame = -1;          // the client code running now: 1 the AutopilotInfoCommand handler, 2 the menu's restore (InitWindows)
    static float simulated = -100f;          // the live check's own icon click (Simulate)

    // the live check is about to invoke the icon's button: that click is the player's
    internal static void Simulate() => simulated = Time.unscaledTime;
    float nextCount = 60f, nextLook;

    internal static void Apply(Harmony h)
    {
        var open = AccessTools.Method(typeof(UIMainCenterNewSystem), nameof(UIMainCenterNewSystem.OpenWindow));
        var real = AccessTools.Method(typeof(UIComponentSystem), nameof(UIComponentSystem.RealShowWindow));
        var click = AccessTools.Method(typeof(UIMainCenterNewSystem), nameof(UIMainCenterNewSystem.OnClickMenuBtn));
        Plugin.Find(open, real, click);
        h.Patch(open, prefix: new HarmonyMethod(typeof(OmegaWindowGuard), nameof(Opening)));
        h.Patch(click, prefix: new HarmonyMethod(typeof(OmegaWindowGuard), nameof(Clicked)));
        h.Patch(real, prefix: new HarmonyMethod(typeof(OmegaWindowGuard), nameof(Showing)));
        // only to name the asker in the log (never fatal)
        Watch(h, typeof(AutopilotlnfoCommandHandler), nameof(AutopilotlnfoCommandHandler.Handle),
              new[] { typeof(net.bigpoint.darkorbit.com.module.porting.autopilot.AutopilotInfoCommand) }, nameof(ViaInfo));
        Watch(h, typeof(UIMainCenterNewSystem), nameof(UIMainCenterNewSystem.InitWindows), new[] { typeof(UIMainCenterNew) }, nameof(ViaRestore));
    }

    static void Watch(Harmony h, Type type, string name, Type[] args, string prefix)
    {
        try
        {
            var m = AccessTools.Method(type, name, args);
            if (m != null)
                h.Patch(m, prefix: new HarmonyMethod(typeof(OmegaWindowGuard), prefix), postfix: new HarmonyMethod(typeof(OmegaWindowGuard), nameof(ViaEnd)));
            else
                Log?.LogWarning("Omega window: " + type.Name + "." + name + " not found (the log names no asker)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("Omega window: " + type.Name + "." + name + " not watched: " + e.Message);
        }
    }

    static void ViaInfo()
    {
        via = 1;
        viaFrame = Time.frameCount;
    }

    static void ViaRestore()
    {
        via = 2;
        viaFrame = Time.frameCount;
    }

    static void ViaEnd() => via = 0;

    // the player's icon: the client's own toggle runs as usual, so the client's state (menu item, open window) follows the player
    // (live 2026-11-28: with the toggle skipped, the next two clicks were needed to close it)
    static void Clicked(FeatureItemVo __1)
    {
        try
        {
            if (__1 == null || __1.ItemID != ITEM)
                return;
            bool mouse = Input.GetMouseButtonUp(0) || Input.GetMouseButtonDown(0);
            bool restoring = viaFrame == Time.frameCount && via != 0;      // inside InitWindows: never the player, whatever the mouse does
            if (restoring || !mouse && Time.unscaledTime - simulated > 1f)
            {
                if (unclicked++ < 3)
                    Log?.LogInfo("Omega window: its menu item went off without a click (the client's own restore): not taken for the player's");
                return;
            }
            asked = Time.unscaledTime;
            clickFrame = Time.frameCount;
            hidden = null;
            // a menu item left "open" with no window open would make this click only close it: the player sees no window, so it opens
            var w = __1.FeatureWindowVo;
            if (w != null && w.Maximized && !OmegaOpen())
            {
                w.Maximized = false;
                Log?.LogInfo("Omega window: its menu item was open without a window: this click opens it");
            }
        }
        catch (Exception)
        {
        }
    }

    // the root guard (2026-12-13): the client's OpenWindow for the Omega item only inside the player's click; false = not opened
    static bool Opening(UIMainCenterNew __0, FeatureItemVo __1)
    {
        try
        {
            if (__1 == null || __1.ItemID != ITEM)
                return true;
        }
        catch (Exception)
        {
            return true;
        }
        int who = viaFrame == Time.frameCount ? via : 0;
        if (who == 0 && clickFrame == Time.frameCount)
        {
            clickFrame = -1;                                // one opening per click
            return true;
        }
        // the player's own input reaching OpenWindow another way (a quest's or mail's link button, the key that hides and shows all
        // windows: KeyBoardExecuteEvent.AllWindows) - never the two automatic askers
        if (who == 0 && (Input.GetMouseButtonUp(0) || Input.anyKeyDown))
        {
            asked = Time.unscaledTime;                      // its showing (RealShowWindow, a moment later) is the player's too
            return true;
        }
        refused++;
        by[who]++;
        byTotal[who]++;
        try
        {
            if (refusedSaid++ < 3)
                Log?.LogInfo("Omega window: opening by " + Asker(who) + " refused (no window, no requests; its menu item stays closed)"
                             + (who == 0 ? "\n" + Environment.StackTrace : ""));
            CloseItem(__0, __1);
        }
        catch (Exception e)
        {
            Log?.LogWarning("Omega window: " + e.Message);
        }
        return false;
    }

    static string Asker(int who) => who == 1 ? "the client's AutopilotInfoCommand handler (the server's answer to AutopilotInfoRequest)"
        : who == 2 ? "the menu's restore on a map change (InitWindows)" : "other client code";

    // the client's own state of a closed window: the menu item not maximized (InitWindows restores maximized items whose window is not
    // open) and its closed look; a window that is open is left alone
    static void CloseItem(UIMainCenterNew mc, FeatureItemVo item)
    {
        if (OmegaOpen())
            return;
        item ??= FeatureMenuHelper.GetFeatureItemById(ITEM);
        var w = item?.FeatureWindowVo;
        if (w != null && w.Maximized)
            w.Maximized = false;
        mc ??= MainCenter();
        GameObject go = null;
        if (mc != null && mc.MenuItemDic != null && mc.MenuItemDic.TryGetValue(ITEM, out go) && go != null)
            UIMainCenterNewSystem.SetMenuItemState(mc, ITEM, false);
    }

    static UIComponent Ui()
    {
        var zone = Game.ZoneScene;
        return zone != null ? zone.GetComponent<UIComponent>() : null;
    }

    static UIBaseWindow OmegaWindow()
    {
        var ui = Ui();
        UIBaseWindow bw = null;
        if (ui == null || ui.AllWindowsDic == null || !ui.AllWindowsDic.TryGetValue((int)WindowId.WindowIDAssistant, out bw))
            return null;
        return bw;
    }

    static bool OmegaOpen()
    {
        var bw = OmegaWindow();
        return bw != null && bw.IsOpen;
    }

    static UIMainCenterNew MainCenter()
    {
        var ui = Ui();
        UIBaseWindow bw = null;
        if (ui == null || ui.AllWindowsDic == null || !ui.AllWindowsDic.TryGetValue((int)WindowId.WindowIDMainCenterNew, out bw) || bw == null)
            return null;
        return bw.GetComponent<UIMainCenterNew>();
    }

    // false: the window is not shown (nobody clicked its icon or pressed F12 just before)
    static bool Showing(WindowId __2)
    {
        if (__2 != WindowId.WindowIDAssistant)
            return true;
        if (Time.unscaledTime - asked <= GRACE)
        {
            allowed = true;
            hidden = null;
            return true;
        }
        skipped++;
        if (said++ < 3)
            Log?.LogInfo("Omega window: opening without the player skipped\n" + Environment.StackTrace);
        return false;
    }

    void Update()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.F12))
            {
                asked = Time.unscaledTime;
                hidden = null;                              // the client's own F12 toggle decides (a second press if it only closed it)
            }
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.5f;
                Look();
            }
            if (Time.unscaledTime < nextCount)
                return;
            nextCount = Time.unscaledTime + 60f;
            if (skipped > 0)
                Log?.LogInfo($"Omega window: {skipped} openings without the player skipped in the last minute");
            if (refused > 0)
                Log?.LogInfo($"Omega window: {refused} openings by the client refused in the last minute (AutopilotInfoCommand {by[1]}, " +
                             $"map-change restore {by[2]}, other {by[0]})");
            skipped = refused = 0;
            Array.Clear(by, 0, by.Length);
        }
        catch (Exception e)
        {
            Log?.LogWarning("Omega window: " + e.Message);
        }
    }

    // the second guard: the Omega window on screen without the player
    // (2026-12-13, freeze audit) the window is looked up by its id (TryGetValue, as OmegaWindow() does) instead of walking the whole
    // AllWindowsDic: the walk cost a MoveNext, a boxed KeyValuePair and a wrapper for each of ~100 windows, twice a second
    static void Look()
    {
        var ui = Ui();
        var windows = ui != null ? ui.AllWindowsDic : null;
        if (windows == null)
            return;
        UIBaseWindow win = null;
        if (!windows.TryGetValue((int)WindowId.WindowIDAssistant, out win))
            win = null;
        var t = win?.UITransform;
        bool onScreen = t != null && t.gameObject.activeInHierarchy && UnderWindowRoot(t);
        if (!onScreen)
        {
            if (hidden == null)
                allowed = false;                            // closed (or never shown): the next showing needs the player again
            return;
        }
        if (allowed || Time.unscaledTime - asked <= GRACE)
            return;
        hidden = t.gameObject;
        hidden.SetActive(false);
        CloseItem(null, null);                              // closed for the client too: nothing to restore on a map change
        caught++;
        if (caught <= 3)
            Log?.LogInfo($"Omega window: on screen without the player (past RealShowWindow; open {win.IsOpen}, {Time.unscaledTime:0} s after the start, " +
                         $"last icon / F12 {(asked < 0 ? "never" : (Time.unscaledTime - asked).ToString("0") + " s ago")}): switched off");
    }

    static bool UnderWindowRoot(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
            if (p.name == "WindowRoot")
                return true;
        return false;
    }

    // LiveCheck
    internal static string Report()
    {
        var win = OmegaWindow();
        var t = win?.UITransform;
        string item = "?";
        try
        {
            var w = FeatureMenuHelper.GetFeatureItemById(ITEM)?.FeatureWindowVo;
            item = w == null ? "none" : w.Maximized ? "open" : "closed";
        }
        catch (Exception)
        {
        }
        return $"loaded {win != null}, open {(win != null && win.IsOpen)}, on screen {(t != null && t.gameObject.activeInHierarchy && UnderWindowRoot(t))}, " +
               $"menu item {item}, switched off by the guard {hidden != null}, skipped {said}, caught {caught}, " +
               $"refused {byTotal[0] + byTotal[1] + byTotal[2]} (AutopilotInfoCommand {byTotal[1]}, restore {byTotal[2]}, other {byTotal[0]})";
    }
}
