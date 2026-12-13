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
//   * The close button hides it until the next login (HudKit counts the client's own LoginRequests, not the map changes); the panel setting
//     "target_window" (Interface) removes it or brings it back within a second, also after the close button. Its own place (drag the title
//     bar): BepInEx/openorbit/target_window.txt; at first on the right below the ship window.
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
// The server's target line on I (TargetInfoKey.cs, world.target_info_tick) stays as it is.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
    static int closedAt = -1;                        // the login count the close button was pressed at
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
    }

    static void Changed() => dirty = true;

    // ------------------------------------------------------------ the frame
    void Update()
    {
        try
        {
            float now = HudKit.Now();                               // (Time.unscaledTime: an il2cpp call and a boxed float every frame)
            if (now >= nextSetting)
            {
                nextSetting = now + 0.25f;                          // PanelSettings reads the file again once a second
                bool want = PanelSettings.Flag(SETTING, true);
                if (want != on)
                {
                    on = want;
                    Log?.LogInfo("target window: " + (on ? "on" : "off") + " (panel setting)");
                    if (!on)
                        Remove();
                    else
                    {
                        closedAt = -1;                              // switched on again: back at once, also after its close button
                        nextBuild = 0f;
                        dirty = true;
                    }
                }
            }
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
                Drag();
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
        if (closedAt == HudKit.Logins || !HudKit.HeroInSpace())
        {
            if (wasDirty)
                retake = true;                                  // selected while hidden: taken anew when it shows again
            Show(false);
            return;
        }
        if (root == null)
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
        close.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)(() =>
        {
            closedAt = HudKit.Logins;
            Show(false);
            Log?.LogInfo("target window: closed until the next login");
        }));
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
            return;
        Set(bars[0], hp, hpMax, true);
        Set(bars[1], sh, shMax, true);
        Set(bars[2], nano, nanoMax, nanoMax > 0);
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

    // ------------------------------------------------------------ LiveCheck
    internal static string Report()
    {
        if (root == null)
            return $"setting {(on ? "on" : "off")}, not built, closed at login {closedAt} (now {HudKit.Logins})";
        var b = new System.Text.StringBuilder();
        b.Append($"setting {(on ? "on" : "off")}, shown {shown}{(closedAt == HudKit.Logins ? $" (closed at login {closedAt})" : "")}, at {root.anchoredPosition}, target '{curName}' ({(curNpc ? "alien" : curBuild != null ? "station" : curUnit != null ? "ship" : "none")})");
        b.Append(titleText != null ? $", title '{titleText.text}'" : "");
        b.Append(emptyText != null && emptyText.gameObject.activeSelf ? $", empty text '{emptyText.text}'" : "");
        for (int i = 0; i < 3; i++)
            if (bars[i] != null)
                b.Append($", bar{i} {(bars[i].Go.activeInHierarchy ? "'" + bars[i].Label.text + "' fill " + bars[i].Fill.sizeDelta.x.ToString("0.#") + " of " + (BAR_W - 2) : "hidden")}");
        b.Append(frames != null ? $", portrait frames {frames.Key} x{frames.Sprites.Length} at {frame}" : icon != null ? ", portrait icon " + icon.name : ", no portrait");
        b.Append($"{(portraitDue ? " (a load still refused)" : "")}, retried {portraitTries}x, frame sets {frameSets.Count} (map epoch {seenEpoch})");
        return b.ToString();
    }

    // what the close button does (LiveCheck: without real input; the panel setting off and on brings it back)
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
        // every picture of the window (HudKit.PaintAhead runs this in its ahead mode: the painters go to the worker)
        internal static void All()
        {
            Chrome();
            Crosshair();
            Close(0);
            Close(1);
            Close(2);
            PortraitBox();
            BarBack();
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
