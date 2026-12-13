// Building blocks of the HUD windows (user request 2026-12-12: "найди на моем пк клиент и извлечь из него таргет и лог
// и бэкграунд бои и бэкграунд корабли и добавь комне в space world с возможностью отключение"): the Target window (TargetWindow.cs) and
// the Log tab with its gains strip (LogWindow.cs). Nothing of the reference client is used: its window chrome, tab and drawer were measured (sizes, colours,
// timings) and are drawn here in code, as ClanArt.cs and SmartBombWave.cs draw theirs; icons, fonts and ship pictures are the DarkOrbit
// client's own.
//   * Mount: a root under the client's WindowRoot (the canvas its windows sit under, drawn by the UI camera) with a canvas of its own at
//     sorting order 2050, below the client's windows (2100), so an open window covers it (as BuffPanel); a destroyed root (the client
//     rebuilt WindowRoot, logout) compares == null and the window mounts again.
//   * Shapes: polygons (chamfered panels, the tab's lip, the drawer) rasterised once into white textures with antialiased edges, a fill and
//     an outline sprite each, tinted by the Image (so a colour can change without a new texture); 9-sliced where the panel changes size.
//   * Texts through UiText.Pick (a client font with every Russian letter; FontFallback.cs adds the look-alike font), two shared materials
//     (outlined bar labels, the strip's soft black underlay). A one-line text's box is at least one line of its font high (fix 2026-12-13:
//     TMP's Truncate drops a line taller than its box whole; the Target window's title and name and the Log tab's title were not drawn).
//   * The place of a window: BepInEx/openorbit/<name>.txt ("x y"), not PlayerPrefs (those are the real game's too).
//   * Login count (the client's own LoginRequest, NetConnectionHelper.SendLoginRequest): the Target window's close button holds until the
//     next login; the Log's welcome line. (Fix 2026-12-13: LoginResponseHandler.Handle counted every map change too, the server sends a
//     LoginResponse in each map change's bundle, game.py login_batch('entry', first=False).)
//   * A clock of its own (Now: Stopwatch): Time.unscaledTime costs an il2cpp_runtime_invoke and a boxed float on every read.
//   * Numbers grouped with dots, 999.999.999 (CostCells.Group, the user's style).
//   * The client's map build (crash review 2026-12-13): no Addressables load of ours while a map is built (LoadsAllowed: the map, login or
//     return to space MAP_QUIET s old and the client's own loads done, at most LOADS_WAIT s waited); a picture the client already holds
//     stays usable; a refused one is asked again later, never remembered as missing; the windows are built only on a settled map and drop
//     what they took from the last one when MapEpoch moves on.
//   * Freeze audit 2026-12-13: the first build of the windows (4 s after the first map) was one ~100 ms frame: every texel of the drawn
//     pictures went through il2cpp_runtime_invoke (new Color32, C, Over: Color32's constructor is a runtime invoke, its fields are plain
//     managed fields; ~489,000 calls). The painters now fill Color32 field by field (Rgba) and run on a worker thread ahead of the build
//     (PaintAhead: ~40 ms of managed work off the main thread); the build only hands each picture to Unity once, from the pinned managed
//     buffer (no copy into a 0.6 MB IL2CPP array, which could start the IL2CPP collector in that frame). The pictures are byte for byte the
//     same (checked offline against the old painters). Font() no longer scans every text under WindowRoot (UiText.Pick, which FontFallback
//     has already asked). SubCanvas: a nested canvas for what changes often inside a window.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class HudKit
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const int ORDER = 2050;                 // below the client's windows (WindowRoot 2100), as BuffPanel
    internal static int Logins;                      // the client's LoginRequests this session (0 before the first one)
    internal static bool LoginHooked;                // the logins are counted (else: one welcome line a game start)
    static bool applied;
    static int said;

    // ------------------------------------------------------------ the clock
    static readonly long T0 = System.Diagnostics.Stopwatch.GetTimestamp();

    // seconds since the plugin started, from the managed clock (Time.unscaledTime: an il2cpp_runtime_invoke and a boxed float per read)
    internal static float Now() => (float)((System.Diagnostics.Stopwatch.GetTimestamp() - T0) / (double)System.Diagnostics.Stopwatch.Frequency);

    // ------------------------------------------------------------ login count
    // counted where the client logs in: NetConnectionHelper.SendLoginRequest (called from HandleVersionResponse when it connects); the
    // server's LoginResponse is no login sign, it also comes in the bundle of every map change
    internal static void Apply(Harmony h)
    {
        if (applied)
            return;
        applied = true;
        var m = AccessTools.Method(typeof(NetConnectionHelper), nameof(NetConnectionHelper.SendLoginRequest));
        if (m != null)
        {
            h.Patch(m, postfix: new HarmonyMethod(typeof(HudKit), nameof(LoggedIn)));
            LoginHooked = true;
        }
        else
            Log?.LogWarning("hud kit: NetConnectionHelper.SendLoginRequest not found (one welcome line a game start; a closed Target window "
                            + "stays closed until the game restarts)");
    }

    static void LoggedIn()
    {
        Logins++;
    }

    // ------------------------------------------------------------ the hero in space
    // the hero's ship exists on a map (not the login screen, not a loading screen); looked at no more than 8 times a second, the answer
    // shared by both windows
    static bool heroInSpace;
    static float heroAt = -10f;

    internal static bool HeroInSpace()
    {
        float now = Now();
        if (now - heroAt < 0.125f && now >= heroAt)
            return heroInSpace;
        heroAt = now;
        bool was = heroInSpace;
        try
        {
            var zone = Game.ZoneScene;
            var u = zone != null ? UnitHelper.GetMyUnitFromZoneScene(zone) : null;
            var go = u != null ? u.GameObject : null;
            heroInSpace = go != null && go.activeInHierarchy;
        }
        catch (Exception)
        {
            heroInSpace = false;
        }
        if (heroInSpace && !was)
            spaceEpoch++;                            // (2026-12-13) back in space after a loading screen or a respawn: quiet seconds again (MapAge)
        return heroInSpace;
    }

    // ------------------------------------------------------------ mounting
    static Transform windowRoot;
    static float nextFind;

    internal static Transform WindowRoot()
    {
        if (windowRoot != null)
            return windowRoot;
        float now = Now();
        if (now < nextFind)
            return null;
        nextFind = now + 1f;
        try
        {
            var go = GameObject.Find("WindowRoot");
            if (go != null)
                return windowRoot = go.transform;
            var zone = Game.ZoneScene;
            var ui = zone != null ? zone.GetComponent<UIComponent>() : null;
            if (ui != null && ui.AllWindowsDic != null)
                foreach (var kv in ui.AllWindowsDic)
                {
                    var t = kv.Value != null && kv.Value.IsOpen ? kv.Value.UITransform : null;
                    if (t != null && t.parent != null && t.parent.name == "WindowRoot")
                        return windowRoot = t.parent;
                }
        }
        catch (Exception e)
        {
            if (said++ < 4)
                Log?.LogWarning("hud kit: WindowRoot: " + e.Message);
        }
        return null;
    }

    // a root of its own under WindowRoot: anchor and pivot as given, its own canvas at ORDER with a raycaster
    internal static RectTransform Mount(string name, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos)
    {
        var parent = WindowRoot();
        if (parent == null)
            return null;
        Font();
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var cv = go.AddComponent<Canvas>();
        cv.overrideSorting = true;
        cv.sortingOrder = ORDER;
        go.AddComponent<GraphicRaycaster>();
        return rt;
    }

    // (freeze audit 2026-12-13) a nested canvas on `go` inside a window (not sorted apart: it draws in its place in the hierarchy, clipped
    // by the RectMask2D above it as before): what changes often inside it (the Log's history rows, the Target window's turning portrait)
    // rebuilds only its own batch, not the whole window's; the shader channels of the canvas above (the TMP texts draw as they did there)
    internal static Canvas SubCanvas(GameObject go)
    {
        try
        {
            var up = go.transform.parent;
            var above = up != null ? up.GetComponentInParent<Canvas>() : null;
            var cv = go.AddComponent<Canvas>();
            if (above != null)
                cv.additionalShaderChannels = above.additionalShaderChannels;
            return cv;
        }
        catch (Exception e)
        {
            if (said++ < 6)
                Log?.LogWarning("hud kit: nested canvas: " + e.Message);
            return null;
        }
    }

    // the camera that draws the root (WindowRoot is a screen space camera canvas); null for an overlay canvas
    internal static Camera Cam(RectTransform root)
    {
        var cv = root != null ? root.GetComponentInParent<Canvas>() : null;
        cv = cv != null ? cv.rootCanvas : null;
        return cv == null || cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
    }

    // the mouse in the parent's space (for dragging a root)
    internal static bool Local(RectTransform parent, Camera cam, out Vector2 p)
    {
        p = default;
        return parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, cam, out p);
    }

    internal static bool Over(RectTransform rt, Camera cam) => rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, cam);

    // the root is what the mouse is over, not a client window drawn above it (a click there belongs to the window); allocates: call on a press
    internal static bool OnTop(Transform root)
    {
        try
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
                return true;
            var data = new UnityEngine.EventSystems.PointerEventData(es);
            data.position = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, hits);
            if (hits.Count == 0)
                return true;
            var top = hits[0].gameObject;
            return top != null && top.transform.IsChildOf(root);
        }
        catch (Exception)
        {
            return true;
        }
    }

    // ------------------------------------------------------------ places
    static string PlaceFile(string name) => Path.Combine(Paths.BepInExRootPath, "openorbit", name + ".txt");

    internal static bool LoadPlace(string name, out Vector2 p)
    {
        p = default;
        try
        {
            string f = PlaceFile(name);
            if (!File.Exists(f))
                return false;
            var s = File.ReadAllText(f).Trim().Split(' ');
            if (s.Length < 2 || !float.TryParse(s[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                || !float.TryParse(s[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) || float.IsNaN(x) || float.IsNaN(y))
                return false;
            p = new Vector2(x, y);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static void SavePlace(string name, Vector2 p)
    {
        try
        {
            string f = PlaceFile(name);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, p.x.ToString("0.#", CultureInfo.InvariantCulture) + " " + p.y.ToString("0.#", CultureInfo.InvariantCulture));
        }
        catch (Exception e)
        {
            if (said++ < 6)
                Log?.LogWarning("hud kit: place not saved: " + e.Message);
        }
    }

    // a saved place that left the screen (another resolution): the window comes back so that at least 40 units of it show
    internal static Vector2 Clamp(RectTransform root, Vector2 p)
    {
        var up = root != null ? root.parent : null;
        var parent = up != null ? up.TryCast<RectTransform>() : null;
        if (parent == null)
            return p;
        var pr = parent.rect;
        var size = root.sizeDelta;
        // the root's rectangle in the parent's space for this anchored position
        Vector2 anchorAt = new(Mathf.Lerp(pr.xMin, pr.xMax, root.anchorMin.x), Mathf.Lerp(pr.yMin, pr.yMax, root.anchorMin.y));
        float left = anchorAt.x + p.x - root.pivot.x * size.x, top = anchorAt.y + p.y + (1 - root.pivot.y) * size.y;
        float dx = 0, dy = 0;
        if (left + size.x < pr.xMin + 40)
            dx = pr.xMin + 40 - (left + size.x);
        else if (left > pr.xMax - 40)
            dx = pr.xMax - 40 - left;
        if (top > pr.yMax)
            dy = pr.yMax - top;
        else if (top < pr.yMin + 20)
            dy = pr.yMin + 20 - top;
        return new Vector2(p.x + dx, p.y + dy);
    }

    // ------------------------------------------------------------ texts
    static TMP_FontAsset font;
    static Material labelMat, glowMat;

    // (freeze audit 2026-12-13) straight from UiText.Pick: FontFallback asks it within the game's first seconds (UiText.Pick(null)) and the
    // pick is kept for everyone, so the old scan of every text under WindowRoot (GetComponentsInChildren, up to tens of ms in the frame of
    // the first build) only named a first candidate that was no longer looked at; when no font has every Russian letter (null) TMP's default
    // is kept, once, as the first text's font was before (not a new scan on every text)
    internal static TMP_FontAsset Font()
    {
        if (font != null)
            return font;
        TMP_FontAsset f = null;
        try { f = UiText.Pick(null, Log); }                // one with every Russian letter (UiText.cs)
        catch (Exception) { }
        if (f == null)
            f = TMP_Settings.defaultFontAsset;
        font = f;
        return font;
    }

    // the bar labels' look: a thin black outline and a little dilate (the measured TargetBarLabel)
    internal static Material LabelMaterial()
    {
        if (labelMat != null)
            return labelMat;
        labelMat = FontMaterial("openorbit_hud_label", m =>
        {
            m.EnableKeyword("OUTLINE_ON");
            Set(m, "_OutlineWidth", 0.3f);
            SetC(m, "_OutlineColor", Color.black);
            Set(m, "_FaceDilate", 0.3f);
        });
        return labelMat;
    }

    // the strip's amounts: a soft black underlay (the measured log glow: dilate 0.35, softness 0.6)
    internal static Material GlowMaterial()
    {
        if (glowMat != null)
            return glowMat;
        glowMat = FontMaterial("openorbit_hud_glow", m =>
        {
            m.EnableKeyword("UNDERLAY_ON");
            SetC(m, "_UnderlayColor", new Color(0, 0, 0, 0.9f));
            Set(m, "_UnderlayOffsetX", 0f);
            Set(m, "_UnderlayOffsetY", 0f);
            Set(m, "_UnderlayDilate", 0.35f);
            Set(m, "_UnderlaySoftness", 0.6f);
        });
        return glowMat;
    }

    static Material FontMaterial(string name, Action<Material> setup)
    {
        try
        {
            var f = Font();
            var src = f != null ? f.material : null;
            if (src == null)
                return null;
            var m = new Material(src) { name = name };
            setup(m);
            try { ShaderUtilities.UpdateShaderRatios(m); } catch (Exception) { }
            m.hideFlags = HideFlags.HideAndDontSave;
            hold.Add(m);
            return m;
        }
        catch (Exception e)
        {
            Log?.LogWarning("hud kit: text material " + name + ": " + e.Message);
            return null;
        }
    }

    static void Set(Material m, string prop, float v)
    {
        if (m.HasProperty(prop))
            m.SetFloat(prop, v);
    }

    static void SetC(Material m, string prop, Color c)
    {
        if (m.HasProperty(prop))
            m.SetColor(prop, c);
    }

    // ------------------------------------------------------------ objects (top-left anchored, y grows downwards)
    internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(Math.Max(0, w), Math.Max(0, h));
        return rt;
    }

    internal static Image Img(Transform parent, string name, float x, float y, float w, float h, Sprite s, Color c, bool ray = false)
    {
        var rt = Box(parent, name, x, y, w, h);
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = s ?? White();
        i.type = s != null && s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
        i.color = c;
        i.raycastTarget = ray;
        return i;
    }

    internal static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, Color c,
                                         TextAlignmentOptions align, bool bold, bool wrap = false, bool rich = false)
    {
        var f = Font();
        if (!wrap)
        {
            // one line must fit the box's height: TMP's Truncate (and Ellipsis) drop a first line taller than the box whole, nothing is drawn
            // (live 2026-12-12: 14 in 18 units, 13 in 17, 11 in 14 with ARIALUNI SDF, whose line is 1.34 x the size). A box too low grows:
            // a top-aligned text keeps its top, a bottom one its bottom, the others their middle (the text stays where it was meant)
            float need = LineHeight(f, size) + 0.5f;
            if (h < need)
            {
                int v = (int)align & 0xFF00;
                if (v == 0x400 || v == 0x800)                       // Bottom, Baseline
                    y -= need - h;
                else if (v != 0x100)                                // not Top: Middle, Midline, Capline
                    y -= (need - h) / 2f;
                h = need;
            }
        }
        var rt = Box(parent, name, x, y, w, h);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (f != null)
            t.font = f;
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.enableWordWrapping = wrap;
        t.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
        t.richText = rich;
        t.raycastTarget = false;
        t.extraPadding = true;
        if (bold)
            t.fontStyle = FontStyles.Bold;
        t.text = "";
        return t;
    }

    // the height of one line of `size` in font f as TMP measures it against the box (its ascent line to its descent line); kept per font
    static IntPtr lineFont;
    static float lineRatio;

    internal static float LineHeight(TMP_FontAsset f, float size)
    {
        if (f == null)
            return size * 1.4f;
        if (f.Pointer != lineFont)
        {
            float r = 1.4f;
            try
            {
                var fi = f.faceInfo;
                float pt = fi.pointSize, sc = fi.scale;
                float span = fi.ascentLine - fi.descentLine;
                if (pt > 0f && span > 0f)
                    r = span / pt * (sc > 0f ? sc : 1f);
            }
            catch (Exception)
            {
            }
            lineFont = f.Pointer;
            lineRatio = Math.Clamp(r, 0.8f, 2.5f);
        }
        return size * lineRatio;
    }

    // a text's width for a string (layout only: not every frame)
    internal static float Width(TMP_Text t, string s)
    {
        if (t == null || string.IsNullOrEmpty(s))
            return 0f;
        try { return t.GetPreferredValues(s, 4000f, 100f).x; }
        catch (Exception) { return s.Length * t.fontSize * 0.55f; }
    }

    internal static float Height(TMP_Text t, string s, float width)
    {
        if (t == null || string.IsNullOrEmpty(s))
            return 0f;
        try { return t.GetPreferredValues(s, width, 4000f).y; }
        catch (Exception) { return t.fontSize * 1.3f; }
    }

    // ------------------------------------------------------------ numbers
    internal static string Num(long n) => CostCells.Group(n);           // 1979250 -> 1.979.250 (the user's grouping)

    // a small cache of the last numbers turned into text (bars and chips change a few numbers often): no new string for a repeated one
    static readonly Dictionary<long, string> numbers = new();

    internal static string NumCached(long n)
    {
        if (numbers.TryGetValue(n, out var s))
            return s;
        if (numbers.Count > 512)
            numbers.Clear();
        return numbers[n] = Num(n);
    }

    // ------------------------------------------------------------ client icons (the "Items" atlas: credits_30x30, prometium_30x30 ...)
    static readonly Dictionary<string, Sprite> icons = new(StringComparer.Ordinal);
    static readonly HashSet<string> missing = new(StringComparer.Ordinal);

    // a picture of the client's atlas, kept; a name the atlas lacks is asked once; a sprite destroyed with its atlas is never handed out
    // again, it is loaded anew; (2026-12-13) no atlas load while a map is built: null then, and asked again on a later call
    internal static Sprite Icon(string name, string atlas = "Items")
    {
        if (string.IsNullOrEmpty(name))
            return null;
        string key = atlas + "/" + name;
        if (icons.TryGetValue(key, out var s))
        {
            if (s != null)                                   // (Unity's check: a sprite released with its atlas compares == null)
                return s;
            icons.Remove(key);
        }
        if (missing.Contains(key))
            return null;
        if (!MayLoadIcons(atlas))
            return null;                                     // refused for now: not remembered as missing
        try { s = IconHelper.LoadIconSprite(atlas, name); }
        catch (Exception) { s = null; }
        if (s != null)
            icons[key] = s;
        else
            missing.Add(key);
        return s;
    }

    // the atlas lacks this picture (it was asked; a refused load is not missing)
    internal static bool IconMissing(string name, string atlas = "Items") => !string.IsNullOrEmpty(name) && missing.Contains(atlas + "/" + name);

    // the first of `names` the atlas has; a later name only once the earlier ones are known to be missing (null and `waiting` while one is
    // still to be asked: a load refused while a map is built, the same names are tried again on a later call)
    internal static Sprite FirstIcon(string[] names, out bool waiting, string atlas = "Items")
    {
        waiting = false;
        if (names == null)
            return null;
        foreach (var n in names)
        {
            if (string.IsNullOrEmpty(n))
                continue;
            var s = Icon(n, atlas);
            if (s != null)
                return s;
            if (!IconMissing(n, atlas))
            {
                waiting = true;
                return null;
            }
        }
        return null;
    }

    // ------------------------------------------------------------ the client's map build (crash review 2026-12-13)
    // The client crashed in a map change (Dictionary FindEntry reading the class of a freed key; the same signature crashed it on 2026-11-14,
    // before these windows existed: most likely a use-after-free of the client's own). Our code stays out of a map's build: an Addressables
    // load of ours (IconHelper.LoadIconSprite / LoadSequenceFrameIconSprite / GetSequenceFrameSpriteCount end in Addressables.LoadAssetAsync(..)
    // .WaitForCompletion(), which also runs ResourceManager.Update and the completion callbacks of the client's own pending loads inside our
    // Update) waits the first MAP_QUIET s of a map (MapLooks.CurrentMap), of a login and of the hero's return to space (a loading screen, a
    // respawn), and then while the client's own asynchronous loads run (ResourcesComponent.ProcessingAddressablesAsyncLoaderCount > 0;
    // looked at for at most LOADS_WAIT s). What the client already holds (an IconHelper.SpriteAtlasDic / ResourcesComponent.ResDic entry:
    // nothing is loaded, only read) stays usable. The windows call MapAge every frame (a change is seen when it happens), build only on a
    // settled map (Settled) and drop what they took from the last map when MapEpoch moves on.
    internal const float MAP_QUIET = 4f, LOADS_WAIT = 20f;
    internal static int MapEpoch;                    // the changes MapAge has seen
    static int quietMap = int.MinValue, quietLogins = int.MinValue, quietSpace = -1, spaceEpoch, refused;
    static float quietFrom;

    // seconds since the map, the login or the hero's return to space changed (only managed numbers: cheap every frame)
    internal static float MapAge()
    {
        float now = Now();
        int map = MapLooks.CurrentMap;
        if (map != quietMap || Logins != quietLogins || spaceEpoch != quietSpace)
        {
            quietMap = map;
            quietLogins = Logins;
            quietSpace = spaceEpoch;
            quietFrom = now;
            MapEpoch++;
        }
        return now - quietFrom;
    }

    // the map is past its first quiet seconds (a window may be built: our objects, fonts and textures, no Addressables load)
    internal static bool Settled() => MapAge() >= MAP_QUIET;

    internal static ResourcesComponent Resources()
    {
        try
        {
            var scene = Game.Scene;
            return scene != null ? scene.GetComponent<ResourcesComponent>() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // the client's own asynchronous loads in flight (ResourcesComponentSystem.IsProcessRunning reads the same counter)
    internal static bool ClientLoading()
    {
        try
        {
            var r = Resources();
            return r != null && r.ProcessingAddressablesAsyncLoaderCount > 0;
        }
        catch (Exception)
        {
            return true;
        }
    }

    // a new Addressables load may start now: the quiet seconds are over and the client's own loads are done (or LOADS_WAIT s have passed:
    // a counter that never comes back to 0 does not stop the windows for good); the il2cpp read only between the two
    internal static bool LoadsAllowed()
    {
        float age = MapAge();
        return age >= MAP_QUIET && (age >= LOADS_WAIT || !ClientLoading());
    }

    // a sequence-frame atlas (a ship's or an alien's 2D directions) the client holds: IconHelper.LoadSequenceFrameIconSprite only reads it
    // (ResourcesComponentSystem.LoadSequenceFrameSpriteAtlas looks for key.Trim() + "_" + EnumResourceType.DicedSpriteAtlas in ResDic)
    internal static bool HoldsAtlas(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;
        try
        {
            var r = Resources();
            var d = r != null ? r.ResDic : null;
            return d != null && d.ContainsKey(key.Trim() + "_DicedSpriteAtlas");
        }
        catch (Exception)
        {
            return false;
        }
    }

    // an icon atlas (Items, Misc ...) the client holds: IconHelper.LoadIconSprite only reads it
    internal static bool AtlasHeld(string atlas)
    {
        try
        {
            var d = IconHelper.SpriteAtlasDic;
            return d != null && d.ContainsKey(atlas);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // the loads the windows ask for: allowed, or only reading what the client holds; a refusal is counted (Report)
    internal static bool MayLoadIcons(string atlas)
    {
        if (LoadsAllowed() || AtlasHeld(atlas))
            return true;
        refused++;
        return false;
    }

    internal static bool MayLoadFrames(string key)
    {
        if (LoadsAllowed() || HoldsAtlas(key))
            return true;
        refused++;
        return false;
    }

    // ------------------------------------------------------------ shapes drawn in code
    static readonly List<UnityEngine.Object> hold = new();          // textures, sprites, materials: as long as the game
    static readonly Dictionary<string, Sprite> shapes = new(StringComparer.Ordinal);
    static Sprite white;

    internal static Sprite White()
    {
        if (white != null)
            return white;
        var w = Rgba(255, 255, 255, 255);
        white = Make("white", 4, 4, 1, (x, y) => w, default);
        return white;
    }

    // a Color32 filled field by field (2026-12-13): its constructor is an il2cpp_runtime_invoke (and a boxed result), its fields r, g, b, a
    // are plain managed fields (offsets 0..3); the painters run this for every texel
    internal static Color32 Rgba(byte r, byte g, byte b, byte a)
    {
        var c = default(Color32);
        c.r = r;
        c.g = g;
        c.b = b;
        c.a = a;
        return c;
    }

    internal static Color32 C(uint rgb, byte a = 255) => Rgba((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a);

    internal static Color Col(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    // a colour with another alpha, filled field by field (the Color constructor is an il2cpp_runtime_invoke here: for paths run every frame)
    internal static Color Alpha(Color c, float a)
    {
        var o = default(Color);
        o.r = c.r;
        o.g = c.g;
        o.b = c.b;
        o.a = a;
        return o;
    }

    // a Vector2 the same way
    internal static Vector2 V2(float x, float y)
    {
        var v = default(Vector2);
        v.x = x;
        v.y = y;
        return v;
    }

    // what painting cost (Report; 2026-12-13): the managed painting and the hand-over to Unity of every picture so far, the slowest one
    static double paintMs, uploadMs, slowMs;
    static string slowKey;

    // ------------------------------------------------------------ painting ahead (freeze audit 2026-12-13)
    // Even without Unity calls the painting is ~25-50 ms of managed work (the Target window's frame: 161,240 texels, each a distance to a
    // 9-sided outline), too much for one frame. A painter is pure managed code, so a worker thread paints the pictures ahead: PaintAhead runs
    // a window's picture functions on the main thread in "ahead" mode (Make then only queues their painters, the painters' colours and
    // outlines made here: Rgba, V2), and a background thread (below normal priority) paints the queue; Make takes the finished bytes and
    // only hands them to Unity. The worker touches nothing of Unity or IL2CPP (a painter reads only what it captured). A picture the worker
    // has not finished is painted by Make itself, as before (never waited for; the windows wait for it only while it runs: Painting).
    static readonly object aheadLock = new();
    static readonly Dictionary<string, byte[]> ahead = new(StringComparer.Ordinal);               // painted, not taken yet (aheadLock)
    static readonly List<(string key, int tw, int th, int scale, Func<float, float, Color32> paint)> aheadQueue = new();   // (aheadLock)
    static readonly HashSet<string> aheadMade = new(StringComparer.Ordinal);                      // made by Make: no longer wanted (aheadLock)
    static readonly HashSet<string> aheadAsked = new(StringComparer.Ordinal);                     // queued once (main thread)
    static bool aheadMode, aheadBusy;                                                             // (aheadBusy: aheadLock)
    static int aheadPainted, aheadTaken;
    static double aheadMs;
    static float aheadFrom = -1f;
    static string aheadError;

    // the picture functions of a window run in "ahead" mode: their painters go to the worker (main thread; at the game's start)
    internal static void PaintAhead(Action pictures)
    {
        aheadMode = true;
        try
        {
            pictures();
        }
        catch (Exception e)
        {
            Log?.LogWarning("hud kit: pictures not painted ahead: " + e.Message);
        }
        finally
        {
            aheadMode = false;
        }
        lock (aheadLock)
        {
            if (aheadBusy || aheadQueue.Count == 0)
                return;
            aheadBusy = true;
        }
        aheadFrom = Now();
        try
        {
            new System.Threading.Thread(PaintQueue) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "openorbit hud pictures" }.Start();
        }
        catch (Exception e)
        {
            lock (aheadLock)
            {
                aheadBusy = false;                                    // (Make paints them itself)
                aheadQueue.Clear();
            }
            Log?.LogWarning("hud kit: no worker for the pictures: " + e.Message);
        }
    }

    // the worker: managed painting only, the bytes kept for Make
    static void PaintQueue()
    {
        while (true)
        {
            (string key, int tw, int th, int scale, Func<float, float, Color32> paint) job;
            lock (aheadLock)
            {
                if (aheadQueue.Count == 0)
                {
                    aheadBusy = false;
                    return;
                }
                job = aheadQueue[0];
                aheadQueue.RemoveAt(0);
            }
            try
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var raw = Paint(job.tw, job.th, job.scale, job.paint);
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                lock (aheadLock)
                {
                    if (!aheadMade.Contains(job.key))
                        ahead[job.key] = raw;
                    aheadPainted++;
                    aheadMs += ms;
                }
            }
            catch (Exception e)
            {
                lock (aheadLock)
                    aheadError ??= job.key + ": " + e.Message;                    // (no logging off the main thread: Report shows it)
            }
        }
    }

    // the worker is still painting (a window about to be built waits for it, at most 2 s after it started)
    internal static bool Painting()
    {
        bool busy;
        lock (aheadLock)
            busy = aheadBusy;
        return busy && Now() - aheadFrom < 2f;
    }

    // a texture of w x h units at `scale` texels per unit; paint(x, y) gets the texel's centre in units (x right, y down from the top-left).
    // (2026-12-13) The painter must make no Unity call (Rgba, constants outside it: see the header): it may run on the worker (PaintAhead).
    // The texels go to Unity once, from the pinned managed buffer (LoadRawTextureData(IntPtr, size) copies them at once), not through a
    // 0.6 MB IL2CPP array. In ahead mode the painter is only queued (null).
    internal static Sprite Make(string key, int w, int h, int scale, Func<float, float, Color32> paint, Vector4 borderUnits)
    {
        if (shapes.TryGetValue(key, out var s) && s != null)
            return s;
        int tw = w * scale, th = h * scale;
        if (aheadMode)
        {
            if (aheadAsked.Add(key))
                lock (aheadLock)
                    aheadQueue.Add((key, tw, th, scale, paint));
            return null;
        }
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        byte[] raw;
        lock (aheadLock)
        {
            aheadMade.Add(key);                                         // a later result of the worker is not kept
            if (ahead.Remove(key, out raw))
                aheadTaken++;
            for (int i = aheadQueue.Count - 1; i >= 0; i--)              // not started yet: painted here now
                if (aheadQueue[i].key == key)
                    aheadQueue.RemoveAt(i);
        }
        if (raw == null || raw.Length != tw * th * 4)
            raw = Paint(tw, th, scale, paint);
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.name = "openorbit_hud_" + key;
        var pin = GCHandle.Alloc(raw, GCHandleType.Pinned);
        try
        {
            tex.LoadRawTextureData(pin.AddrOfPinnedObject(), raw.Length);
        }
        finally
        {
            pin.Free();
        }
        tex.Apply(false, true);
        tex.hideFlags = HideFlags.HideAndDontSave;
        s = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 100f * scale, 0, SpriteMeshType.FullRect, borderUnits * scale);
        s.name = "openorbit_hud_" + key;
        s.hideFlags = HideFlags.HideAndDontSave;
        hold.Add(tex);
        hold.Add(s);
        shapes[key] = s;
        long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
        double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency, ms = (t2 - t0) * f;
        paintMs += (t1 - t0) * f;
        uploadMs += (t2 - t1) * f;
        if (ms > slowMs)
        {
            slowMs = ms;
            slowKey = key;
        }
        return s;
    }

    // the texels of a tw x th texel picture, RGBA, its bottom row first (a texture's first row is its bottom): managed code only, the
    // painter is the only call per texel
    internal static byte[] Paint(int tw, int th, int scale, Func<float, float, Color32> paint)
    {
        var raw = new byte[tw * th * 4];
        for (int ty = 0; ty < th; ty++)
        {
            float uy = (ty + 0.5f) / scale;
            int row = (th - 1 - ty) * tw * 4;                       // a texture's first row is its bottom
            for (int tx = 0; tx < tw; tx++)
            {
                var c = paint((tx + 0.5f) / scale, uy);
                int i = row + tx * 4;
                raw[i] = c.r;
                raw[i + 1] = c.g;
                raw[i + 2] = c.b;
                raw[i + 3] = c.a;
            }
        }
        return raw;
    }

    // signed distance (units) from p to a closed polygon: negative inside
    internal static float Dist(Vector2[] poly, float px, float py)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], b = poly[i];
            float ex = b.x - a.x, ey = b.y - a.y, wx = px - a.x, wy = py - a.y;
            float l2 = ex * ex + ey * ey;
            float t = l2 > 1e-6f ? Math.Clamp((wx * ex + wy * ey) / l2, 0f, 1f) : 0f;
            float dx = wx - ex * t, dy = wy - ey * t;
            float d = dx * dx + dy * dy;
            if (d < best)
                best = d;
            if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        float dist = (float)Math.Sqrt(best);
        return inside ? -dist : dist;
    }

    // coverage of a fill (inside the outline) and of a stroke of width sw just inside it, for a texel `px` units wide
    internal static float FillCover(float d, float px) => Math.Clamp(0.5f - d / px, 0f, 1f);

    internal static float StrokeCover(float d, float sw, float px)
    {
        float inner = Math.Clamp(0.5f - d / px, 0f, 1f);            // inside the outer edge
        float deep = Math.Clamp(0.5f - (d + sw) / px, 0f, 1f);       // inside the inner edge of the stroke
        return Math.Max(0f, inner - deep);
    }

    // a white polygon sprite: its fill or its stroke (width sw), 9-sliced by `border` (units); w x h units, 2 texels per unit
    internal static Sprite PolySprite(string key, int w, int h, Vector2[] poly, bool stroke, float sw, Vector4 border)
    {
        const int S = 2;
        float px = 1f / S;
        return Make(key + (stroke ? "_line" : "_fill"), w, h, S, (x, y) =>
        {
            float d = Dist(poly, x, y);
            float a = stroke ? StrokeCover(d, sw, px) : FillCover(d, px);
            return Rgba(255, 255, 255, (byte)(255 * a));
        }, border);
    }

    // `top` over `under` with coverage a (the same float steps as before 2026-12-13: only the Color32s are filled by field now)
    internal static Color32 Over(Color32 under, Color32 top, float a)
    {
        a = Math.Clamp(a * top.a / 255f, 0f, 1f);
        if (a <= 0f)
            return under;
        float ua = under.a / 255f, oa = a + ua * (1 - a);
        if (oa <= 0f)
            return default;                                         // (0, 0, 0, 0)
        byte Mix(byte u, byte t) => (byte)Math.Clamp((t * a + u * ua * (1 - a)) / oa, 0f, 255f);
        return Rgba(Mix(under.r, top.r), Mix(under.g, top.g), Mix(under.b, top.b), (byte)(oa * 255));
    }

    // what the HUD holds (LiveCheck); (2026-12-13) with what the pictures cost the main thread (painting left to it, the hand-over to Unity,
    // the slowest picture) and the worker (pictures painted ahead, taken by Make, its milliseconds)
    internal static string Report() => $"logins {Logins}{(LoginHooked ? "" : " (not counted)")}, shapes {shapes.Count}, icons {icons.Count} (not in the atlas: {string.Join(", ", missing)}), font {(font != null ? font.name : "-")} (a line {(lineRatio > 0f ? lineRatio.ToString("0.00", CultureInfo.InvariantCulture) : "?")} x the size)"
        + FormattableString.Invariant($"; pictures on the main thread: painted {paintMs:0.0} ms, handed to Unity {uploadMs:0.0} ms (slowest {slowKey ?? "-"} {slowMs:0.0} ms); ahead {AheadReport()}")
        + FormattableString.Invariant($"; map {MapLooks.CurrentMap} {MapAge():0.0} s old (epoch {MapEpoch}), loads allowed {LoadsAllowed()}, client loading {ClientLoading()}, loads refused {refused}x");

    static string AheadReport()
    {
        lock (aheadLock)
            return FormattableString.Invariant($"{aheadPainted} painted by the worker in {aheadMs:0.0} ms, {aheadTaken} taken, {aheadQueue.Count} queued{(aheadBusy ? ", painting" : "")}{(aheadError != null ? ", error " + aheadError : "")}");
    }

    // the milliseconds all pictures took so far (painting and hand-over: the windows' build lines)
    internal static double PicturesMs => paintMs + uploadMs;

    // the text of a file in BepInEx/openorbit (the panel writes a few at PLAY) or null
    internal static string ReadText(string name)
    {
        try
        {
            string f = Path.Combine(Paths.BepInExRootPath, "openorbit", name);
            return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8).Trim() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
