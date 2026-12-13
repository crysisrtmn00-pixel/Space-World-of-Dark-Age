// Zoom in and out in space with + and - and the mouse wheel (user request 2026-11-12), keypad 0 = normal, factor 0.5 - 3.
// How (after several tries, 2026-11-13):
//   - the client sets the world camera's field of view / orthographic size ('Main Camera') itself every frame and places the name labels
//     over the ships from the camera; changing fov/size directly made the labels drift away from the ships and in 2D the size ran away
//     (the client eases from the current value); the client has no zoom component of its own on these maps (only CameraComponent2D);
//   - so the zoom goes into the camera's PROJECTION MATRIX: the client never touches it, its fov/size stays the client's, and everything
//     that uses the camera (drawing, culling, WorldToScreenPoint for the labels, mouse clicks) uses the zoomed matrix the same way;
//   - the map's background (MapBackground objects, the star field) is one picture sized for the normal view: zoomed out it no longer
//     covered the screen. Just before the world camera draws, the background is stretched by the factor around the camera's axis (so it
//     looks exactly as without zoom and fills the screen) and right after drawing it is put back, so the client's own logic (parallax,
//     moving the ship) always sees it untouched. (A separate background camera lost the background as soon as the ship moved.)
// Objects appear within the server's view distance: far out the edges can be empty (panel setting "View range").
// Covering background (user requests 2026-11-27 "растяни фон что бы небыло видно черного фона на всех картах" and 2026-11-28 "Фоны всех
//   карт что бы небыло черных краев проверь"): the client moves the background with parallax (MapViewComponentSystem.UpdateBackGround:
//   screen position - camera / pFactor), so near a map's edge the picture ended and the black space behind showed (the main picture is
//   drawn additively, Mobile/Particles/Additive: where it ends there is only the camera's black). In the same stretch before drawing, the
//   main background layer (the largest MapBackground; not the star field) is enlarged about its own centre if it is smaller than the view
//   and held at the edge of the view it would leave (Stretch below). The first version (27.11) enlarged it about the camera's axis, which
//   cannot help once the picture's edge has passed the screen's centre: near the corners up to half the screen stayed black (live 28.11).
// (2026-12-13, freeze audit) The same work, cheaper. In this client every Unity value call (Vector3 / Rect constructors and operators,
//   Mathf, Transform.position, Bounds.min, WorldToViewportPoint, Object ==) is an il2cpp_runtime_invoke whose value result is boxed on
//   the IL2CPP heap: the per-frame stretch and cover made 150-300 of them (feeding the Boehm GC), and twice a second Scan walked every
//   loaded object (FindObjectsOfType<MapBackground>, 0.5-3 ms in a crowded scene). Now:
//   * Scan runs when the map changes, when the camera changes, when a kept layer (or one of its renderers) was destroyed, when a layer's
//     child count or the star field changes (looked at every 0.5 s), every 0.5 s for SETTLE s after any of these while the layers found
//     still change (the map's prefab loads asynchronously), every 0.5 s while there is no main layer yet (then every BARE s), and once
//     every BACKSTOP s;
//   * the main layer's cover and hold are computed again only when the camera's matrices (place, turn, size, our zoom), the zoom factor or
//     a layer's transform changed, and every 0.5 s in any case (a sprite the client or MapLooks swapped); otherwise the result of the last
//     computation is put back as it was (the same final position and scale of the main layer);
//   * the math is on managed floats (a Rect-like box with Rect's own storage and rounding, Bounds from their fields, the Quaternion
//     rotation of Transform.forward), Unity is asked through the _Injected calls (no boxed result), each renderer's state and bounds are read
//     once per computation, a sprite's visible part is kept per sprite object, the camera is compared by pointer, and a layer that is not
//     changed this frame is neither saved nor put back.
using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

static class Zoom
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal static float factor = 1f;                  // > 1: farther (zoomed out), < 1: closer
    internal const float STEP = 1.15f, MIN = 0.5f, MAX = 3.0f;
    static Camera cam;
    static Transform camT;                              // (2026-12-13) the world camera's transform, kept with it
    static IntPtr camPtr;                               // its pointer: the per-camera callbacks compare pointers (Unity's == is an invoke)
    static bool custom;                                 // our matrix is on the camera

    internal static void Apply(Harmony h)
    {
        Camera.onPreCull = Il2CppSystem.Delegate.Combine(Camera.onPreCull, (Camera.CameraCallback)new Action<Camera>(PreCull)).Cast<Camera.CameraCallback>();
        Camera.onPostRender = Il2CppSystem.Delegate.Combine(Camera.onPostRender, (Camera.CameraCallback)new Action<Camera>(PostRender)).Cast<Camera.CameraCallback>();
        // the client places the background and the planets (parallax) only when the camera moves, from the camera: with our zoomed matrix
        // the background landed far away and vanished as soon as the ship moved (live 2026-11-13; standing still it stayed). During these
        // updates the camera has its normal matrix; ours is back right after.
        foreach (var name in new[] { nameof(DarkOrbit.MapViewComponentSystem.UpdateBackGround), nameof(DarkOrbit.MapViewComponentSystem.UpdatePlanet),
                                     nameof(DarkOrbit.MapViewComponentSystem.UpdatePlanet3D), nameof(DarkOrbit.MapViewComponentSystem.Refresh2DMapPosition) })
        {
            try
            {
                var m = AccessTools.Method(typeof(DarkOrbit.MapViewComponentSystem), name, new[] { typeof(DarkOrbit.MapViewComponent) });
                if (m == null)
                    continue;
                h.Patch(m, prefix: new HarmonyMethod(typeof(Zoom), nameof(Normal)), postfix: new HarmonyMethod(typeof(Zoom), nameof(Zoomed)));
            }
            catch (Exception e)
            {
                Log?.LogWarning("zoom: " + name + " not patched: " + e.Message);
            }
        }
    }

    // Unity's != null without an il2cpp call: a wrapper whose native object was not destroyed
    static bool Alive(UnityEngine.Object o) => o is not null && o.m_CachedPtr != IntPtr.Zero;    // `is not null`: no user operator

    static bool suspended;
    static int normalCalls;

    static void Normal()
    {
        try
        {
            if (custom && Alive(cam))
            {
                cam.ResetProjectionMatrix();
                custom = false;
                suspended = true;
                if (normalCalls++ == 0)
                    Log?.LogInfo("zoom: the client's background update runs with the normal camera");
            }
        }
        catch (Exception) { }
    }

    static void Zoomed()
    {
        try
        {
            if (suspended)
            {
                suspended = false;
                Project();
            }
        }
        catch (Exception) { }
    }

    static void PreCull(Camera c)
    {
        try
        {
            if (c is not null && camPtr != IntPtr.Zero && c.Pointer == camPtr)
            {
                Project();
                Stretch();
                MapLooks.Backdrop(c, factor);              // a map without a background layer: our backdrop fitted to this view
                BgAmbience.Place(c, factor);               // the background ships' and battles' layers for this view (2026-12-12)
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("zoom precull: " + e.Message);
        }
    }

    static void PostRender(Camera c)
    {
        try
        {
            if (c is not null && camPtr != IntPtr.Zero && c.Pointer == camPtr)
                Unstretch();
        }
        catch (Exception e)
        {
            Log?.LogWarning("zoom postrender: " + e.Message);
        }
    }

    static Camera World()
    {
        var main = Camera.main;
        if (main is not null && main.isActiveAndEnabled)   // (Camera.main gives a live camera or none: the wrapper test is Unity's ==)
            return main;
        Camera best = null;
        foreach (var c in Camera.allCameras)
        {
            if (c == null || !c.isActiveAndEnabled)
                continue;
            var n = (c.name ?? "").ToLowerInvariant();
            if (n.Contains("ui") || n.Contains("minimap") || n.Contains("render"))
                continue;
            if (best == null || c.depth < best.depth)          // the world is drawn first, UI cameras later (higher depth)
                best = c;
        }
        return best;
    }

    // LateUpdate: the world camera (a new one after a map change: the old one's matrix back to normal) and its matrix
    internal static void Pick()
    {
        var c = World();
        IntPtr cp = c is not null ? c.Pointer : IntPtr.Zero;   // World() gives a live camera or none
        IntPtr cur = Alive(cam) ? camPtr : IntPtr.Zero;      // Unity's == takes a destroyed camera for null
        if (cp != cur)
        {
            Unstretch();
            Off();
            cam = c;
            camPtr = cp;
            camT = c is not null ? c.transform : null;
            layers.Clear();
            cover.Clear();
            scanDue = true;
            keyValid = false;
        }
        Project();
    }

    // the projection matrix from the client's own fov / size x factor
    static void Project()
    {
        var c = cam;
        if (!Alive(c))
            return;
        if (Math.Abs(factor - 1f) < 0.001f)
        {
            Off();
            return;
        }
        float aspect = c.aspect, near = c.nearClipPlane, far = c.farClipPlane;
        if (!(aspect > 0) || !(far > near))
            return;
        Matrix4x4 m;
        if (c.orthographic)
        {
            float size = c.orthographicSize * factor;
            if (!(size > 0) || float.IsInfinity(size))
                return;
            Matrix4x4.Ortho_Injected(-size * aspect, size * aspect, -size, size, near, far, out m);   // Matrix4x4.Ortho without a boxed result
        }
        else
        {
            // the picture scales linearly with tan(fov / 2): x factor (Mathf.Tan / Atan are (float)Math.Tan / Atan)
            float half = (float)Math.Atan((float)Math.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * factor) * Mathf.Rad2Deg;
            float fov = Clamp(half * 2f, 1f, 170f);
            m = Matrix4x4.Perspective(fov, aspect, near, far);
        }
        c.projectionMatrix = m;
        custom = true;
    }

    internal static void Off()
    {
        if (custom && Alive(cam))
            cam.ResetProjectionMatrix();
        custom = false;
    }

    // ---- managed math in Unity's own order (Mathf.Clamp / Clamp01, Rect, Vector3, Quaternion * Vector3)
    static float Clamp(float v, float min, float max)
    {
        if (v < min)
            v = min;
        else if (v > max)
            v = max;
        return v;
    }

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    static Vector3 V3(float x, float y, float z)
    {
        var v = default(Vector3);
        v.x = x;
        v.y = y;
        v.z = z;
        return v;
    }

    // a rectangle stored as UnityEngine.Rect stores it (x, y, width, height), with its xMax = width + x and MinMaxRect
    struct Box
    {
        public float X, Y, W, H;

        public Box(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public static Box MinMax(float x0, float y0, float x1, float y1) => new(x0, y0, x1 - x0, y1 - y0);
        public float XMax => W + X;
        public float YMax => H + Y;
        public float CX => X + W / 2f;                    // Rect.center
        public float CY => Y + H / 2f;
    }

    static readonly Box Full = new(0f, 0f, 1f, 1f);

    // Quaternion * Vector3 (Transform.forward is rotation * Vector3.forward)
    static Vector3 Rotate(Quaternion q, float px, float py, float pz)
    {
        float x = q.x * 2F, y = q.y * 2F, z = q.z * 2F;
        float xx = q.x * x, yy = q.y * y, zz = q.z * z;
        float xy = q.x * y, xz = q.x * z, yz = q.y * z;
        float wx = q.w * x, wy = q.w * y, wz = q.w * z;
        return V3((1F - (yy + zz)) * px + (xy - wz) * py + (xz + wy) * pz,
                  (xy + wz) * px + (1F - (xx + zz)) * py + (yz - wx) * pz,
                  (xz - wy) * px + (yz + wx) * py + (1F - (xx + yy)) * pz);
    }

    // the camera's place and its forward axis
    static void Axis(out Vector3 axis, out Vector3 fwd)
    {
        camT.get_position_Injected(out var p);
        camT.get_rotation_Injected(out var q);
        axis = p;
        fwd = Rotate(q, 0f, 0f, 1f);
    }

    // the camera's WorldToViewportPoint / ViewportToWorldPoint (the one-argument forms are these with the mono eye)
    static Vector3 W2V(float x, float y, float z)
    {
        var p = V3(x, y, z);
        cam.WorldToViewportPoint_Injected(ref p, Camera.MonoOrStereoscopicEye.Mono, out var v);
        return v;
    }

    static Vector3 V2W(float x, float y, float z)
    {
        var p = V3(x, y, z);
        cam.ViewportToWorldPoint_Injected(ref p, Camera.MonoOrStereoscopicEye.Mono, out var v);
        return v;
    }

    // ---- the background stretched only while the world camera draws
    // a renderer of a layer, its wrappers kept from the scan; per computation: shown or not and its bounds (centre, extents)
    sealed class Rend
    {
        public Renderer rd;
        public GameObject go;
        public SpriteRenderer sr;                       // null: not a sprite renderer
        public bool on;
        public float cx, cy, cz, ex, ey, ez;
        public IntPtr spritePtr;                        // the sprite whose visible part nBase is (within its own rect)
        public Sprite sprite;                           // kept: its pointer stays this sprite's
        public Texture tex;
        public Box nBase;
        public bool nOk;
    }

    // a background layer: its top object, its renderers, whether it is the star field, its transform as the client left it this frame
    sealed class Layer
    {
        public Transform t;
        public IntPtr ptr;
        public bool stars, alive;
        public Rend[] rs;
        public int kids;                                // its child count at the scan
        public Vector3 p0, s0;
    }

    static readonly List<Layer> layers = new();
    static readonly List<(Transform t, Vector3 pos, Vector3 scale)> saved = new();
    static readonly Dictionary<IntPtr, float> cover = new();                    // the main layer's covering factor on this map
    static IntPtr starField;
    static int coverMap = int.MinValue;
    // drawings in which the map's main background layer was seen, counted (BgAmbience, 2026-12-12: no background life without one; a plain
    // counter: Time.frameCount would cost an il2cpp_runtime_invoke every frame)
    internal static int MainSeen;
    static int lastCount = -1;

    // ---- when to scan (2026-12-13): see the top
    const float SETTLE = 10f, BARE_FOR = 60f, BARE = 2f, BACKSTOP = 30f;
    static bool scanDue = true, hasMain;
    static float nextScan, scanUntil, bareUntil, backstop;
    static int scanMap = int.MinValue;
    static long scanSig = long.MinValue;

    static void Watch(float now)
    {
        scanUntil = now + SETTLE;
        bareUntil = now + BARE_FOR;
        nextScan = now;
    }

    // the background's top objects (a MapBackground inside another one is moved with its parent: not twice)
    static void Scan(float now)
    {
        int map = MapLooks.CurrentMap;
        if (map != scanMap)
        {
            scanMap = map;
            Watch(now);
        }
        if (scanDue)
        {
            scanDue = false;
            Watch(now);
        }
        if (now < nextScan)
            return;
        bool fast = now < scanUntil || (!hasMain && now < bareUntil);
        if (!fast && hasMain && now < backstop)
            return;                                        // settled: nothing to look for until something changes
        nextScan = now + (fast ? 0.5f : BARE);
        backstop = now + BACKSTOP;
        var all = new List<Transform>();
        foreach (var o in UnityEngine.Object.FindObjectsOfType<MapBackground>())
            if (o != null)
                all.Add(o.transform);
        Transform stars = null;
        try { stars = DarkOrbit.MapInfo.StarField; } catch (Exception) { }
        bool starsAlive = Alive(stars);                    // as `stars != null`
        starField = starsAlive ? stars.Pointer : IntPtr.Zero;
        if (starsAlive)
            all.Add(stars);
        var roots = new List<Transform>();
        foreach (var t in all)
        {
            bool inner = false;
            for (var p = t.parent; p != null && !inner; p = p.parent)
                foreach (var o in all)
                    if (o.Pointer == p.Pointer)
                    {
                        inner = true;
                        break;
                    }
            if (!inner && !roots.Exists(r => r.Pointer == t.Pointer))
                roots.Add(t);
        }
        layers.Clear();
        keyValid = false;
        long sig = starField.ToInt64();
        foreach (var t in roots)
        {
            var arr = t.GetComponentsInChildren<Renderer>(true);
            var rs = new Rend[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                var rd = arr[i];
                rs[i] = new Rend { rd = rd, go = rd != null ? rd.gameObject : null, sr = rd != null ? rd.TryCast<SpriteRenderer>() : null };
            }
            var L = new Layer { t = t, ptr = t.Pointer, rs = rs, kids = t.childCount };
            L.stars = L.ptr == starField;
            layers.Add(L);
            sig = sig * 31 + L.ptr.ToInt64() * 7 + rs.Length;
        }
        hasMain = layers.Exists(l => !l.stars);
        if (sig != scanSig)
        {
            scanSig = sig;
            scanUntil = now + SETTLE;                      // the layers still change (a map loading): keep looking
        }
        if (layers.Count != lastCount)
        {
            lastCount = layers.Count;
            Log?.LogInfo($"zoom: {layers.Count} background layers stretched with the zoom");
        }
    }

    // diagnosis (background vanishing when the ship moves, 2026-11-13): the background's state in the log whenever it changes
    static string lastState;
    static void Describe()
    {
        var b = new System.Text.StringBuilder();
        foreach (var L in layers)
        {
            var t = L.t;
            if (t == null)
                continue;
            int on = 0, all = 0;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                all++;
                if (r.enabled && r.gameObject.activeInHierarchy)
                    on++;
            }
            var p = t.position;
            var o = cam != null ? p - cam.transform.position : Vector3.zero;
            // offset from the camera rounded to 500 (it stays in the comparison: a jump while moving shows up)
            b.Append($" [{t.name} active={t.gameObject.activeInHierarchy} renderers {on}/{all} pos {p.x:0},{p.y:0},{p.z:0} off~ {Mathf.Round(o.x / 500) * 500:0}/{Mathf.Round(o.y / 500) * 500:0} scale {t.localScale.x:0.##}]");
        }
        if (cam != null)
        {
            var c = cam.transform.position;
            b.Append($" camera {c.x:0},{c.y:0},{c.z:0} size {cam.orthographicSize:0} mask {cam.cullingMask} clear {cam.clearFlags}");
        }
        // positions change all the time while moving: compared without them, logged at most every 2 s
        string key = System.Text.RegularExpressions.Regex.Replace(b.ToString(), @"pos [-\d,]+|camera [-\d,]+", "");
        if (key != lastState && Time.unscaledTime >= nextDescribe)
        {
            lastState = key;
            nextDescribe = Time.unscaledTime + 2f;
            Log?.LogInfo("zoom: background" + b);
        }
    }
    static float nextDescribe;

    // ---- the last cover computation (2026-12-13): its key and its result
    static bool keyValid;
    static Matrix4x4 keyView, keyProj;
    static float keyFactor, recheck;
    static int keyMain = -1;                               // the main layer's index in `layers`, -1: none on screen
    static bool keyPos, keyScale;                          // the main layer's position / scale were changed
    static Vector3 finalPos, finalScale;

    static bool Same(in Matrix4x4 a, in Matrix4x4 b) =>
        a.m00 == b.m00 && a.m01 == b.m01 && a.m02 == b.m02 && a.m03 == b.m03 && a.m10 == b.m10 && a.m11 == b.m11 && a.m12 == b.m12 && a.m13 == b.m13 &&
        a.m20 == b.m20 && a.m21 == b.m21 && a.m22 == b.m22 && a.m23 == b.m23 && a.m30 == b.m30 && a.m31 == b.m31 && a.m32 == b.m32 && a.m33 == b.m33;

    static bool Same(in Vector3 a, in Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;

    static void Stretch()
    {
        Unstretch();                                       // not put back since the last drawing: the client's state first
        if (!Alive(cam) || camT is null)
            return;
        float now = HudKit.Now();
        Scan(now);
        int map = MapLooks.CurrentMap;
        if (map != coverMap)
        {
            coverMap = map;
            cover.Clear();                                 // a new map: its own covering factor
        }
        bool look = now >= recheck;                        // every 0.5 s: the cover in full, the layers' children and the star field
        if (look)
        {
            recheck = now + 0.5f;
            try
            {
                var st = DarkOrbit.MapInfo.StarField;
                if ((Alive(st) ? st.Pointer : IntPtr.Zero) != starField)
                    scanDue = true;
            }
            catch (Exception) { }
        }
        cam.get_worldToCameraMatrix_Injected(out var view);
        cam.get_projectionMatrix_Injected(out var proj);
        bool same = keyValid && !look && !diagnose && keyFactor == factor && Same(view, keyView) && Same(proj, keyProj);
        bool zoomed = Math.Abs(factor - 1f) >= 0.001f;
        Vector3 axis = default, fwd = default;
        bool haveAxis = false;
        if (zoomed)
        {
            Axis(out axis, out fwd);
            haveAxis = true;
        }
        for (int i = 0; i < layers.Count; i++)
        {
            var L = layers[i];
            L.alive = Alive(L.t);
            if (!L.alive)
            {
                scanDue = true;                            // destroyed with its map: the layers are looked for again
                same = false;
                continue;
            }
            L.t.get_position_Injected(out var p0);
            L.t.get_localScale_Injected(out var s0);
            if (!Same(p0, L.p0) || !Same(s0, L.s0))
                same = false;
            L.p0 = p0;
            L.s0 = s0;
            if (look && L.t.childCount != L.kids)
                scanDue = true;
            if (zoomed)
            {
                saved.Add((L.t, p0, s0));
                ScaleTo(L.t, p0, s0, axis, fwd, factor);  // around the camera's axis: the background then looks as without zoom
            }
        }
        if (same)
        {
            // nothing it depends on moved: the last result again
            if (keyMain < 0 || keyMain >= layers.Count)
                return;
            MainSeen++;
            if (keyPos || keyScale)
            {
                var M = layers[keyMain];
                if (!zoomed)
                    saved.Add((M.t, M.p0, M.s0));
                if (keyScale)
                    M.t.localScale = finalScale;
                if (keyPos)
                    M.t.position = finalPos;
            }
            return;
        }
        keyValid = false;
        // the main layer covers the whole view (the zoom's stretch included). Live 2026-11-28 near a map's corner the client's parallax had
        // moved the picture so far that its edge passed the screen's centre (1-1 at 400,400: the picture on x 0.51..1.54, y -1.33..0.50
        // of the view), and enlarging it about the camera's axis (the cover of 27.11) only pushed it farther away: up to half the screen
        // stayed black. Now the picture is enlarged about its own centre only if it is smaller than the view (the map pictures are 1 to 4
        // views large, the zoom's stretch keeps that) and then held at the edge of the view it would leave: it never blurs for the cover
        // and follows the parallax again as soon as it covers by itself.
        int mi = -1;
        float area = 0f;
        Box best = default;
        for (int i = 0; i < layers.Count; i++)
        {
            var L = layers[i];
            if (!L.alive || L.stars)
                continue;
            Refresh(L);
            if (!Viewport(L, out var r))
                continue;
            float a = r.W * r.H;                           // the whole picture's projected size (not cut at the screen): its own size
            if (a > area)
            {
                area = a;
                mi = i;
                best = r;
            }
        }
        if (mi < 0)
        {
            if (diagnose)
                coverInfo = "no main background layer on screen";
            Keep(view, proj, -1, false, false, default, default);
            return;
        }
        var main = layers[mi];
        MainSeen++;
        float depth = Depth(main);
        if (!(depth > 0f))
        {
            Keep(view, proj, mi, false, false, default, default);
            return;
        }
        // the picture's visible part, not the renderer's bounds (live 2026-11-28: the main pictures fill only the top 1276 of 2048 rows of
        // their texture; held by its bounds, the black rest covered the lower half of the screen near a map's bottom edge)
        if (!Visible(main, out var vis))
            vis = best;
        float s = Math.Min(COVER_MAX, Math.Max(1f, Math.Max(1.02f / vis.W, 1.02f / vis.H)));
        float cx = vis.CX, cy = vis.CY;
        bool modPos = false, modScale = false, mainSaved = zoomed;
        Vector3 lastPos = default, lastScale = default;
        if (s > 1.0005f)
        {
            if (!haveAxis)
            {
                Axis(out axis, out fwd);
                haveAxis = true;
            }
            var at = V2W(cx, cy, depth);
            main.t.get_position_Injected(out var p);
            main.t.get_localScale_Injected(out var sc);
            if (!mainSaved)
            {
                saved.Add((main.t, main.p0, main.s0));
                mainSaved = true;
            }
            ScaleTo(main.t, p, sc, at, fwd, s, out lastPos, out lastScale);
            modPos = modScale = true;
            if (!cover.TryGetValue(main.ptr, out var was) || Math.Abs(s - was) > was * 0.05f)
            {
                cover[main.ptr] = s;
                Log?.LogInfo($"background: '{main.t.name}' enlarged x{s:0.00} to the view's size (map {map})");
            }
        }
        var q = Box.MinMax(cx + (vis.X - cx) * s, cy + (vis.Y - cy) * s, cx + (vis.XMax - cx) * s, cy + (vis.YMax - cy) * s);
        float dx = Hold(q.X, q.XMax), dy = Hold(q.Y, q.YMax);
        if (dx != 0f || dy != 0f)
        {
            var a = V2W(cx + dx, cy + dy, depth);
            var b = V2W(cx, cy, depth);
            main.t.get_position_Injected(out var p);
            lastPos = V3(p.x + (a.x - b.x), p.y + (a.y - b.y), p.z + (a.z - b.z));     // position += a - b
            if (!mainSaved)
            {
                saved.Add((main.t, main.p0, main.s0));
                mainSaved = true;
            }
            main.t.position = lastPos;
            modPos = true;
            if (held.Add(map))
                Log?.LogInfo($"background: '{main.t.name}' held at the view's edge (map {map})");
        }
        if (diagnose)
            coverInfo = CoverInfo(main, best, vis, s, dx, dy);
        Keep(view, proj, mi, modPos, modScale, lastPos, lastScale);
    }

    static void Keep(in Matrix4x4 view, in Matrix4x4 proj, int mi, bool modPos, bool modScale, Vector3 pos, Vector3 scale)
    {
        keyView = view;
        keyProj = proj;
        keyFactor = factor;
        keyMain = mi;
        keyPos = modPos;
        keyScale = modScale;
        finalPos = pos;
        finalScale = scale;
        keyValid = true;
    }

    // a layer's renderers: shown (Unity's == null, enabled, active in the hierarchy) and their bounds now, read once per computation
    static void Refresh(Layer L)
    {
        foreach (var r in L.rs)
        {
            r.on = false;
            if (!Alive(r.rd))
            {
                if (r.rd is not null)
                    scanDue = true;                        // destroyed: the layer's renderers are looked for again
                continue;
            }
            if (!r.rd.enabled || !Alive(r.go) || !r.go.activeInHierarchy)
                continue;
            r.rd.get_bounds_Injected(out var b);
            r.cx = b.m_Center.x;
            r.cy = b.m_Center.y;
            r.cz = b.m_Center.z;
            r.ex = b.m_Extents.x;
            r.ey = b.m_Extents.y;
            r.ez = b.m_Extents.z;
            r.on = true;
        }
    }

    // ---- the visible part of a layer's picture
    // texture (instance id: never reused in a session, unlike the native pointer of a texture unloaded with its map) -> its non-black box
    // (0..1, v from the bottom)
    static readonly Dictionary<int, Box> content = new();

    // the screen part (viewport 0..1) of the visible part of a layer's pictures: per renderer its texture's non-black box mapped onto
    // the renderer's bounds (a sprite: through its rect in the texture; a mesh: through the material's texture scale and offset)
    static bool Visible(Layer L, out Box r)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        bool any = false;
        foreach (var e in L.rs)
        {
            if (!e.on)
                continue;
            float sx = e.ex * 2f, sy = e.ey * 2f;          // Bounds.size
            if (sx <= 0 || sy <= 0)
                continue;
            Box n;
            try
            {
                n = Part(e);
            }
            catch (Exception)
            {
                n = Full;
            }
            if (n.W <= 0f || n.H <= 0f)
                continue;
            float z = e.cz, mx = e.cx - e.ex, my = e.cy - e.ey;    // Bounds.center.z, Bounds.min
            float wx0 = mx + n.X * sx, wx1 = mx + n.XMax * sx, wy0 = my + n.Y * sy, wy1 = my + n.YMax * sy;
            Corner(wx0, wy0, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(wx1, wy0, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(wx0, wy1, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(wx1, wy1, z, ref any, ref x0, ref y0, ref x1, ref y1);
        }
        r = any ? Box.MinMax(x0, y0, x1, y1) : default;
        return any && x1 > x0 && y1 > y0;
    }

    static void Corner(float x, float y, float z, ref bool any, ref float x0, ref float y0, ref float x1, ref float y1)
    {
        var v = W2V(x, y, z);
        if (v.z <= 0)
            return;                                        // behind the camera
        any = true;
        x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x);
        y0 = Math.Min(y0, v.y); y1 = Math.Max(y1, v.y);
    }

    // a renderer's visible part within its bounds (0..1); a sprite's part is kept per sprite object, its flips read each time
    static Box Part(Rend e)
    {
        var sr = e.sr;
        if (sr is not null)                                // (only alive renderers get here: Refresh)
        {
            var sp = sr.sprite;
            if (Alive(sp))
            {
                IntPtr spp = sp.Pointer;
                if (!e.nOk || spp != e.spritePtr || !Alive(e.tex))
                {
                    e.nOk = false;
                    var tex = sp.texture;
                    if (Alive(tex))
                    {
                        var c = Content(tex);
                        var tr = sp.textureRect;
                        float tw = tex.width, th = tex.height;
                        var t = new Box(tr.m_XMin / tw, tr.m_YMin / th, tr.m_Width / tw, tr.m_Height / th);
                        e.nBase = Within(c, t);
                        e.nOk = true;
                        e.spritePtr = spp;
                        e.sprite = sp;
                        e.tex = tex;
                    }
                }
                if (e.nOk)
                {
                    var n = e.nBase;
                    if (sr.flipX) n = Box.MinMax(1f - n.XMax, n.Y, 1f - n.X, n.YMax);
                    if (sr.flipY) n = Box.MinMax(n.X, 1f - n.YMax, n.XMax, 1f - n.Y);
                    return n;
                }
            }
        }
        var rd = e.rd;
        if (rd.sharedMaterial != null && rd.sharedMaterial.mainTexture != null)
        {
            var m = rd.sharedMaterial;
            var c = Content(m.mainTexture);
            Vector2 sc = m.mainTextureScale, of = m.mainTextureOffset;
            if (Math.Abs(sc.x) > 1e-4f && Math.Abs(sc.y) > 1e-4f)
            {
                float u0 = (c.X - of.x) / sc.x, u1 = (c.XMax - of.x) / sc.x, v0 = (c.Y - of.y) / sc.y, v1 = (c.YMax - of.y) / sc.y;
                return Box.MinMax(Clamp01(Math.Min(u0, u1)), Clamp01(Math.Min(v0, v1)), Clamp01(Math.Max(u0, u1)), Clamp01(Math.Max(v0, v1)));
            }
        }
        return Full;
    }

    // the part c of the texture inside the sprite's rect t, in the sprite's own units (0..1)
    static Box Within(Box c, Box t)
    {
        float a = Clamp01((c.X - t.X) / t.W), b = Clamp01((c.XMax - t.X) / t.W);
        float d = Clamp01((c.Y - t.Y) / t.H), e = Clamp01((c.YMax - t.Y) / t.H);
        return Box.MinMax(a, d, b, e);
    }

    // a texture's non-black box (0..1, v from the bottom), measured once on a small copy drawn by the graphics card (the pictures are not
    // readable from the CPU); what the additive shader adds is the colour times the alpha, so both count
    static Box Content(Texture tex)
    {
        int id = tex.GetInstanceID();
        if (content.TryGetValue(id, out var c))
            return c;
        c = Full;
        RenderTexture rt = null;
        var before = RenderTexture.active;
        try
        {
            int w = 256, h = Math.Max(16, Math.Min(1024, (int)(256f * tex.height / Math.Max(1, tex.width))));
            rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            var px = t.GetPixels32();
            UnityEngine.Object.Destroy(t);
            int x0 = w, x1 = -1, y0 = h, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = px[y * w + x];
                    if (Math.Max(p.r, Math.Max(p.g, p.b)) * p.a <= 3 * 255)
                        continue;
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (y < y0) y0 = y;
                    if (y > y1) y1 = y;
                }
            if (x1 >= x0 && y1 >= y0)
                c = Box.MinMax(x0 / (float)w, y0 / (float)h, (x1 + 1) / (float)w, (y1 + 1) / (float)h);
            Log?.LogInfo(FormattableString.Invariant($"background: picture '{tex.name}' {tex.width}x{tex.height}: visible part u {c.X:0.000}..{c.XMax:0.000}, v {c.Y:0.000}..{c.YMax:0.000}"));
        }
        catch (Exception e)
        {
            Log?.LogWarning($"background: picture '{tex.name}' not measured: {e.Message}");
        }
        finally
        {
            RenderTexture.active = before;
            if (rt != null)
                RenderTexture.ReleaseTemporary(rt);
        }
        content[id] = c;
        return c;
    }

    const float COVER_MAX = 4f;                            // the most a picture smaller than the view is enlarged
    const float EDGE = 0.002f;                             // the picture's edge this far beyond the view's edge (no seam)
    static readonly HashSet<int> held = new();             // maps where the hold was logged

    // the shift (in view units) that puts a picture's side back over the view's edge it left; a picture narrower than the view is centred
    static float Hold(float min, float max)
    {
        if (max - min < 1f + 2f * EDGE)
            return 0.5f - (min + max) * 0.5f;
        if (min > -EDGE)
            return -EDGE - min;
        if (max < 1f + EDGE)
            return 1f + EDGE - max;
        return 0f;
    }

    // the distance of a layer's plane from the camera (the first visible renderer's centre)
    static float Depth(Layer L)
    {
        foreach (var e in L.rs)
            if (e.on)
            {
                float z = W2V(e.cx, e.cy, e.cz).z;
                if (z > 0f)
                    return z;
            }
        return 0f;
    }

    // LiveCheck "coverage": the main layer's screen part before (zoom stretch only) and after the cover, the enlargement and the hold, the
    // layer's shaders, and the other layers' screen parts
    internal static bool diagnose;
    internal static string coverInfo = "";

    static string CoverInfo(Layer main, Box bounds, Box before, float s, float dx, float dy)
    {
        static string R(Box r) => FormattableString.Invariant($"x {r.X:0.000}..{r.XMax:0.000} y {r.Y:0.000}..{r.YMax:0.000}");
        var shaders = new HashSet<string>();
        var kinds = new List<string>();
        foreach (var e in main.rs)
        {
            var r = e.rd;
            if (r == null)
                continue;
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null)
                shaders.Add(r.sharedMaterial.shader.name);
            var sr = r.TryCast<SpriteRenderer>();
            kinds.Add(sr != null && sr.sprite != null
                ? FormattableString.Invariant($"sprite {sr.sprite.name} rect {sr.sprite.textureRect.width:0}x{sr.sprite.textureRect.height:0} of {sr.sprite.texture?.width}x{sr.sprite.texture?.height}")
                : $"{r.GetIl2CppType().Name} {r.sharedMaterial?.mainTexture?.name}");
        }
        Refresh(main);                                     // the bounds after the cover
        bool after = Visible(main, out var a);
        bool covered = after && a.X <= 0f && a.XMax >= 1f && a.Y <= 0f && a.YMax >= 1f;
        var others = new List<string>();
        foreach (var L in layers)
            if (L.alive && L.t != null && L.ptr != main.ptr)
            {
                Refresh(L);
                others.Add($"{L.t.name}{(L.ptr == starField ? " (stars)" : "")} {(Viewport(L, out var o) ? R(o) : "off")}");
            }
        return FormattableString.Invariant($"main '{main.t.name}' ({string.Join(", ", kinds)}; {string.Join("/", shaders)}) bounds {R(bounds)}, picture {R(before)}, enlarged x{s:0.00}, held {dx:+0.000;-0.000;0} {dy:+0.000;-0.000;0}, picture after {(after ? R(a) : "-")}, covered {covered}; other layers: {(others.Count > 0 ? string.Join("; ", others) : "none")}");
    }

    // Transform t scaled by k about a point on the camera's axis, in the plane across the view (the depth stays); p, s: its position and
    // scale now (Vector3 arithmetic in Unity's own order)
    static void ScaleTo(Transform t, Vector3 p, Vector3 s, Vector3 axis, Vector3 fwd, float k) => ScaleTo(t, p, s, axis, fwd, k, out _, out _);

    static void ScaleTo(Transform t, Vector3 p, Vector3 s, Vector3 axis, Vector3 fwd, float k, out Vector3 np, out Vector3 ns)
    {
        float dx = p.x - axis.x, dy = p.y - axis.y, dz = p.z - axis.z;                     // d = p - axis
        float dot = dx * fwd.x + dy * fwd.y + dz * fwd.z;                                  // Vector3.Dot(d, fwd)
        float ax = fwd.x * dot, ay = fwd.y * dot, az = fwd.z * dot;                        // along = fwd * dot
        np = V3(axis.x + ax + (dx - ax) * k, axis.y + ay + (dy - ay) * k, axis.z + az + (dz - az) * k);   // axis + along + (d - along) * k
        ns = V3(s.x * k, s.y * k, s.z * k);
        t.position = np;
        t.localScale = ns;
    }

    // the screen part (viewport 0..1) a layer's visible renderers cover with the camera's current matrix
    static bool Viewport(Layer L, out Box r)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        bool any = false;
        foreach (var e in L.rs)
        {
            if (!e.on)
                continue;
            if (e.ex * 2f <= 0 && e.ey * 2f <= 0)          // Bounds.size
                continue;
            float z = e.cz, mnx = e.cx - e.ex, mny = e.cy - e.ey, mxx = e.cx + e.ex, mxy = e.cy + e.ey;
            Corner(mnx, mny, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(mxx, mny, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(mnx, mxy, z, ref any, ref x0, ref y0, ref x1, ref y1);
            Corner(mxx, mxy, z, ref any, ref x0, ref y0, ref x1, ref y1);
        }
        r = any ? Box.MinMax(x0, y0, x1, y1) : default;
        return any && x1 > x0 && y1 > y0;
    }

    static void Unstretch()
    {
        for (int i = saved.Count - 1; i >= 0; i--)
        {
            var (t, p, s) = saved[i];
            try
            {
                if (Alive(t))
                {
                    t.position = p;
                    t.localScale = s;
                }
            }
            catch (Exception) { }                          // destroyed with the old map
        }
        saved.Clear();
    }

    internal static void Step(int dir)
    {
        factor = dir == 0 ? 1f : Mathf.Clamp(dir > 0 ? factor / STEP : factor * STEP, MIN, MAX);
        Log?.LogInfo($"zoom: x{factor:0.00} on camera '{(cam != null ? cam.name : "none")}'" +
                     (cam != null ? (cam.orthographic ? $" (size {cam.orthographicSize:0.#})" : $" (fov {cam.fieldOfView:0.#})") : ""));
    }

    internal static bool Typing()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        var go = es != null ? es.currentSelectedGameObject : null;
        return go != null && (go.GetComponent<TMP_InputField>() != null || go.GetComponent<UnityEngine.UI.InputField>() != null);
    }
}

// Reads + / - / keypad 0 and the mouse wheel every frame and builds the zoomed matrix after the client's camera update
public class ZoomKeys : MonoBehaviour
{
    public ZoomKeys(IntPtr p) : base(p) { }

    void Update()
    {
        try
        {
            // (2026-12-13) one Input.anyKeyDown a frame; the six key checks (an il2cpp invoke and a boxed bool each) only in a frame in
            // which a key or button went down; the wheel without a boxed result
            bool any = Input.anyKeyDown;
            bool plus = any && (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus));
            bool minus = any && (Input.GetKeyDown(KeyCode.KeypadMinus) || Input.GetKeyDown(KeyCode.Minus));
            bool zero = any && Input.GetKeyDown(KeyCode.Keypad0);
            Input.get_mouseScrollDelta_Injected(out var scroll);
            float wheel = scroll.y;                                 // the mouse wheel over space (not over a window: it scrolls the window)
            if (wheel != 0 && !(plus || minus || zero))
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null && es.IsPointerOverGameObject())
                    return;
                plus = wheel > 0;
                minus = wheel < 0;
            }
            if (!(plus || minus || zero))
                return;
            if (Zoom.Typing())
            {
                Zoom.Log?.LogInfo("zoom: key ignored (a text field has the focus)");
                return;
            }
            Zoom.Step(zero ? 0 : plus ? 1 : -1);
            Zoom.Pick();                                           // at once: the labels placed later this frame already use it
        }
        catch (Exception e)
        {
            Zoom.Log?.LogWarning("zoom keys: " + e);
        }
    }

    void LateUpdate()
    {
        try
        {
            Zoom.Pick();
        }
        catch (Exception e)
        {
            Zoom.Log?.LogWarning("zoom: " + e.Message);
        }
    }
}
