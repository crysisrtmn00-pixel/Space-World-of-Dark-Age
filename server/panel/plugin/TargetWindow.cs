// The Target window (user request 2026-12-12: "найди на моем пк клиент и извлечь из него таргет и лог и бэкграунд бои и бэкграунд
// корабли и добавь комне в space world с возможностью отключение"): the reference client's Target window rebuilt in code from its measured layout
// (nothing of the reference client is in it; HudKit.cs draws the chrome): a 282 x 131 window with a 25-unit title bar (a crosshair drawn here, "Target",
// a close button) and the 270 x 100 content: an 84-unit portrait box, the name (an alien's red #FF6A5C, any other target's #E9E2C0, as
// measured: no company or relation colours), the hit points bar (green #1E9A2A), the shield bar (blue #1F5FBF), the nano hull bar (#A8960F,
// only when the target has a nano hull maximum), each "current / maximum" with the numbers grouped 999.999.999; "Select a target" without one.
//   * Data: the client's selected unit (UnitHelper.Target) and its NumericComponent (10011 / 10021 hit points, 10051 / 10061 shield,
//     10111 / 10121 nano hull, as the client's own bars read them), looked at 10 times a second and at once when the selection changes
//     (UnitHelper.set_Target). A station (map asset) shows its name, and its bars when the server gave it numbers (AssetInfoCommand).
//   * Shields above 2,147,483,647 reach the client scaled (server/fit32.py): with the server's 'target.shield' / 'target.nano' lines
//     (BigNumbers.cs keeps them) the window shows the real numbers.
//   * (2026-12-13) An alien's maximum shield comes from the server as its definition + 1 (world.selection, the official server's habit; a
//     bot ship gets its true maximum): for an alien (npc=True in its ShipCreateCommand, kept by the client as the ship's UnitInfo.IsNpc;
//     the same flag colours its name) with a shield the window shows the definition, as the server's own target line prints it. The
//     numbers are one set: the NumericComponent's, or all of them the real ones of the 'target.*' line; the maximum is lowered only when it
//     is a real number (not the scaled 2,147,483,647 top); hit points as they come. (Before: any unit's maximum ending in 01 was lowered, a
//     digit pattern that also hit bots and players.)
//   * The portrait: the target's own 2D ship frames (the atlas the 2D view draws it from: Unit.GetResKey, IconHelper.
//     LoadSequenceFrameIconSprite), turning through them about once in 4 s like the reference client's turning hull; frames are loaded one at a time as the
//     turn reaches them and kept; without frames (3D view, no atlas) the client's npc_<id>_icon / ship_<id>_icon, a station its company logo.
//   * Crash review 2026-12-13 (HudKit's map-build gate): no new atlas load while a map is built (a ship atlas the client holds, as for a
//     ship drawn on the map, stays usable at once); a refused portrait is asked again twice a second; the frame sets and the shown picture
//     are dropped when the map, the login or the hero's return to space changes (their atlases may be released with the last map); the
//     portrait turns only while it shows; the window is built only on a settled map.
//   * The status effect row of the reference client (icons with seconds left) is not built. TODO: the selected ship's ShipInfo.ActiveVisualModifiers
//     (the server's VisualModifierCommand list) holds its effects, but they have no times and no icon table yet (a modifier id -> the
//     client's slot bar icon, as the reference client's ui/slotbars/icons/<id>); UnitDataComponent.EffectTrait is only the client's own animation.
//   * (2026-12-14, its place 2026-12-15; user 2026-12-13: «таргет окно пропало после нажатие закрыть оно не свернулась как все значки а просто
//     пропало», 2026-12-15 with a screenshot: its icon under the last icon of the left column) its own menu icon, like the game's windows: the
//     plugin's own "target_window" item, added to the client's layout before the client reads it (Inject: a prefix on
//     FeatureMenuComponentSystem.ParseFeatureBar, which UILayoutCommandHandler.Handle calls with the server's UILayoutCommand) at the end of
//     gameNewFeatureBar (else gameFeaturesBar), always visible to the client; a server that sends such an item keeps its own (made visible, no
//     second one). No server change: any server gives the icon. MenuColumn.cs puts it last in its column at the left edge, below the mode and
//     event windows. The plugin gives it its crosshair (drawn here, Art.MenuIcon, via MenuIcon.RegisterDrawn), its tooltip "Target"
//     (LocalizationManager "target_window_title" = the title) and its click (UIMainCenterNewSystem.OnClickMenuBtn: open -> closed, closed ->
//     open). The close button and the icon fold the window into the icon (0.22 s: it shrinks and fades toward the icon's centre; the icon then
//     has the client's look of a closed window) and the icon unfolds it; closed stays closed over jumps, logins and restarts
//     (BepInEx/openorbit/target_window_closed.txt, "1" / "0"; not PlayerPrefs: those are the real game's too and shared by every client copy)
//     until the icon opens it. (Before: the button hid it until the next login with nothing to bring it back.) The panel setting
//     "target_window" (Interface) off removes the window and hides the icon within a second (an icon made while it is off is hidden as it is
//     made: no flash; FeatureBar.RefreshMenuItems and the column skip a hidden item), on brings both back, the window open. Without an icon
//     (the client's menu was built without the item) the close button hides the window until the next login and keeps nothing, and a closed
//     state kept from before does not hide it (review 2026-12-14, F1: the window was gone with no icon to bring it back). Its own place (drag
//     the title bar): BepInEx/openorbit/target_window.txt; at first on the right below the ship window.
//   * Fixes 2026-12-13 (review): the title and the name were not drawn (their boxes were lower than a line: HudKit.Text), the selection
//     flag kept the 10-a-second look running every frame while the window was closed or hidden, the setting did not bring back a window
//     closed with its button, a pilot's name took the client's relation colour.
//   * Freeze audit 2026-12-13 (only faster, the same look): the drawn pictures make no Unity call per texel (HudKit.Rgba, the colours taken
//     before the painters: the window's build was a ~100 ms frame) and are painted on a worker thread long before the build
//     (HudKit.PaintAhead at the first frame with the setting on; the build waits for it while it runs); the bar labels get a fixed size by
//     the shape of their text (11, or the size that just fits a long one, measured once per shape) instead of TMP's auto-size, which laid
//     a long text out again and again on every change; the turning portrait has a canvas of its own (a frame step rebuilds only it) and
//     each frame's size is taken once with the frame (no bounds read, no size set when it stays); what is active or shown is kept here (no
//     activeSelf / enabled read per tick).
//   * (2026-12-19, user's screenshot: "cred, uri, exp, hon" under the shield bar) the kill rewards: under the last bar what destroying the
//     selected unit pays this pilot (credits, uridium, experience, honor: the client's currency pictures and the numbers), the server's
//     numbers in a line once per selection (server/target_rewards.py, '0|OO|LOOT|'); panel setting "target_rewards". See "the kill rewards".
// The server's target line on I (TargetInfoKey.cs, world.target_info_tick) stays as it is.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = net.bigpoint.darkorbit.com.module;          // (the protocol's types, so that none can clash with a DarkOrbit name)

namespace OpenOrbit;

public class TargetWindow : MonoBehaviour
{
    public TargetWindow(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string SETTING = "target_window";
    const string ROOT = "openorbit_target_window", PLACE = "target_window";
    const float W = 282f, H = 131f, CX = 6f, CY = 25f;               // the window and its content's place (chrome insets 6, 25)
    const float BAR_X = 100f, BAR_W = 162f, BAR_H = 14f;
    static readonly float[] BAR_Y = { 24f, 41f, 58f };
    static readonly Color TITLE = HudKit.Col(0xE9E2C0), NPC = HudKit.Col(0xFF6A5C), NAME = HudKit.Col(0xE9E2C0), EMPTY = HudKit.Col(0x9FB4C2);
    static readonly Color[] FILL = { HudKit.Col(0x1E9A2A), HudKit.Col(0x1F5FBF), HudKit.Col(0xA8960F) };
    static readonly Vector2 DEFAULT_POS = new(-14f, -236f);         // top right, below the ship window, above the pilot window and minimap

    // the window
    static RectTransform root, parentRt, title, content, portraitRt, shipRt;
    static GameObject rootGo, barsGo, emptyGo, nameGo, portraitGo;
    static Image shipImg;
    static Button close;
    static RectTransform closeRt;
    static TextMeshProUGUI titleText, nameText, emptyText;
    static readonly Bar[] bars = new Bar[3];
    static Camera cam;

    sealed class Bar
    {
        internal GameObject Go;
        internal RectTransform Fill, Shine;
        internal TextMeshProUGUI Label;
        internal long Cur = -1, Max = -1;
        internal bool On = true;                     // Go's active state as last set (2026-12-13: no activeSelf read per look)
        internal float Size = LABEL_SIZE;            // the label's font size as last set
    }

    // the bar labels (2026-12-13): 11 when the text fits the bar, else the size that just fits it (7 at least, as the old auto-size's range)
    const float LABEL_SIZE = 11f, LABEL_MIN = 7f;

    // state
    static bool on = true, shown, paintedAhead;
    static bool closed, closedRead;                  // (2026-12-14) folded into its menu icon (CLOSED_FILE, read at the first frame)
    static int closedAt = -1;                        // (2026-12-15) the login (HudKit.Logins) its close button hid it at with no menu icon
    // the menu icon (2026-12-14; 2026-12-15: the plugin's own item, added to the client's layout by Inject, the left column's last)
    internal const string ITEM = "target_window";    // (MenuColumn: the column's last)
    const string TITLE_KEY = "target_window_title";
    const string CLOSED_FILE = "target_window_closed.txt";   // (2026-12-15) in BepInEx/openorbit: "1" closed into its icon, "0" open
    static float nextIcon;
    static bool iconSet, iconSaid;                   // its pictures are the plugin's / "no menu icon" said once
    static bool iconMissing;                         // (2026-12-15) the client built its menu without the item: closed never hides the window
    static string injectSaid;                        // the last line Inject logged (each different one once)
    static bool? iconOpen;                           // the look last given: window open (lit) or closed
    // the fold into the icon and out of it (2026-12-14): the window shrinks and fades toward the icon's centre, or grows back from it
    const float FOLD = 0.22f, FOLD_SCALE = 0.14f;
    static float foldAt = -1f;                       // the fold's start (HudKit.Now); -1: none
    static bool folding;                             // true: into the icon (hidden at the end), false: out of it
    static bool unfoldDue;                           // opened by the icon: unfold when it shows (until unfoldUntil)
    static float unfoldUntil;
    static Vector3 foldFrom, foldTo;                 // the window's centre at its place and the icon's centre (world)
    static Vector2 foldPlace;                        // its anchored place, given back at the end
    static CanvasGroup group;                        // the root's: the fold fades it
    static float nextTick, nextSetting, nextBuild;
    static bool dirty;                               // the selection changed: look at once
    static bool retake;                              // the selection changed while the window was hidden: taken anew when it shows
    static bool dragging;
    static Vector2 dragFrom, dragStart;
    static int said;

    // the selected unit (cached wrappers: no new ones per frame)
    static IntPtr curPtr;
    static long curId;
    static Unit curUnit;
    static BuildUnit curBuild;
    static NumericComponent curNum;
    static bool curNpc, colorDue;
    static int curFaction;                           // a station's company (its logo)
    static string curName = "", shownName, shownLang;
    static Color curColor;
    // the portrait against the client's map build (crash review 2026-12-13)
    static int seenEpoch = -1;                       // HudKit.MapEpoch the frame sets belong to
    static bool portraitDue;                         // the selection's picture is still to be loaded (refused while a map was built)
    static float nextPortrait;
    static bool emptyShown, portraitOn;              // what Empty last showed (kept here: no activeSelf read)
    static int portraitTries;
    // (2026-12-13) kept here as last written: the bars' group active, the ship picture enabled and its size
    static bool barsOn, shipOn;
    static float shipW = -1f, shipH = -1f;

    // ------------------------------------------------------------ hooks
    internal static void Apply(Harmony h)
    {
        var set = AccessTools.PropertySetter(typeof(UnitHelper), nameof(UnitHelper.Target));
        if (set != null)
            h.Patch(set, postfix: new HarmonyMethod(typeof(TargetWindow), nameof(Changed)));
        var sel = AccessTools.Method(typeof(UnitHelper), nameof(UnitHelper.SelectShip));
        if (sel != null)
            h.Patch(sel, postfix: new HarmonyMethod(typeof(TargetWindow), nameof(Changed)));
        if (set == null && sel == null)
            Log?.LogWarning("target window: the selection setters were not found (it follows the selection 10 times a second)");
        // (2026-12-14) its menu item, as the reactors' (ReactorWindow): the click, the tooltip, the pictures (drawn here); (2026-12-15) the
        // item itself, added to the client's layout as the client reads it (Inject)
        var click = AccessTools.Method(typeof(UIMainCenterNewSystem), nameof(UIMainCenterNewSystem.OnClickMenuBtn));
        if (click != null)
            h.Patch(click, prefix: new HarmonyMethod(typeof(TargetWindow), nameof(MenuClick)));
        var create = AccessTools.Method(typeof(UIMainCenterNewSystem), nameof(UIMainCenterNewSystem.CreateMenuItem));
        if (create != null)
            h.Patch(create, postfix: new HarmonyMethod(typeof(TargetWindow), nameof(MenuCreated)));
        var text = AccessTools.Method(typeof(LocalizationManager), nameof(LocalizationManager.GetTextById));
        if (text != null)
            h.Patch(text, postfix: new HarmonyMethod(typeof(TargetWindow), nameof(MenuTitle)));
        var parse = AccessTools.Method(typeof(FeatureMenuComponentSystem), nameof(FeatureMenuComponentSystem.ParseFeatureBar));
        if (parse != null)
            h.Patch(parse, prefix: new HarmonyMethod(typeof(TargetWindow), nameof(Inject)));
        if (click == null || create == null || text == null || parse == null)
            Log?.LogWarning($"target window: a menu item hook was not found (click {click != null}, made {create != null}, tooltip {text != null}, layout {parse != null})");
        MenuIcon.Log ??= Log;
        MenuIcon.RegisterDrawn(h, ITEM, () => Art.MenuIcon(false), () => Art.MenuIcon(true));
    }

    static void Changed() => dirty = true;

    // ------------------------------------------------------------ the frame
    void Update()
    {
        try
        {
            float now = HudKit.Now();                               // (Time.unscaledTime: an il2cpp call and a boxed float every frame)
            if (!closedRead)
            {
                closedRead = true;                                  // (2026-12-14) closed stays closed over restarts until its icon opens it
                closed = HudKit.ReadText(CLOSED_FILE) == "1";       // (2026-12-15) the plugin's own file, not PlayerPrefs (the real game's too)
            }
            if (now >= nextSetting)
            {
                nextSetting = now + 0.25f;                          // PanelSettings reads the file again once a second
                bool rw = PanelSettings.Flag(REWARDS, true);
                if (rw != rewardsOn)
                {
                    rewardsOn = rw;                                 // (2026-12-19) the kill rewards under the bars
                    dirty = true;
                    Log?.LogInfo("target window: kill rewards " + (rw ? "on" : "off") + " (panel setting)");
                }
                bool want = PanelSettings.Flag(SETTING, true);
                if (want != on)
                {
                    on = want;
                    Log?.LogInfo("target window: " + (on ? "on" : "off") + " (panel setting)");
                    nextIcon = 0f;                                  // (2026-12-14) its menu icon goes and comes with it, at once
                    if (!on)
                        Remove();
                    else
                    {
                        closedAt = -1;                              // switched on again: back at once, also after its close button
                        if (closed)
                            SetClosed(false);
                        nextBuild = 0f;
                        dirty = true;
                    }
                }
            }
            IconCheck(now);
            if (!on)
                return;
            if (!paintedAhead)
            {
                paintedAhead = true;                                // (2026-12-13) the pictures painted on a worker, long before the build
                HudKit.PaintAhead(Art.All);
            }
            HudKit.MapAge();                                        // (managed numbers) a map change is seen when it happens
            if (HudKit.MapEpoch != seenEpoch)
            {
                seenEpoch = HudKit.MapEpoch;
                DropFrames();
            }
            if (shown)
            {
                if (foldAt >= 0f)
                    FoldStep(now);                                  // (2026-12-14) folding: every frame, no drag
                else
                    Drag();
                if (shown)
                    Turn(now);
            }
            if (now < nextTick && !dirty)
                return;
            nextTick = now + 0.1f;
            Tick(now);
        }
        catch (Exception e)
        {
            if (said++ < 8)
                Log?.LogWarning("target window: " + e);
            nextTick = HudKit.Now() + 1f;
        }
    }

    static void Tick(float now)
    {
        bool wasDirty = dirty;
        dirty = false;                                          // taken here, so that an early return below cannot leave the 10-a-second
                                                                // look running every frame (the server selects a regenerating unit again)
        // (2026-12-14) folding into its icon: shown until the fold ends; (2026-12-15) closed hides it only while the menu has its icon (no
        // window lost with nothing to bring it back), its close button without an icon until the next login
        if ((closed && foldAt < 0f && !iconMissing) || closedAt == HudKit.Logins || !HudKit.HeroInSpace())
        {
            if (wasDirty)
                retake = true;                                  // selected while hidden: taken anew when it shows again
            Show(false);
            return;
        }
        bool was = shown;                                       // (2026-12-15) before a build (Build sets shown): a window its icon opens
        if (root == null)                                       // and that is built only now unfolds too
        {
            if (now < nextBuild || !HudKit.Settled() || HudKit.Painting())
                return;                                         // (2026-12-13) built on a settled map only (the selection is taken then),
                                                                // and not while the worker still paints its pictures
            nextBuild = now + 2f;
            if (!Build())
                return;
            wasDirty = true;
        }
        Show(true);
        if (unfoldDue)
        {
            unfoldDue = false;                                  // (2026-12-14) opened by its icon: out of the icon, when it shows now
            if (!was && now <= unfoldUntil)
                FoldStart(false, now);
        }
        string code = Lang.Code();
        if (code != shownLang)                                  // the client's language changed
        {
            shownLang = code;
            titleText.text = Lang.L("Target", "Цель");
            emptyText.text = Lang.L("Select a target", "Выберите цель");
        }
        Refresh(wasDirty, now);
    }

    static void Show(bool v)
    {
        if (root == null)
        {
            shown = false;
            return;
        }
        if (!v && foldAt >= 0f)
            FoldReset();                                        // (2026-12-14) hidden while it folds: its place and size back first
        if (shown == v && rootGo.activeSelf == v)
            return;
        shown = v;
        rootGo.SetActive(v);
        if (!v)
            dragging = false;
    }

    // the setting went off: nothing of the window stays
    static void Remove()
    {
        try
        {
            if (rootGo != null)
                UnityEngine.Object.Destroy(rootGo);
        }
        catch (Exception)
        {
        }
        Forget();
    }

    static void Forget()
    {
        root = parentRt = title = content = portraitRt = shipRt = closeRt = null;
        rootGo = barsGo = emptyGo = nameGo = portraitGo = null;
        shipImg = null;
        close = null;
        titleText = nameText = emptyText = null;
        for (int i = 0; i < bars.Length; i++)
            bars[i] = null;
        cam = null;
        shown = dragging = false;
        shownName = shownLang = null;
        shownSprite = null;
        curPtr = IntPtr.Zero;
        curUnit = null;
        curBuild = null;
        curNum = null;
        frames = null;
        icon = null;
        portraitDue = false;
        emptyShown = portraitOn = false;
        barsOn = shipOn = false;
        shipW = shipH = -1f;
        foldAt = -1f;                                           // (2026-12-14) a fold ends with the window it belonged to
        group = null;
        rewardsGo = null;                                       // (2026-12-19) the kill rewards' cells go with the window (the numbers stay)
        for (int i = 0; i < cells.Length; i++)
            cells[i] = null;
        rewardsShown = false;
        shownLootId = -1;
        shownLootVersion = -1;
    }

    // ------------------------------------------------------------ building
    static bool Build()
    {
        Forget();
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        double pics0 = HudKit.PicturesMs;
        bool saved = HudKit.LoadPlace(PLACE, out var pos);
        root = HudKit.Mount(ROOT, new Vector2(1, 1), new Vector2(1, 1), new Vector2(W, H), saved ? pos : DEFAULT_POS);
        if (root == null)
            return false;
        rootGo = root.gameObject;
        group = rootGo.GetComponent<CanvasGroup>();                // (2026-12-14) the fold fades it
        if (group == null)
            group = rootGo.AddComponent<CanvasGroup>();
        parentRt = root.parent != null ? root.parent.TryCast<RectTransform>() : null;
        root.anchoredPosition = HudKit.Clamp(root, root.anchoredPosition);
        cam = HudKit.Cam(root);
        var chrome = HudKit.Img(root, "chrome", -4, -4, W + 8, H + 8, Art.Chrome(), Color.white, true);   // blocks clicks into space
        chrome.type = Image.Type.Simple;
        title = HudKit.Box(root, "title", 0, 0, W, CY);
        HudKit.Img(title, "icon", 6, 2, 22, 22, Art.Crosshair(), Color.white);
        // 22 units high round the old middle (y 13): one line of 14 is 18.8 in the picked font, a box of 18 drew nothing
        titleText = HudKit.Text(title, "text", 37, 2, 180, 22, 14f, TITLE, TextAlignmentOptions.MidlineLeft, true);
        titleText.text = Lang.L("Target", "Цель");
        var ci = HudKit.Img(root, "close", W - 25, 10, 21, 13, Art.Close(0), Color.white, true);
        closeRt = ci.rectTransform;
        close = ci.gameObject.AddComponent<Button>();
        close.targetGraphic = ci;
        close.transition = Selectable.Transition.SpriteSwap;
        var ss = close.spriteState;
        ss.highlightedSprite = Art.Close(1);
        ss.pressedSprite = Art.Close(2);
        ss.selectedSprite = Art.Close(0);
        close.spriteState = ss;
        var nav = close.navigation;
        nav.mode = Navigation.Mode.None;
        close.navigation = nav;
        close.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)(() => Fold(true, "its close button")));   // (2026-12-14) into its icon
        content = HudKit.Box(root, "content", CX, CY, 270, 100);
        // the portrait box: fill #02060A at 0.9, a 1-unit #2C4556 border; the ship inside 82 x 82, clipped
        HudKit.Img(content, "portrait_box", 8, 8, 84, 84, Art.PortraitBox(), Color.white);
        portraitRt = HudKit.Box(content, "portrait", 9, 9, 82, 82);
        portraitRt.gameObject.AddComponent<RectMask2D>();
        HudKit.SubCanvas(portraitRt.gameObject);                 // (2026-12-13) a frame step (8 a second) rebuilds only the portrait
        shipImg = HudKit.Img(portraitRt, "ship", 41, 41, 10, 10, null, Color.white);
        shipRt = shipImg.rectTransform;
        shipRt.pivot = new Vector2(0.5f, 0.5f);
        shipRt.anchoredPosition = new Vector2(41, -41);
        shipImg.useSpriteMesh = true;                // the 2D frames are diced sprites: their own mesh, not their rectangle
        shipImg.preserveAspect = false;
        shipImg.enabled = false;
        // 19 units high round the old middle (y 13.5), still above the hit points bar (y 24): one line of 13 is 17.4, a box of 17 drew nothing
        nameText = HudKit.Text(content, "name", 100, 4, 162, 19, 13f, NAME, TextAlignmentOptions.MidlineLeft, true);
        nameText.overflowMode = TextOverflowModes.Truncate;        // a long name loses its last letters (no "…")
        barsGo = HudKit.Box(content, "bars", 0, 0, 270, 100).gameObject;
        for (int i = 0; i < 3; i++)
        {
            float y = BAR_Y[i];
            var b = new Bar();
            var back = HudKit.Img(barsGo.transform, "bar" + i, BAR_X, y, BAR_W, BAR_H, Art.BarBack(), Color.white);
            b.Go = back.gameObject;
            var fill = HudKit.Img(back.transform, "fill", 1, 1, BAR_W - 2, BAR_H - 2, null, FILL[i]);
            b.Fill = fill.rectTransform;
            var shine = HudKit.Img(back.transform, "shine", 1, 1, BAR_W - 2, 1, null, new Color(1, 1, 1, 0.25f));
            b.Shine = shine.rectTransform;
            // "999.999.999.999 / 999.999.999.999" gets smaller, not cut: (2026-12-13) a size by its text's shape (LabelSize), no auto-size
            b.Label = HudKit.Text(back.transform, "label", 0, 0, BAR_W, BAR_H, LABEL_SIZE, Color.white, TextAlignmentOptions.Center, true);
            var mat = HudKit.LabelMaterial();
            if (mat != null)
                b.Label.fontSharedMaterial = mat;
            bars[i] = b;
        }
        BuildRewards();                                      // (2026-12-19) under the bars, above them in the drawing order
        // (2026-12-13, user: «передвинь в центр иконки надпись выбор цели») in the empty portrait square, centred both ways and wrapped
        // ("Выберите" / "цель", "Select a" / "target"; 12 so the longer words of the other languages fit 84 units): it stood across the
        // whole content, over the square's right edge. Made after portrait_box: drawn above it
        emptyText = HudKit.Text(content, "empty", 8, 8, 84, 84, 12f, EMPTY, TextAlignmentOptions.Center, false, wrap: true);
        emptyText.text = Lang.L("Select a target", "Выберите цель");
        emptyGo = emptyText.gameObject;
        emptyGo.SetActive(false);
        nameGo = nameText.gameObject;
        portraitGo = portraitRt.gameObject;
        emptyShown = false;                                  // as just made: no empty text, the name and the portrait active
        portraitOn = true;
        barsOn = true;                                       // the bars as made: active; the ship picture off
        shipOn = false;
        shipW = shipH = -1f;
        shown = true;
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Log?.LogInfo(FormattableString.Invariant($"target window: built under '{root.parent.name}' at {root.anchoredPosition}{(saved ? " (saved place)" : "")} in {ms:0.0} ms (pictures {HudKit.PicturesMs - pics0:0.0} ms)"));
        return true;
    }

    // ------------------------------------------------------------ the selection
    static void Refresh(bool wasDirty, float now)
    {
        IMapUnit t = null;
        try { t = UnitHelper.Target; } catch (Exception) { }
        IntPtr p = t != null ? t.Pointer : IntPtr.Zero;
        // a new selection; the same object holding another unit (ET entities are pooled); one that could not be read, selected again; a
        // selection made while the window was hidden
        bool usable = curUnit != null || curBuild != null;
        bool fresh = retake || p != curPtr || (p != IntPtr.Zero && (usable ? IdNow() != curId : wasDirty));
        retake = false;
        if (fresh)
            Take(t, p);
        if (!Alive())
        {
            Empty(true);                                                        // nothing, or a unit already gone (the client may keep it)
            RewardsShow(false);
            return;
        }
        if (portraitDue && now >= nextPortrait)
        {
            nextPortrait = now + 0.5f;                                          // (2026-12-13) a picture refused while a map was built
            portraitTries++;
            portraitDue = !Portrait();
        }
        if (!ReferenceEquals(shownName, curName))
        {
            shownName = curName;                                // (the TMP text getter makes a new string: compared here instead)
            nameText.text = curName;
        }
        if (colorDue)
        {
            colorDue = false;                                   // once a selection (the colour getter is an il2cpp call)
            nameText.color = curColor;
        }
        long hp = -1, hpMax = 0, sh = 0, shMax = 0, nano = 0, nanoMax = 0;
        if (curNum != null)
        {
            hp = NumericComponentSystem.GetAsLong(curNum, 10011);
            hpMax = NumericComponentSystem.GetAsLong(curNum, 10021);
            sh = NumericComponentSystem.GetAsLong(curNum, 10051);
            shMax = NumericComponentSystem.GetAsLong(curNum, 10061);
            nano = NumericComponentSystem.GetAsLong(curNum, 10111);
            nanoMax = NumericComponentSystem.GetAsLong(curNum, 10121);
            // shields above 2,147,483,647 (fit32 'target.*' lines): the value and the maximum both become the real ones, or both stay
            BigNumbers.TargetReal("target.shield", ref sh, ref shMax);
            BigNumbers.TargetReal("target.nano", ref nano, ref nanoMax);
            // (2026-12-13) an alien's maximum shield is its definition + 1 (world.selection): the definition is shown, as the server's target
            // line prints it; only a real maximum (a scaled one without its line is the 2,147,483,647 top: no definition in it); a full
            // shield is the definition itself
            if (curNpc && shMax > 0 && shMax != int.MaxValue)
            {
                shMax -= 1;
                if (sh > shMax)
                    sh = shMax;
            }
        }
        Empty(false);
        bool bars0 = hpMax > 0;
        if (barsOn != bars0)
        {
            barsOn = bars0;                                     // (kept here: no activeSelf read per look)
            barsGo.SetActive(bars0);
        }
        if (!bars0)
        {
            RewardsShow(false);
            return;
        }
        Set(bars[0], hp, hpMax, true);
        Set(bars[1], sh, shMax, true);
        Set(bars[2], nano, nanoMax, nanoMax > 0);
        Rewards(nanoMax > 0);                                   // (2026-12-19) what destroying it pays, under the last bar
    }

    static long IdNow()
    {
        try
        {
            if (curUnit != null)
                return curUnit.Id;
            if (curBuild != null)
                return curBuild.Id;
        }
        catch (Exception)
        {
        }
        return 0;
    }

    static bool Alive()
    {
        try
        {
            if (curUnit != null)
                return !curUnit.IsDisposed && curUnit.GameObject != null;
            if (curBuild != null)
                return !curBuild.IsDisposed && curBuild.GameObject != null;
        }
        catch (Exception)
        {
        }
        return false;
    }

    // nothing selected: "Select a target" in the portrait square (2026-12-13; the reference client also shows it for a target without hit points); the portrait turns only
    // while it shows (2026-12-13: a gone target's frames were still turned, and loaded, behind the empty text)
    static void Empty(bool none)
    {
        if (emptyShown != none)
        {
            emptyShown = none;
            portraitOn = !none;
            emptyGo.SetActive(none);
            nameGo.SetActive(!none);
            portraitGo.SetActive(!none);
            if (none && barsOn)
            {
                barsOn = false;
                barsGo.SetActive(false);
            }
        }
    }

    static void Set(Bar b, long cur, long max, bool visible)
    {
        if (b.On != visible)
        {
            b.On = visible;                                     // (kept here: no activeSelf read per look)
            b.Go.SetActive(visible);
        }
        if (!visible || (cur == b.Cur && max == b.Max))
            return;
        b.Cur = cur;
        b.Max = max;
        float r = max > 0 ? Math.Clamp((float)((double)Math.Max(0, cur) / max), 0f, 1f) : 0f;
        float w = (BAR_W - 2) * r;
        b.Fill.sizeDelta = HudKit.V2(w, BAR_H - 2);
        b.Shine.sizeDelta = HudKit.V2(w, 1);
        string s = HudKit.NumCached(Math.Max(0, cur)) + " / " + HudKit.NumCached(max);
        float size = LabelSize(b, s);
        if (size != b.Size)
        {
            b.Size = size;
            b.Label.fontSize = size;
        }
        b.Label.text = s;
    }

    // (freeze audit 2026-12-13) the label's font size by the shape of its text instead of TMP's auto-size (which, for a text wider than the
    // bar, laid it out again and again, halving the step, on every change: up to 10 times a second under fire): its digits and its other
    // characters ("." groups, " / ") decide the width (the font's digits are equally wide), so a shape is measured once at 11 (one
    // GetPreferredValues) and kept; 11 when it fits the 162-unit bar (as the auto-size: its first try), else the size that just fits,
    // in the auto-size's 0.05 steps, 7 at least
    static readonly Dictionary<int, float> labelSizes = new();

    static float LabelSize(Bar b, string s)
    {
        int digits = 0, others = 0;
        foreach (char ch in s)
        {
            if (ch >= '0' && ch <= '9')
                digits++;
            else
                others++;
        }
        int key = digits * 1024 + others;
        if (labelSizes.TryGetValue(key, out float size))
            return size;
        // measured at the label's size now and scaled to 11 (a text's width grows with its size)
        float w = HudKit.Width(b.Label, s) * (LABEL_SIZE / Math.Max(1f, b.Size));
        const float FIT = BAR_W - 1f;                           // a unit to spare: TMP's own edge test, not the measure, decides a cut
        size = w <= FIT ? LABEL_SIZE : Math.Max(LABEL_MIN, (int)(LABEL_SIZE * FIT / w * 20f) / 20f);
        if (labelSizes.Count > 256)
            labelSizes.Clear();
        labelSizes[key] = size;
        return size;
    }

    // a new selection: its components, name, colour and portrait (once, not every look)
    static void Take(IMapUnit t, IntPtr p)
    {
        curPtr = p;
        curId = 0;
        curUnit = null;
        curBuild = null;
        curNum = null;
        curNpc = false;
        curFaction = 0;
        curName = "";
        curColor = NAME;
        colorDue = true;
        frames = null;
        icon = null;
        portraitDue = false;
        if (shipImg != null)
            ShipOn(false);                                       // never the last target's picture
        shownSprite = null;
        for (int i = 0; i < bars.Length; i++)
            if (bars[i] != null)
                bars[i].Cur = bars[i].Max = -1;
        if (t == null)
            return;
        try
        {
            if (t.GetUnitType() == EnumUnitType.Build)
            {
                var bu = t.TryCast<BuildUnit>();
                if (bu == null || bu.IsDisposed || bu.GameObject == null)
                    return;
                curBuild = bu;
                curId = bu.Id;
                curNum = bu.GetComponent<NumericComponent>();
                var info = bu.BuildInfo;
                curName = Clean(info != null ? info.Name : "");
                curColor = NAME;
                curFaction = info != null ? info.FactionID : 0;
                portraitDue = !StationPortrait(curFaction);
            }
            else
            {
                var u = t.TryCast<Unit>();
                if (u == null || u.IsDisposed || u.GameObject == null)
                    return;
                curUnit = u;
                curId = u.Id;
                curNum = u.GetComponent<NumericComponent>();
                curNpc = ServerNpc(u);
                curName = Clean(UnitName(u));
                curColor = curNpc ? NPC : NAME;                  // the measured rule: an alien red, everything else the light name colour
                portraitDue = !ShipPortrait(u);
            }
            nextPortrait = HudKit.Now() + 0.5f;
        }
        catch (Exception e)
        {
            if (said++ < 8)
                Log?.LogWarning("target window: selection: " + e.Message);
            curUnit = null;
            curBuild = null;
            curNum = null;
        }
    }

    // an alien as the server made it: the npc flag of its ShipCreateCommand (UnitFactory.Create puts it into the ship's UnitInfo.IsNpc),
    // the flag the server's own + 1 rule follows (2026-12-13); Unit.IsNpc (the ship pattern's type) when the flag cannot be read
    static bool ServerNpc(Unit u)
    {
        try
        {
            var sc = u.GetComponent<ShipComponent>();
            var flag = sc != null && sc.Info != null ? sc.Info.IsNpc : null;
            if (flag != null)
                return flag.Value;
        }
        catch (Exception)
        {
        }
        try { return u.IsNpc(); }
        catch (Exception) { return false; }
    }

    static string UnitName(Unit u)
    {
        try
        {
            var sc = u.GetComponent<ShipComponent>();
            var n = sc != null && sc.Info != null && sc.Info.Username != null ? sc.Info.Username.Value : null;
            if (!string.IsNullOrEmpty(n))
                return n;
        }
        catch (Exception)
        {
        }
        try { return UnitHelper.GetPlayerName(u) ?? ""; }
        catch (Exception) { return ""; }
    }

    // an alien's decorations "-=[ Lordakia ]=-" off, as the server's target line (world.py target_info_tick)
    static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        const string DECO = "-=[]:.{}()\\/* \t";
        int a = 0, b = s.Length - 1;
        while (a <= b && DECO.IndexOf(s[a]) >= 0)
            a++;
        while (b >= a && DECO.IndexOf(s[b]) >= 0)
            b--;
        return a > b ? s.Trim() : s.Substring(a, b - a + 1);
    }

    // ------------------------------------------------------------ the kill rewards (2026-12-19)
    // User 2026-12-19 (a screenshot: "cred, uri, exp, hon" drawn under the shield bar): what destroying the selected unit pays this pilot.
    // The server's numbers (server/target_rewards.py: the npc data of the active world, the pilot's boosters, formation, skills, event and
    // panel multipliers and group share; for a pilot the experience and honor, or the penalty for one of one's own company) come in a
    // LegacyModule line once per selection, "0|OO|LOOT|<id>|<credits>|<uridium>|<ep>|<honor>" (an empty field: not shown; BigNumbers.Line
    // hands it here), kept by the unit's id (the last LOOT_KEEP; forgotten at the "0|OO|BIG|*|-" reset the server sends at every login and
    // map change, before any selection there). Under the last bar at the bars' x: 2 x 2 cells (credits | uridium / experience | honor), each
    // the client's own currency picture (Items atlas, as the Log tab's chips) at 12 units and the number grouped 999.999.999 in the
    // currency's colour, red when it is taken from the pilot; with the nano hull bar shown and more than two cells, one row of four. Laid out
    // only when the selection or its line changes (no work per look). Panel setting "target_rewards" (Interface, on), read live.
    internal const string LOOT_TAG = "0|OO|LOOT|";
    internal const string REWARDS = "target_rewards";
    const int LOOT_KEEP = 64;
    const float CELL_H = 14f, CELL_STEP = 17f, CELL_ICON = 12f, CELL_GAP = 3f, CELL_SIZE = 11f, CELL_MIN = 7f;
    static readonly string[][] CELL_ICONS = { new[] { "credits_30x30" }, new[] { "uridium_30x30" }, new[] { "experience_30x30" }, new[] { "honour_30x30" } };
    static readonly Color[] CELL_COL = { HudKit.Col(0xF4D58D), HudKit.Col(0xC9A0FF), HudKit.Col(0x8FE3FF), HudKit.Col(0xFF9F6B) };
    static readonly Color LOSS = HudKit.Col(0xFF6A5C);
    static readonly Dictionary<long, long?[]> loot = new();
    static readonly Queue<long> lootOrder = new();
    static int lootVersion, shownLootVersion = -1, shownCount, lootSaid;
    static long shownLootId = -1;
    static bool rewardsOn = true, rewardsShown, shownNano, cellIconsDue;
    static GameObject rewardsGo;

    sealed class Cell
    {
        internal GameObject Go;
        internal RectTransform Rt, TextRt;
        internal Image Icon;
        internal TextMeshProUGUI Text;
        internal bool On = true;                     // Go's active state as last set
        internal bool IconOn = true;                 // the picture's enabled state as last set
        internal float Size = CELL_SIZE;             // the number's font size as last set
        internal Sprite Shown;                       // the picture given
    }

    static readonly Cell[] cells = new Cell[4];

    static void BuildRewards()
    {
        rewardsGo = HudKit.Box(content, "rewards", 0, 0, 270, 100).gameObject;
        var mat = HudKit.LabelMaterial();
        for (int i = 0; i < cells.Length; i++)
        {
            var rt = HudKit.Box(rewardsGo.transform, "reward" + i, BAR_X, BAR_Y[2], BAR_W / 2f, CELL_H);
            var c = new Cell { Go = rt.gameObject, Rt = rt };
            c.Icon = HudKit.Img(rt, "icon", 0, (CELL_H - CELL_ICON) / 2f, CELL_ICON, CELL_ICON, null, Color.white);
            c.Icon.preserveAspect = true;
            c.Icon.enabled = false;
            c.IconOn = false;
            c.Text = HudKit.Text(rt, "amount", CELL_ICON + CELL_GAP, 0, BAR_W / 2f - CELL_ICON - CELL_GAP - 2f, CELL_H, CELL_SIZE, CELL_COL[i],
                                 TextAlignmentOptions.MidlineLeft, true);
            if (mat != null)
                c.Text.fontSharedMaterial = mat;
            c.TextRt = c.Text.rectTransform;
            cells[i] = c;
        }
        rewardsGo.SetActive(false);
        rewardsShown = false;
        shownLootId = -1;
        shownLootVersion = -1;
        cellIconsDue = true;
    }

    // the server's line (BigNumbers.Line): "<id>|<credits>|<uridium>|<ep>|<honor>"
    internal static void TakeLoot(string rest)
    {
        try
        {
            var p = rest.Split('|');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (p.Length < 5 || !long.TryParse(p[0], System.Globalization.NumberStyles.Integer, inv, out long id))
                return;
            var v = new long?[4];
            for (int i = 0; i < 4; i++)
                v[i] = long.TryParse(p[i + 1], System.Globalization.NumberStyles.Integer, inv, out long x) ? x : null;
            if (!loot.ContainsKey(id))
            {
                lootOrder.Enqueue(id);
                while (lootOrder.Count > LOOT_KEEP)
                    loot.Remove(lootOrder.Dequeue());
            }
            loot[id] = v;
            lootVersion++;
            dirty = true;                                       // shown at the next frame when it is the selection's
            if (lootSaid++ < 6)
                Log?.LogInfo("target window: kill rewards for " + rest);
        }
        catch (Exception e)
        {
            if (said++ < 8)
                Log?.LogWarning("target window: kill rewards line: " + e.Message);
        }
    }

    // the server's reset line at a login or map change (BigNumbers.Keep "*"): another map's units may come with the same ids
    internal static void ForgetLoot()
    {
        loot.Clear();
        lootOrder.Clear();
        lootVersion++;
        dirty = true;
    }

    static void RewardsShow(bool v)
    {
        if (rewardsGo == null || rewardsShown == v)
            return;
        rewardsShown = v;
        rewardsGo.SetActive(v);
    }

    // the selection's rewards under the bars (nano: the nano hull bar is shown, the cells go below it)
    static void Rewards(bool nano)
    {
        if (rewardsGo == null)
            return;
        if (!rewardsOn || curId == 0 || !loot.TryGetValue(curId, out var v) || v == null)
        {
            RewardsShow(false);
            return;
        }
        if (curId == shownLootId && lootVersion == shownLootVersion && nano == shownNano && !cellIconsDue)
        {
            RewardsShow(shownCount > 0);                        // as laid out (hidden meanwhile with no bars)
            return;
        }
        int count = 0;
        for (int i = 0; i < 4; i++)
            if (v[i].HasValue)
                count++;
        shownLootId = curId;
        shownLootVersion = lootVersion;
        shownNano = nano;
        shownCount = count;
        if (count == 0)
        {
            cellIconsDue = false;
            RewardsShow(false);                                 // the server: nothing to show (a friendly ship, one never attacked ...)
            return;
        }
        int perRow = nano && count > 2 ? 4 : 2;
        float y0 = nano ? BAR_Y[2] + CELL_STEP : BAR_Y[2];      // under the shield bar, or under the nano hull bar
        float cw = BAR_W / perRow, tw = cw - CELL_ICON - CELL_GAP - 2f;
        bool due = false;
        int k = 0;
        for (int i = 0; i < 4; i++)
        {
            var c = cells[i];
            bool has = v[i].HasValue;
            if (c.On != has)
            {
                c.On = has;
                c.Go.SetActive(has);
            }
            if (!has)
                continue;
            int col = k % perRow, row = k / perRow;
            k++;
            c.Rt.anchoredPosition = HudKit.V2(BAR_X + col * cw, -(y0 + row * CELL_STEP));
            c.Rt.sizeDelta = HudKit.V2(cw, CELL_H);
            var icon = HudKit.FirstIcon(CELL_ICONS[i], out bool waiting);   // the client's own picture (kept by HudKit once loaded)
            due |= waiting;
            if (!ReferenceEquals(icon, c.Shown))
            {
                c.Shown = icon;
                if (icon != null)
                    c.Icon.sprite = icon;
            }
            bool iconOn = icon != null;
            if (c.IconOn != iconOn)
            {
                c.IconOn = iconOn;
                c.Icon.enabled = iconOn;
            }
            float tx = iconOn ? CELL_ICON + CELL_GAP : 0f, w = iconOn ? tw : tw + CELL_ICON + CELL_GAP;
            c.TextRt.anchoredPosition = HudKit.V2(tx, c.TextRt.anchoredPosition.y);
            c.TextRt.sizeDelta = HudKit.V2(w, c.TextRt.sizeDelta.y);
            long n = v[i].Value;
            string s = HudKit.NumCached(n);
            c.Text.color = n < 0 ? LOSS : CELL_COL[i];
            float size = CellSize(c, s, w);
            if (size != c.Size)
            {
                c.Size = size;
                c.Text.fontSize = size;
            }
            c.Text.text = s;
        }
        cellIconsDue = due;                                     // a picture refused while a map was built: taken again at the next look
        RewardsShow(true);
    }

    // the number's size: 11 when it fits the cell, else the size that just fits (7 at least), measured once per shape and width (LabelSize)
    static readonly Dictionary<long, float> cellSizes = new();

    static float CellSize(Cell c, string s, float width)
    {
        int digits = 0, others = 0;
        foreach (char ch in s)
        {
            if (ch >= '0' && ch <= '9')
                digits++;
            else
                others++;
        }
        long key = ((long)(width * 4f) << 20) | ((long)digits << 10) | (long)others;
        if (cellSizes.TryGetValue(key, out float size))
            return size;
        float w = HudKit.Width(c.Text, s) * (CELL_SIZE / Math.Max(1f, c.Size));
        float fit = width - 1f;
        size = w <= fit ? CELL_SIZE : Math.Max(CELL_MIN, (int)(CELL_SIZE * fit / w * 20f) / 20f);
        if (cellSizes.Count > 256)
            cellSizes.Clear();
        cellSizes[key] = size;
        return size;
    }

    // what the rewards row shows (LiveCheck)
    static string RewardsReport()
    {
        if (rewardsGo == null)
            return "rewards not built";
        bool has = loot.TryGetValue(curId, out var v);
        string line = has ? string.Join("|", Array.ConvertAll(v, x => x.HasValue ? x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "")) : "none";
        if (!rewardsGo.activeInHierarchy)
            return $"rewards hidden (setting {(rewardsOn ? "on" : "off")}, line for {curId}: {line}, {loot.Count} kept)";
        var b = new System.Text.StringBuilder("rewards");
        string[] names = { "credits", "uridium", "experience", "honor" };
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            if (c == null || !c.On)
                continue;
            var pos = c.Rt.anchoredPosition;
            b.Append($" {names[i]} '{c.Text.text}' at ({pos.x:0.#}, {-pos.y:0.#}) size {c.Size:0.##}{(c.IconOn ? " icon " + (c.Shown != null ? c.Shown.name : "?") : " no icon")}");
        }
        b.Append($" (line for {curId}: {line})");
        return b.ToString();
    }

    // ------------------------------------------------------------ the portrait
    sealed class Frames
    {
        internal string Key;
        internal Sprite[] Sprites;
        internal Vector2[] Sizes;                    // (2026-12-13) each frame's size (Size), taken once with the frame: no bounds read a step
        internal float Scale;
    }

    static readonly Dictionary<string, Frames> frameSets = new(StringComparer.Ordinal);
    static Frames frames;
    static Sprite icon, shownSprite;
    static int frame;
    static float nextFrame, step = 0.125f;
    static readonly string[] NUMBERS = MakeNumbers(256);

    static string[] MakeNumbers(int n)
    {
        var a = new string[n + 1];
        for (int i = 0; i <= n; i++)
            a[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return a;
    }

    static bool TwoD()
    {
        try
        {
            var c = Camera.main;
            return c != null && c.orthographic;
        }
        catch (Exception)
        {
            return true;
        }
    }

    // the selection's picture again (a load refused while a map was built, or the frames dropped on a map change); true: done
    static bool Portrait()
    {
        if (curUnit != null)
            return ShipPortrait(curUnit);
        if (curBuild != null)
            return StationPortrait(curFaction);
        return true;
    }

    // true: the portrait is what it will be (frames, an icon, or nothing to be had); false: a load was refused (a map is being built), the
    // icon may stand in meanwhile, Refresh asks again
    static bool ShipPortrait(Unit u)
    {
        bool wait = false;
        if (TwoD())
        {
            string key = null;
            try { key = u.GetResKey(); } catch (Exception) { }
            frames = FramesOf(key, ref wait);
        }
        if (frames != null)
        {
            int start = 0;
            try
            {
                var sc = u.GetComponent<ShipComponent>();
                if (sc != null)
                    start = sc.SpriteIndex - 1;                 // the frame the ship shows now: the turn starts from its heading
            }
            catch (Exception)
            {
            }
            int n = frames.Sprites.Length;
            frame = ((start % n) + n) % n;
            step = Math.Max(1f / 30f, 4f / n);                  // one turn in about 4 s (the reference client: 64 directions at 16 a second)
            nextFrame = 0f;
            ShowFrame();
            return true;
        }
        // no frames: the client's small icon of the alien (npc_<id>_icon) or ship (ship_<id>_icon), Items atlas
        string name = null;
        try
        {
            var cfg = u.Config;
            var def = Game.Scene != null ? Game.Scene.GetComponent<GameDefine>() : null;
            if (cfg != null && def != null)
                name = u.IsNpc() ? GameDefineSystem.GetNpcIcon(def, cfg.NpcId) : GameDefineSystem.GetShipIcon(def, cfg.ShipId);
            name = string.IsNullOrEmpty(name) ? null : name + "_icon";
            icon = HudKit.Icon(name);
        }
        catch (Exception)
        {
            icon = null;
        }
        if (icon == null && name != null && !HudKit.IconMissing(name))
            wait = true;                                        // refused for now (not missing)
        Still(icon, 56f);
        return !wait;
    }

    static bool StationPortrait(int f)
    {
        string logo = f == 1 ? "faction_logo_MMO" : f == 2 ? "faction_logo_EIC" : f == 3 ? "faction_logo_VRU" : null;
        icon = logo != null ? HudKit.Icon(logo, "Misc") : null;
        Still(icon, 52f);
        return icon != null || logo == null || HudKit.IconMissing(logo, "Misc");
    }

    // (crash review 2026-12-13) a new map, login or return to space: the last map's frame sets and the picture taken from them are not kept
    // (their atlases may be released with the map); the selection's portrait is asked again (a target that lives on gets it back)
    static void DropFrames()
    {
        frameSets.Clear();
        frames = null;
        icon = null;
        shownSprite = null;
        if (shipImg != null)                                     // (Unity's check: not on a window destroyed with WindowRoot)
        {
            ShipOn(false);
            shipImg.sprite = null;
        }
        portraitDue = curUnit != null || curBuild != null;
        nextPortrait = 0f;
    }

    // (2026-12-13) the ship picture on or off, and its size, written only when they change (kept here: no enabled read, and a size set
    // that changes nothing still dirties the portrait)
    static void ShipOn(bool v)
    {
        if (shipOn == v)
            return;
        shipOn = v;
        shipImg.enabled = v;
    }

    static void ShipSize(float w, float h)
    {
        if (w == shipW && h == shipH)
            return;
        shipW = w;
        shipH = h;
        shipRt.sizeDelta = HudKit.V2(w, h);
    }

    // a still picture fitted into `fit` units
    static void Still(Sprite s, float fit)
    {
        if (shipImg == null)
            return;
        if (s == null)
        {
            ShipOn(false);
            return;
        }
        var b = Size(s);
        float k = Math.Min(fit / Math.Max(1e-3f, b.x), fit / Math.Max(1e-3f, b.y));
        k = Math.Min(k, 2f * PixelsPerUnit(s));                   // a small icon at most twice its size
        shownSprite = s;
        shipImg.sprite = s;
        ShipSize(b.x * k, b.y * k);
        ShipOn(true);
    }

    // a sprite's size as the UI draws its mesh (Image.useSpriteMesh maps the vertices through the bounds: the client's diced ship frames
    // have a mesh of their own)
    static Vector2 Size(Sprite s)
    {
        var b = s.bounds.size;
        if (b.x > 0f && b.y > 0f)
            return new Vector2(b.x, b.y);
        var r = s.rect;
        float ppu = PixelsPerUnit(s);
        return new Vector2(r.width / ppu, r.height / ppu);
    }

    static float PixelsPerUnit(Sprite s)
    {
        float ppu = s.pixelsPerUnit;
        return ppu > 0f ? ppu : 100f;
    }

    // the 2D frames of a ship atlas (cached per key until the map changes; a key without frames remembered as such); `wait`: refused for
    // now (no new atlas load while a map is built: not remembered, asked again)
    static Frames FramesOf(string key, ref bool wait)
    {
        if (string.IsNullOrEmpty(key))
            return null;
        if (frameSets.TryGetValue(key, out var f))
            return f.Sprites != null ? f : null;
        if (!HudKit.MayLoadFrames(key))
        {
            wait = true;
            return null;
        }
        if (frameSets.Count > 48)
            frameSets.Clear();
        f = new Frames { Key = key };
        frameSets[key] = f;
        int n = 0;
        try { n = IconHelper.GetSequenceFrameSpriteCount(key); } catch (Exception) { }
        if (n <= 0 || n > 256)
            return null;
        f.Sprites = new Sprite[n];
        f.Sizes = new Vector2[n];
        var first = Load(f, 0);
        if (first == null)
        {
            f.Sprites = null;
            return null;
        }
        var b = f.Sizes[0];
        f.Scale = Math.Min(1.6f * PixelsPerUnit(first), Math.Min(70f / Math.Max(1e-3f, b.x), 70f / Math.Max(1e-3f, b.y)));   // 82 - margin 6 a side
        return f;
    }

    // one frame, loaded when the turn reaches it; a frame released with its atlas is never shown again (loaded anew); (2026-12-13) no new
    // atlas load while a map is built (null: the turn shows the last frame and asks again at its next step); its size taken with it
    static Sprite Load(Frames f, int i)
    {
        var s = f.Sprites[i];
        if ((object)s != null)
        {
            if (s != null)                                   // (Unity's check: released with its atlas compares == null)
                return s;
            f.Sprites[i] = s = null;
        }
        if (!HudKit.MayLoadFrames(f.Key))
            return null;
        try { s = IconHelper.LoadSequenceFrameIconSprite(f.Key, NUMBERS[i + 1]); }
        catch (Exception) { s = null; }
        if (s != null)
        {
            try { f.Sizes[i] = Size(s); }
            catch (Exception) { s = null; }
        }
        f.Sprites[i] = s;
        return s;
    }

    // one turn step: the sprite swap and, only when the frame's size differs, the size (2026-12-13: the size was read from the sprite's
    // bounds and written every step)
    static void ShowFrame()
    {
        if (frames == null || shipImg == null)
            return;
        var s = Load(frames, frame);
        if (s == null)
            return;
        if (ReferenceEquals(s, shownSprite))
            return;
        shownSprite = s;                                     // (the sprite getter would make a new wrapper every step)
        var b = frames.Sizes[frame];
        shipImg.sprite = s;
        ShipSize(b.x * frames.Scale, b.y * frames.Scale);
        ShipOn(true);
    }

    // the turning portrait: one frame on (time based, not every frame); only while the portrait shows
    static void Turn(float now)
    {
        if (frames == null || !portraitOn || now < nextFrame)
            return;
        nextFrame = now + step;
        frame = (frame + 1) % frames.Sprites.Length;
        ShowFrame();
    }

    // ------------------------------------------------------------ dragging (the title bar, not its close button)
    static void Drag()
    {
        if ((object)parentRt == null)                        // (a managed check: Unity's == is an il2cpp call every frame)
            return;
        if (!dragging)
        {
            if (!Input.GetMouseButtonDown(0) || !HudKit.Over(title, cam) || HudKit.Over(closeRt, cam) || !HudKit.OnTop(root))
                return;
            if (!HudKit.Local(parentRt, cam, out dragFrom))
                return;
            dragging = true;
            dragStart = root.anchoredPosition;
            return;
        }
        if (!Input.GetMouseButton(0))
        {
            dragging = false;
            root.anchoredPosition = HudKit.Clamp(root, root.anchoredPosition);
            HudKit.SavePlace(PLACE, root.anchoredPosition);
            return;
        }
        if (HudKit.Local(parentRt, cam, out var p))
            root.anchoredPosition = dragStart + (p - dragFrom);
    }

    // ------------------------------------------------------------ the menu icon and the fold (2026-12-14)
    // (2026-12-15) the plugin's own menu item, put into the server's UILayoutCommand before the client reads it (UILayoutCommandHandler.
    // Handle -> ParseFeatureBar -> CreateFeatureBar -> CreateFeatureItem for every item): at the end of gameNewFeatureBar (the second row;
    // else gameFeaturesBar), always visible to the client, so that its ShowMenuList makes the icon whenever it builds the menu and the
    // plugin never makes one itself (MenuCreated hides it at once while the setting is off); MenuColumn puts it last in the left column. A
    // server that sends a "target_window" item keeps its own (made visible), no second one. The new references are stored only by IL2CPP's
    // own code (the constructors, List.Add: with their write barriers, GcSafe.cs); the visible flag is a plain bool
    static void Inject(P.UILayoutCommand __1)
    {
        try
        {
            var bars = __1 != null ? __1.featureBars : null;
            if (bars == null)
                return;
            P.UIFeatureBarCommand second = null, first = null;
            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                var items = bar != null ? bar.featureBarItems : null;
                if (items == null)
                    continue;
                for (int j = 0; j < items.Count; j++)
                {
                    var it = items[j];
                    if (it == null || it.itemId != ITEM)
                        continue;
                    if (!it.visible)
                        it.visible = true;
                    InjectSaid("the server's own menu item is used (visible)");
                    return;
                }
                var type = bar.featureBarType;
                if (type == P.UIFeatureBarCommand.FeatureBarType.GAME_NEW_FEATURE_BAR)
                    second ??= bar;
                else if (type == P.UIFeatureBarCommand.FeatureBarType.GAME_FEATURE_BAR)
                    first ??= bar;
            }
            var into = second ?? first;
            if (into == null)
            {
                InjectSaid("no game feature bar in the client's layout: no menu icon");
                return;
            }
            // the tooltip as the client makes its own windows' (CreateFeatureWindow), the empty help text of the server's items; the window's
            // numbers are never used (the client opens no window of this name: MenuClick)
            var help = new P.MessageKeyListWildcardCommand(new Il2CppSystem.Collections.Generic.List<P.MessageKeyListWildcardModule>());
            var item = new P.WindowItemCommand(ITEM, true, FeatureMenuComponentSystem.GetMessageKeyListWildcardCommand(TITLE_KEY), TITLE_KEY,
                                               0, 0, (int)W, (int)H, false, help);
            into.featureBarItems.Add(item);
            InjectSaid("its menu item added at the end of " + (second != null ? "gameNewFeatureBar (the second row)" : "gameFeaturesBar (the first row)"));
        }
        catch (Exception e)
        {
            InjectSaid("its menu item was not added: " + e.Message, true);
        }
    }

    static void InjectSaid(string s, bool warn = false)
    {
        if (s == injectSaid)
            return;                                             // (each login reads a layout: a line once, until another one)
        injectSaid = s;
        if (warn)
            Log?.LogWarning("target window: " + s);
        else
            Log?.LogInfo("target window: " + s);
    }

    static bool MenuClick(UIMainCenterNew __0, FeatureItemVo __1)
    {
        if (__1 == null || __1.ItemID != ITEM)
            return true;
        if (on)
            Fold(!closed && closedAt != HudKit.Logins, "its menu icon");    // (hidden until the next login counts as closed: the icon opens it)
        return false;                                           // the client has no window of this name
    }

    static void MenuCreated(UIMainCenterNew __0, FeatureItemVo __2)
    {
        if (__2 == null || __2.ItemID != ITEM)
            return;
        iconSet = false;                                        // pictures and look again at the next look (the menu holds the item by then)
        iconOpen = null;
        iconMissing = false;
        nextIcon = 0f;
        try
        {
            // (2026-12-15) the setting off: hidden as it is made (CreateMenuItem has put it into MenuItemDic already), so that ShowMenuList's
            // closing RefreshMenuItems and the column skip it: no flash
            GameObject go = null;
            if (!PanelSettings.Flag(SETTING, true) && __0 != null && __0.MenuItemDic != null && __0.MenuItemDic.TryGetValue(ITEM, out go) && go != null)
                go.SetActive(false);
        }
        catch (Exception e)
        {
            if (said++ < 8)
                Log?.LogWarning("target window: menu icon made: " + e.Message);
        }
    }

    static void MenuTitle(string __0, ref string __result)
    {
        if (__0 == TITLE_KEY)
            __result = Lang.L("Target", "Цель");
    }

    // close: folded into the icon (while shown: shrinking toward it first); open: back at its place, out of the icon as it shows.
    // (2026-12-15, review F1) no icon in the client's menu: the close button hides it until the next login and keeps nothing
    static void Fold(bool close, string by)
    {
        try
        {
            float now = HudKit.Now();
            if (close)
            {
                if (IconObject(MainCenter()) == null)
                {
                    closedAt = HudKit.Logins;
                    unfoldDue = false;
                    Show(false);
                    Log?.LogInfo("target window: no menu icon: hidden until the next login (" + by + ")");
                    return;
                }
                if (closed)
                    return;
                SetClosed(true);
                nextIcon = 0f;                                  // the icon's look at once
                unfoldDue = false;
                if (shown && FoldStart(true, now))
                    Log?.LogInfo("target window: folds into its menu icon (" + by + ")");
                else
                {
                    Show(false);
                    Log?.LogInfo("target window: closed into its menu icon (" + by + ")");
                }
            }
            else
            {
                if (!closed && closedAt != HudKit.Logins)
                    return;
                closedAt = -1;
                if (closed)
                    SetClosed(false);
                nextIcon = 0f;                                  // the icon's look at once
                if (foldAt >= 0f)
                    FoldReset();                                // opened again while it folded: back at once
                unfoldDue = !shown;
                unfoldUntil = now + 1.5f;
                dirty = true;                                   // shown at the next look
                Log?.LogInfo("target window: opened (" + by + ")");
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("target window: " + by + ": " + e.Message);
        }
    }

    // (2026-12-15) closed or open kept in BepInEx/openorbit/target_window_closed.txt (HudKit's rule: the plugin's own files, not PlayerPrefs,
    // which are the real game's too and shared by every client copy and the live checks)
    static void SetClosed(bool v)
    {
        closed = v;
        try
        {
            string dir = Path.Combine(Paths.BepInExRootPath, "openorbit");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, CLOSED_FILE), v ? "1" : "0");
        }
        catch (Exception e)
        {
            Log?.LogWarning("target window: the closed state was not kept: " + e.Message);
        }
    }

    static UIMainCenterNew MainCenter()
    {
        var zone = Game.ZoneScene;
        var ui = zone != null ? zone.GetComponent<UIComponent>() : null;
        if (ui == null || ui.AllWindowsDic == null)
            return null;
        UIBaseWindow bw = null;
        if (!ui.AllWindowsDic.TryGetValue((int)WindowId.WindowIDMainCenterNew, out bw) || bw == null)
            return null;
        return bw.GetComponent<UIMainCenterNew>();
    }

    static GameObject IconObject(UIMainCenterNew mc)
    {
        GameObject go = null;
        if (mc == null || mc.MenuItemDic == null || !mc.MenuItemDic.TryGetValue(ITEM, out go) || go == null)
            return null;
        return go;
    }

    // (2026-12-15) a menu the client has built: one of its items alive (not only the destroyed ones of a menu being built anew)
    static bool MenuBuilt(UIMainCenterNew mc)
    {
        foreach (var kv in mc.MenuItemDic)
            if (kv.Value != null)
                return true;
        return false;
    }

    // the icon (every 2 s, at once after a change): the client makes it with its menu (Inject: always visible to the client); shown while the
    // setting is on, hidden while it is off (the client's layout and the column then close up, on again they take it back as the column's
    // last); its pictures and the client's look of an open (lit) or closed window, given again when the client changed it (not while the
    // mouse is on it: the client's own hover look stays then). (2026-12-15) A menu built without the item: iconMissing (closed hides nothing)
    static void IconCheck(float now)
    {
        if (now < nextIcon)
            return;
        nextIcon = now + (iconSet ? 2f : 1f);
        try
        {
            var mc = MainCenter();
            if (mc == null || mc.MenuItemDic == null)
                return;
            var go = IconObject(mc);
            iconMissing = go == null && MenuBuilt(mc);                  // the client built its menu without the item
            if (go == null)
            {
                if (iconMissing && !iconSaid)
                {
                    iconSaid = true;
                    Log?.LogInfo("target window: no menu icon (the client's menu has no target_window item): its close button hides it until the next login");
                }
                return;
            }
            if (go.activeSelf != on)
            {
                go.SetActive(on);
                Log?.LogInfo("target window: menu icon " + (on ? "shown" : "hidden") + " (panel setting)");
                var bar = mc.TopLeftBar;
                if (bar != null)
                    bar.RefreshMenuItems();                     // the client lays out the active items only; then MenuColumn's postfix closes
                                                                // the column up or puts the icon back as its last
            }
            if (!on)
                return;
            bool open = !closed && closedAt != HudKit.Logins, had = iconSet;
            iconSet = MenuIcon.Fix(go, ITEM, open, iconOpen != open || !Hovered(go));
            iconOpen = open;
            if (iconSet && !had)
                Log?.LogInfo("target window: menu icon like the others");
        }
        catch (Exception e)
        {
            if (said++ < 8)
                Log?.LogWarning("target window: menu icon: " + e.Message);
        }
    }

    static bool Hovered(GameObject go)
    {
        var rt = go.transform.TryCast<RectTransform>();
        return rt != null && HudKit.Over(rt, HudKit.Cam(rt));
    }

    // the icon's centre on the window's canvas (world); false when it is not on the screen (no item, hidden, the menu hidden)
    static bool IconPoint(out Vector3 w)
    {
        w = default;
        var go = IconObject(MainCenter());
        if (go == null || !go.activeInHierarchy || (object)parentRt == null)
            return false;
        var rt = go.transform.TryCast<RectTransform>();
        if (rt == null)
            return false;
        var r = rt.rect;
        var c = rt.TransformPoint(new Vector3(r.x + r.width * 0.5f, r.y + r.height * 0.5f, 0f));
        var screen = RectTransformUtility.WorldToScreenPoint(HudKit.Cam(rt), c);
        return RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRt, screen, cam, out w);
    }

    static Vector3 Centre()
    {
        var r = root.rect;
        return root.TransformPoint(new Vector3(r.x + r.width * 0.5f, r.y + r.height * 0.5f, 0f));
    }

    static bool FoldStart(bool into, float now)
    {
        if ((object)root == null || !IconPoint(out var icon))
            return false;
        FoldReset();
        folding = into;
        foldPlace = root.anchoredPosition;
        foldFrom = Centre();
        foldTo = icon;
        foldAt = now;
        dragging = false;
        FoldStep(now);
        return true;
    }

    // one frame of the fold: k = 0 at its place and size, 1 at the icon's centre, FOLD_SCALE of its size and faded (the root alone moves
    // and scales: its pivot and anchors stay, its place is given back at the end)
    static void FoldStep(float now)
    {
        float t = Math.Clamp((now - foldAt) / FOLD, 0f, 1f);
        float e = t * t * (3f - 2f * t);
        float k = folding ? e : 1f - e;
        float s = 1f + (FOLD_SCALE - 1f) * k;
        root.localScale = new Vector3(s, s, 1f);
        var have = Centre();
        var p = root.position;
        root.position = new Vector3(p.x + foldFrom.x + (foldTo.x - foldFrom.x) * k - have.x, p.y + foldFrom.y + (foldTo.y - foldFrom.y) * k - have.y,
                                    p.z + foldFrom.z + (foldTo.z - foldFrom.z) * k - have.z);
        if ((object)group != null)
            group.alpha = 1f - 0.7f * k;
        if (t >= 1f)
        {
            bool into = folding;
            FoldReset();
            if (into)
                Show(false);
        }
    }

    static void FoldReset()
    {
        if (foldAt < 0f)
            return;
        foldAt = -1f;
        if ((object)root != null)
        {
            root.localScale = new Vector3(1f, 1f, 1f);
            root.anchoredPosition = foldPlace;
        }
        if ((object)group != null)
            group.alpha = 1f;
    }

    // ------------------------------------------------------------ LiveCheck
    // (2026-12-15) open, closed into its menu icon (kept in CLOSED_FILE), or hidden until the next login (its close button with no icon)
    static string State() => closedAt == HudKit.Logins ? "hidden until the next login (no menu icon)"
        : closed ? (iconMissing ? "closed, but shown: no menu icon" : "closed (in its menu icon)") : "open";

    internal static string Report()
    {
        if (root == null)
            return $"setting {(on ? "on" : "off")}, not built, {State()}, {IconReport()}";
        var b = new System.Text.StringBuilder();
        b.Append($"setting {(on ? "on" : "off")}, shown {shown}{(closed || closedAt == HudKit.Logins ? " (" + State() + ")" : "")}{(foldAt >= 0f ? (folding ? ", folding into its icon" : ", unfolding") : "")}, at {root.anchoredPosition}, target '{curName}' ({(curNpc ? "alien" : curBuild != null ? "station" : curUnit != null ? "ship" : "none")})");
        b.Append(titleText != null ? $", title '{titleText.text}'" : "");
        b.Append(emptyText != null && emptyText.gameObject.activeSelf ? $", empty text '{emptyText.text}'" : "");
        for (int i = 0; i < 3; i++)
            if (bars[i] != null)
                b.Append($", bar{i} {(bars[i].Go.activeInHierarchy ? "'" + bars[i].Label.text + "' fill " + bars[i].Fill.sizeDelta.x.ToString("0.#") + " of " + (BAR_W - 2) : "hidden")}");
        b.Append(frames != null ? $", portrait frames {frames.Key} x{frames.Sprites.Length} at {frame}" : icon != null ? ", portrait icon " + icon.name : ", no portrait");
        b.Append($"{(portraitDue ? " (a load still refused)" : "")}, retried {portraitTries}x, frame sets {frameSets.Count} (map epoch {seenEpoch})");
        b.Append(", " + RewardsReport());                       // (2026-12-19)
        b.Append(", " + IconReport());
        return b.ToString();
    }

    // (2026-12-14) its menu icon: shown or hidden, where, the look (open = lit), whose pictures; (2026-12-15) the closed file's text (the
    // plugin's own item, the left column's last: MenuColumn.Report)
    internal static string IconReport()
    {
        try
        {
            string file = ", closed file '" + (HudKit.ReadText(CLOSED_FILE) ?? "none") + "'";
            var go = IconObject(MainCenter());
            if (go == null)
                return (iconMissing ? "menu icon none (the client's menu was built without it)" : "menu icon none") + file;
            var rt = go.transform.TryCast<RectTransform>();
            var lit = go.transform.Find("icon");
            var parent = go.transform.parent;
            return $"menu icon {(go.activeInHierarchy ? "shown" : "hidden")} at {(rt != null ? rt.anchoredPosition.ToString() : "?")} in {(parent != null ? parent.name : "-")}, look {(lit != null && lit.gameObject.activeSelf ? "open (lit)" : "closed")}, pictures {(iconSet ? "ours" : "not yet")}{file}";
        }
        catch (Exception e)
        {
            return "menu icon ? " + e.Message;
        }
    }

    // its tooltip as the client makes it (FeatureItemVo.ToolTip -> LocalizationManager)
    internal static string IconTip()
    {
        try
        {
            var vo = FeatureMenuHelper.GetFeatureItemById(ITEM);
            return vo != null ? vo.ToolTip : "(no item)";
        }
        catch (Exception e)
        {
            return "? " + e.Message;
        }
    }

    // what the close button does (LiveCheck: without real input; since 2026-12-14 it folds the window into its menu icon, 2026-12-15: with
    // no icon in the menu it hides the window until the next login)
    internal static void TestClose()
    {
        if (close != null)
            close.onClick.Invoke();
    }

    internal static RectTransform Panel() => root != null && rootGo.activeInHierarchy ? root : null;

    // ------------------------------------------------------------ the pictures, drawn once
    // (freeze audit 2026-12-13) no Unity call inside a painter: colours filled by field (HudKit.Rgba / default) and taken before it, points
    // by HudKit.V2; the same float steps as before, so the same bytes
    static class Art
    {
        // every picture of the window (HudKit.PaintAhead runs this in its ahead mode: the painters go to the worker); (2026-12-15) the menu
        // icon's two too (MenuIcon asks for them when the client makes the item)
        internal static void All()
        {
            Chrome();
            Crosshair();
            Close(0);
            Close(1);
            Close(2);
            PortraitBox();
            BarBack();
            MenuIcon(false);
            MenuIcon(true);
        }

        // the window: title band (#16262F, lighter toward its slanted top right), body #0C1218 at 0.902 with faint scan lines, a 16-unit
        // chamfer bottom right, a 1-unit #287490 line round it and under the title band, a 4-unit soft black shadow outside
        internal static Sprite Chrome()
        {
            const int M = 4;                                     // shadow margin
            var outline = new[]
            {
                HudKit.V2(M + 0, M + 3), HudKit.V2(M + 3, M + 0), HudKit.V2(M + W - 36, M + 0), HudKit.V2(M + W - 27, M + 9),
                HudKit.V2(M + W, M + 9), HudKit.V2(M + W, M + H - 16), HudKit.V2(M + W - 16, M + H), HudKit.V2(M + 3, M + H),
                HudKit.V2(M + 0, M + H - 3),
            };
            var band = HudKit.C(0x16262F);
            var bandHi = HudKit.C(0x2A4B5A);
            var body = HudKit.C(0x0C1218, 230);
            var line = HudKit.C(0x287490);
            var scan = HudKit.C(0x1A2833, 235);                  // the scan lines (was made again for every texel of them)
            const int S = 2;
            const float PX = 1f / S;
            return HudKit.Make("target_chrome", (int)W + 2 * M, (int)H + 2 * M, S, (x, y) =>
            {
                float d = HudKit.Dist(outline, x, y);
                float inside = HudKit.FillCover(d, PX);
                var shadow = HudKit.Rgba(0, 0, 0, (byte)(Shadow(Math.Max(0f, d)) * (1f - inside)));
                if (inside <= 0f)
                    return shadow;
                float ly = y - M, lx = x - M;
                Color32 c;
                if (ly < CY)
                {
                    float t = Math.Clamp((lx - (W - 120)) / 120f, 0f, 1f);                     // lighter toward the top right
                    c = Lerp(band, bandHi, t * t * 0.85f);
                }
                else
                {
                    c = body;
                    if (((int)(ly * S) % 6) < 2)                                               // faint scan lines every 3 units
                        c = Lerp(c, scan, 0.5f);
                }
                if (Math.Abs(ly - CY) < 0.5f && lx > 0.5f && lx < W - 0.5f)                   // the line under the title band
                    c = HudKit.Over(c, line, 1f);
                c = HudKit.Over(c, line, HudKit.StrokeCover(d, 1f, PX));
                return HudKit.Over(shadow, c, inside);
            }, default);
        }

        // the measured shadow: alpha 128 / 78 / 39 / 14 in the four units outside the line, in between smoothly
        static readonly float[] SHADOW_AT = { 0f, 0.5f, 1.5f, 2.5f, 3.5f, 4.5f }, SHADOW_A = { 128f, 128f, 78f, 39f, 14f, 0f };

        static float Shadow(float d)
        {
            if (d >= SHADOW_AT[^1])
                return 0f;
            for (int i = 1; i < SHADOW_AT.Length; i++)
                if (d <= SHADOW_AT[i])
                    return SHADOW_A[i - 1] + (SHADOW_A[i] - SHADOW_A[i - 1]) * (d - SHADOW_AT[i - 1]) / (SHADOW_AT[i] - SHADOW_AT[i - 1]);
            return 0f;
        }

        static Color32 Lerp(Color32 a, Color32 b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return HudKit.Rgba((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t));
        }

        // the crosshair of the title: a light blue ring with four ticks out of it, a red dot in a dark ring
        internal static Sprite Crosshair()
        {
            const int S = 4;
            const float PX = 1f / S, R = 11f;
            var blue = HudKit.C(0x3FA9DC);
            var tick = HudKit.C(0x8EDCFF);
            var red = HudKit.C(0xE0413A);
            var hot = HudKit.C(0xFF9A88);
            var dark = HudKit.C(0x0B1E2A);
            var halo = HudKit.C(0x40C8FF);                       // (was made again for every texel)
            return HudKit.Make("target_crosshair", 22, 22, S, (x, y) =>
            {
                float dx = x - R, dy = y - R, r = (float)Math.Sqrt(dx * dx + dy * dy);
                var c = default(Color32);                         // (0, 0, 0, 0)
                float glow = Math.Clamp(1f - Math.Abs(r - 6.8f) / 3.2f, 0f, 1f);                   // a soft cyan halo round the ring
                c = HudKit.Over(c, halo, glow * 0.18f);
                c = HudKit.Over(c, dark, Math.Clamp(0.5f + (5.9f - r) / PX, 0f, 1f));               // the dark inside
                float ring = Math.Clamp(0.5f - (Math.Abs(r - 6.8f) - 0.9f) / PX, 0f, 1f);
                c = HudKit.Over(c, blue, ring);
                bool vertical = Math.Abs(dx) < 1.05f, horizontal = Math.Abs(dy) < 1.05f;
                float along = vertical ? Math.Abs(dy) : horizontal ? Math.Abs(dx) : 0f;
                if ((vertical || horizontal) && along > 7.6f && along < 10.8f)
                {
                    float edge = vertical ? Math.Abs(dx) : Math.Abs(dy);
                    c = HudKit.Over(c, tick, Math.Clamp(0.5f - (edge - 1.0f) / PX, 0f, 1f));
                }
                float dot = Math.Clamp(0.5f - (r - 3.6f) / PX, 0f, 1f);
                var dc = Lerp(hot, red, Math.Clamp((float)Math.Sqrt((dx + 1) * (dx + 1) + (dy + 1) * (dy + 1)) / 3.6f, 0f, 1f));
                c = HudKit.Over(c, dc, dot);
                return c;
            }, default);
        }

        // (2026-12-14) the top menu's crosshair, 38 x 38 units painted at 2x (76 x 76 like the client's pictograms, the picture in the
        // middle, the rest clear): a ring, four ticks out of it and a dot; normal (the item's 'open' child) all in the client's pictogram
        // blue #6B97A7 (measured on its icons), lit (the 'icon' child: hover, window open) white with the title crosshair's red dot
        internal static Sprite MenuIcon(bool lit)
        {
            const int S = 2;
            const float PX = 1f / S, C = 19f, RING = 6.0f, HALF = 1.0f, TICK0 = 8.2f, TICK1 = 11.2f, DOT = 2.4f;   // about 22 units across, as theirs
            var line = lit ? HudKit.C(0xFFFFFF) : HudKit.C(0x6B97A7);
            var red = lit ? HudKit.C(0xE0413A) : HudKit.C(0x6B97A7);
            var hot = lit ? HudKit.C(0xFF9A88) : HudKit.C(0x6B97A7);
            return HudKit.Make(lit ? "target_menu_lit" : "target_menu", 38, 38, S, (x, y) =>
            {
                float dx = x - C, dy = y - C, r = (float)Math.Sqrt(dx * dx + dy * dy);
                var c = default(Color32);                         // (0, 0, 0, 0)
                c = HudKit.Over(c, line, Math.Clamp(0.5f - (Math.Abs(r - RING) - HALF) / PX, 0f, 1f));
                float ax = Math.Abs(dx), ay = Math.Abs(dy);
                float along = ax < ay ? ay : ax, edge = ax < ay ? ax : ay;   // the nearer axis: a tick along it
                float tick = Math.Clamp(0.5f - (edge - HALF) / PX, 0f, 1f) * Math.Clamp(0.5f + (along - TICK0) / PX, 0f, 1f)
                             * Math.Clamp(0.5f + (TICK1 - along) / PX, 0f, 1f);
                c = HudKit.Over(c, line, tick);
                float d = Math.Clamp(0.5f - (r - DOT) / PX, 0f, 1f);
                var dc = Lerp(hot, red, Math.Clamp((float)Math.Sqrt((dx + 0.8f) * (dx + 0.8f) + (dy + 0.8f) * (dy + 0.8f)) / DOT, 0f, 1f));
                return HudKit.Over(c, dc, d);
            }, default);
        }

        // the close button, 21 x 13: a slanted left edge continuing the title band's, a dark plate, a light × on the right; 0 normal,
        // 1 hover, 2 pressed
        internal static Sprite Close(int state)
        {
            var poly = new[] { HudKit.V2(0, 0), HudKit.V2(21, 0), HudKit.V2(21, 13), HudKit.V2(7, 13) };
            var plate = state == 1 ? HudKit.C(0x1D3B4C) : state == 2 ? HudKit.C(0x08121A) : HudKit.C(0x0E1C25);
            var wedge = state == 1 ? HudKit.C(0x2F6A86) : HudKit.C(0x1F4A60);
            var line = state == 1 ? HudKit.C(0x47A6CF) : HudKit.C(0x287490);
            var x = state == 2 ? HudKit.C(0xA9B6BE) : state == 1 ? HudKit.C(0xFFFFFF) : HudKit.C(0xD7DEE2);
            const int S = 4;
            const float PX = 1f / S;
            return HudKit.Make("target_close" + state, 21, 13, S, (px, py) =>
            {
                float d = HudKit.Dist(poly, px, py);
                float fill = HudKit.FillCover(d, PX);
                if (fill <= 0f)
                    return default;                               // (0, 0, 0, 0)
                var c = px < 9.5f ? Lerp(wedge, plate, (px - 2f) / 7.5f) : plate;
                // the ×: two 1.6-unit strokes in the 7 x 7 square centred at (14.5, 6.5)
                float cx = px - 14.5f, cy = py - 6.5f;
                if (Math.Abs(cx) < 3.6f && Math.Abs(cy) < 3.6f)
                {
                    float a = Math.Abs(cx - cy) / 1.4142f, b = Math.Abs(cx + cy) / 1.4142f;
                    float k = Math.Max(Math.Clamp(0.5f - (a - 0.8f) / PX, 0f, 1f), Math.Clamp(0.5f - (b - 0.8f) / PX, 0f, 1f));
                    c = HudKit.Over(c, x, k);
                }
                c = HudKit.Over(c, line, HudKit.StrokeCover(d, 1f, PX));
                c.a = (byte)(c.a * fill);
                return c;
            }, default);
        }

        // the portrait box: #02060A at 0.9 inside a 1-unit #2C4556 border (9-sliced)
        internal static Sprite PortraitBox()
        {
            var fill = HudKit.C(0x02060A, 230);
            var line = HudKit.C(0x2C4556);
            return HudKit.Make("target_portrait_box", 8, 8, 2, (x, y) =>
                x < 1 || y < 1 || x > 7 || y > 7 ? line : fill, new Vector4(2, 2, 2, 2));
        }

        // a bar's back: #05090D inside a 1-unit #3D5566 line (9-sliced)
        internal static Sprite BarBack()
        {
            var fill = HudKit.C(0x05090D);
            var line = HudKit.C(0x3D5566);
            return HudKit.Make("target_bar_back", 8, 8, 2, (x, y) =>
                x < 1 || y < 1 || x > 7 || y > 7 ? line : fill, new Vector4(2, 2, 2, 2));
        }
    }
}
