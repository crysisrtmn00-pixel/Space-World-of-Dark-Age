// The plugin's own top-menu items (reactors: ReactorWindow, ddevents: EventWindow) look like every other item (user report 2026-11-24:
// "ты не исправил зеленый фон, сделай все фоны одинаковыми как в опен орбите").
// A menu item (UIMainCenterNew prefab _menuItem, tools/uatree) is the background Image (the prefab's, the same for every item: FeatureMenu
// slot_category_button_normal, dark with a blue frame) with the children 'open' (the item's pictogram), 'hover' (the light frame, alpha 0.5)
// and 'icon' (the bright pictogram). The 1.1.119 client (disassembly) fills them in UIMainCenterNewSystem.CreateMenuItem: open =
// GetMenuItemIcon(<id>_normal), icon = GetMenuItemIcon(<id>_hover); GetMenuItemIcon takes the FeatureMenu sprite or, for an id the atlas
// lacks, 'bage_green', an opaque green 38 x 38 square: that was the green, lying over the background (the earlier fix replaced the
// background and put the picture on 'icon' above the green). SetMenuItemState(item, window open) switches 'open' off and 'hover' + 'icon' on.
// Here GetMenuItemIcon answers the registered ids with the plugin's pictograms: BepInEx/openorbit/<folder>/menu_<id>_normal.png and
// _hover.png (76 x 76, the picture centred on a transparent background like the client's pictograms; reactors: the XENO-R01 reactor, ddevents:
// the blue ticket cut out of its square; the panel copies them at PLAY). Fix() puts them into an item built before they could be loaded
// and gives the item the client's open/closed look while the plugin's window is open (the client never calls SetMenuItemState for these
// items: their click opens the plugin's window instead of a client one).
// (2026-12-14) RegisterDrawn: an item whose two pictures are drawn in code instead of files (the Target window's crosshair, TargetWindow.Art.
// MenuIcon; nothing for the panel to copy).
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

internal static class MenuIcon
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static readonly Dictionary<string, string> folders = new();          // item id -> its folder under BepInEx/openorbit
    static readonly Dictionary<string, Sprite> pics = new();             // "<id>_normal" / "<id>_hover" -> the loaded picture
    static readonly Dictionary<string, Func<Sprite>> drawn = new();      // "<id>_normal" / "<id>_hover" -> drawn in code (RegisterDrawn)
    static readonly HashSet<string> missing = new();
    static bool patched;

    internal static void Register(Harmony h, string itemId, string folder)
    {
        folders[itemId] = folder;
        Patch(h);
    }

    // (2026-12-14) an item whose pictures are drawn in code: normal = the 'open' child's pictogram, hover = the 'icon' child's (lit)
    internal static void RegisterDrawn(Harmony h, string itemId, Func<Sprite> normal, Func<Sprite> hover)
    {
        drawn[itemId + "_normal"] = normal;
        drawn[itemId + "_hover"] = hover;
        Patch(h);
    }

    static void Patch(Harmony h)
    {
        if (patched)
            return;
        patched = true;                                                    // tried once (Fix() still puts the pictures in if this fails)
        try
        {
            var m = AccessTools.Method(typeof(UIMainCenterNewSystem), "GetMenuItemIcon", new[] { typeof(string) });
            if (m == null)
                Log?.LogWarning("menu icon: UIMainCenterNewSystem.GetMenuItemIcon(string) not found");
            else
                h.Patch(m, postfix: new HarmonyMethod(typeof(MenuIcon), nameof(Answer)));
        }
        catch (Exception e)
        {
            Log?.LogWarning("menu icon: GetMenuItemIcon patch: " + e.Message);
        }
    }

    // GetMenuItemIcon(name): a registered item's "<id>_normal" / "<id>_hover" -> its picture instead of the green square
    static void Answer(string __0, ref Sprite __result)
    {
        try
        {
            var s = Pic(__0);
            if (s != null)
                __result = s;
        }
        catch (Exception e)
        {
            Log?.LogWarning("menu icon: " + e.Message);
        }
    }

    static Sprite Pic(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;
        if (pics.TryGetValue(name, out var s) && s != null)
            return s;
        if (drawn.TryGetValue(name, out var draw))
        {
            s = draw();                                                    // (HudKit.Make: kept by HudKit, never unloaded)
            if (s != null)
                pics[name] = s;
            return s;
        }
        int cut = name.LastIndexOf('_');
        if (cut <= 0)
            return null;
        string id = name.Substring(0, cut), state = name.Substring(cut + 1);
        if ((state != "normal" && state != "hover") || !folders.TryGetValue(id, out var folder))
            return null;
        string p = Path.Combine(Paths.BepInExRootPath, "openorbit", folder, "menu_" + name + ".png");
        if (!File.Exists(p))
        {
            if (missing.Add(p))
                Log?.LogWarning("menu icon: picture missing " + p + " (the panel copies it on PLAY)");
            return null;
        }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        ImageConversion.LoadImage(tex, File.ReadAllBytes(p));
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;                  // the client's unloading of unused assets must not take it
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        s.name = "openorbit_menu_" + name;
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        pics[name] = s;
        Log?.LogInfo($"menu icon: {name} loaded ({tex.width}x{tex.height})");
        return s;
    }

    // the item as the client makes its own: the pictures on 'open' and 'icon'; with state, the look of SetMenuItemState (window open:
    // 'open' off, 'hover' and 'icon' on) -> true when both pictures are the plugin's
    internal static bool Fix(GameObject item, string id, bool windowOpen, bool state)
    {
        if (item == null)
            return false;
        bool ok = Put(item, "open", Pic(id + "_normal"));
        ok &= Put(item, "icon", Pic(id + "_hover"));
        if (state)
        {
            Show(item, "open", !windowOpen);
            Show(item, "hover", windowOpen);
            Show(item, "icon", windowOpen);
        }
        return ok;
    }

    static bool Put(GameObject item, string child, Sprite s)
    {
        if (s == null)
            return false;
        var img = item.transform.Find(child)?.GetComponent<Image>();
        if (img == null)
            return false;
        if (img.sprite != s)
            img.sprite = s;
        return true;
    }

    static void Show(GameObject item, string child, bool on)
    {
        var t = item.transform.Find(child);
        if (t != null && t.gameObject.activeSelf != on)
            t.gameObject.SetActive(on);
    }
}
