// What the client spends its frames on with hundreds of ships in view (2026-12-09, user: "60+ fps with all the bots"). Live-check parts
// (LiveCheck.cs, only when named): "census" counts the scene's objects by kind (renderers, particles, animators, texts, canvases, lights,
// behaviours; how many are on and visible, by the name of their root object) and the graphics settings; "toggles" switches one kind off
// for "toggle_sec" seconds at a time ("cats", comma-separated) and logs the frame rate of that window and of a baseline window after it;
// everything is switched back on after each window. Nothing here runs in a normal game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenOrbit;

static class FpsProbe
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static readonly List<Action> back = new();
    public const string CATS = "particles,psim,animators,lines,meshes,sprites,worldtext,uitext,canvases,lights,audio";

    static string Root(Transform t)
    {
        string n = t != null && t.root != null ? t.root.name : "?";
        var sb = new StringBuilder(n.Length);
        foreach (char c in n)
            if (!char.IsDigit(c))
                sb.Append(c);
        return sb.ToString();
    }

    static void Kind<T>(StringBuilder sb, string name, Func<T, bool> on, Func<T, bool> visible = null, Func<T, int> extra = null,
                        string extraName = null) where T : Component
    {
        int all = 0, act = 0, vis = 0, sum = 0;
        var roots = new Dictionary<string, int>();
        foreach (var x in UnityEngine.Object.FindObjectsOfType<T>())
        {
            all++;
            bool o;
            try { o = on(x); } catch { o = false; }
            if (!o)
                continue;
            act++;
            try
            {
                if (visible != null && visible(x))
                    vis++;
                if (extra != null)
                    sum += extra(x);
            }
            catch
            {
            }
            string r = Root(x.transform);
            roots[r] = roots.TryGetValue(r, out var k) ? k + 1 : 1;
        }
        sb.Append($"\n  {name}: {all} found, {act} on" + (visible != null ? $", {vis} visible" : "") + (extra != null ? $", {extraName} {sum}" : "")
                  + "; roots: " + string.Join(", ", roots.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key} {kv.Value}")));
    }

    public static string Census()
    {
        var sb = new StringBuilder();
        void Part(string name, Action a)
        {
            try { a(); }
            catch (Exception e) { sb.Append($"\n  {name}: failed ({e.GetType().Name}: {e.Message})"); }
        }
        Part("settings", () => Settings(sb));
        Part("cameras", () =>
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
                sb.Append($"\n  camera '{c.name}' on {c.enabled} depth {c.depth} mask {c.cullingMask} clear {c.clearFlags} far {c.farClipPlane:0} ortho {c.orthographic}");
        });
        Part("MeshRenderer", () => Kind<MeshRenderer>(sb, "MeshRenderer", x => x.enabled, x => x.isVisible));
        Part("SkinnedMeshRenderer", () => Kind<SkinnedMeshRenderer>(sb, "SkinnedMeshRenderer", x => x.enabled, x => x.isVisible));
        Part("SpriteRenderer", () => Kind<SpriteRenderer>(sb, "SpriteRenderer", x => x.enabled, x => x.isVisible));
        Part("ParticleSystemRenderer", () => Kind<ParticleSystemRenderer>(sb, "ParticleSystemRenderer", x => x.enabled, x => x.isVisible));
        Part("ParticleSystem", () => Kind<ParticleSystem>(sb, "ParticleSystem (playing)", x => x.isPlaying, null, x => x.particleCount, "particles"));
        Part("Animator", () => Kind<Animator>(sb, "Animator (visible = culls itself)", x => x.enabled, x => x.cullingMode != AnimatorCullingMode.AlwaysAnimate));
        Part("Canvas", () => Kind<Canvas>(sb, "Canvas (visible = world space)", x => x.enabled, x => x.renderMode == RenderMode.WorldSpace));
        Part("TextMeshProUGUI", () => Kind<TextMeshProUGUI>(sb, "TextMeshProUGUI", x => x.enabled));
        Part("Image", () => Kind<UnityEngine.UI.Image>(sb, "UI Image", x => x.enabled));
        Part("Light", () => Kind<Light>(sb, "Light (visible = not directional)", x => x.enabled, x => x.type != LightType.Directional));
        Part("Collider2D", () => Kind<Collider2D>(sb, "Collider2D", x => x.enabled));
        Part("behaviours", () => Behaviours(sb));
        Part("on screen", () => OnScreenCensus(sb));
        return sb.ToString();
    }

    /// <summary>Whether a world point is on the main camera's screen (margin: share of the screen around it).</summary>
    public static bool OnScreen(Camera cam, Vector3 world, float margin = 0.15f)
    {
        var v = cam.WorldToViewportPoint(world);
        return v.x > -margin && v.x < 1 + margin && v.y > -margin && v.y < 1 + margin;
    }

    /// <summary>Whether a UI element (a ship's label) is on the screen, through its canvas's camera.</summary>
    public static bool LabelOnScreen(Transform t, float margin = 0.15f)
    {
        var canvas = t.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.rootCanvas.worldCamera;
        var p = RectTransformUtility.WorldToScreenPoint(cam, t.position);
        float mx = Screen.width * margin, my = Screen.height * margin;
        return p.x > -mx && p.x < Screen.width + mx && p.y > -my && p.y < Screen.height + my;
    }

    static void OnScreenCensus(StringBuilder sb)
    {
        var cam = Camera.main;
        sb.Append(FormattableString.Invariant($"\n  main camera ortho size {cam.orthographicSize:0.#} aspect {cam.aspect:0.##} at {cam.transform.position}"));
        int sOn = 0, sOff = 0, aOn = 0, aOff = 0, lOn = 0, lOff = 0;
        foreach (var r in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
            if (r.enabled) { if (OnScreen(cam, r.bounds.center)) sOn++; else sOff++; }
        foreach (var a in UnityEngine.Object.FindObjectsOfType<Animator>())
            if (a.enabled) { if (OnScreen(cam, a.transform.position)) aOn++; else aOff++; }
        foreach (var b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
        {
            if (!b.enabled || b.GetIl2CppType().Name != "UnitInfoBind")
                continue;
            if (LabelOnScreen(b.transform)) lOn++; else lOff++;
        }
        sb.Append($"\n  on / off screen: sprites {sOn} / {sOff}, animators {aOn} / {aOff}, ship labels (UnitInfoBind) {lOn} / {lOff}");
        foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
        {
            int graphics = 0, labels = 0, texts = 0;
            try
            {
                graphics = c.GetComponentsInChildren<UnityEngine.UI.Graphic>(false).Length;
                texts = c.GetComponentsInChildren<TextMeshProUGUI>(false).Length;
                foreach (var b in c.GetComponentsInChildren<MonoBehaviour>(false))
                    if (b.GetIl2CppType().Name == "UnitInfoBind")
                        labels++;
            }
            catch
            {
            }
            string path = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
            sb.Append($"\n  canvas '{path}' {c.renderMode} camera {(c.worldCamera != null ? c.worldCamera.name : "-")} root {c.isRootCanvas} order {c.sortingOrder} on {c.enabled} pixelPerfect {c.pixelPerfect}: graphics {graphics}, texts {texts}, ship labels {labels}");
        }
        int shown = 0;
        foreach (var b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
        {
            if (!b.enabled || b.GetIl2CppType().Name != "UnitInfoBind" || shown >= 3)
                continue;
            shown++;
            var canvas = b.transform.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            sb.Append(FormattableString.Invariant($"\n  label '{b.name}' parent '{(b.transform.parent != null ? b.transform.parent.name : "-")}' pos {b.transform.position} canvas '{(canvas != null ? canvas.name : "-")}' root '{(root != null ? root.name : "-")}' {(root != null ? root.renderMode.ToString() : "")} camera {(root != null && root.worldCamera != null ? root.worldCamera.name : "-")}"));
        }
    }

    static void Behaviours(StringBuilder sb)
    {
        var types = new Dictionary<string, int>();
        int behaviours = 0;
        foreach (var b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
        {
            if (!b.enabled)
                continue;
            behaviours++;
            string n;
            try { n = b.GetIl2CppType().Name; } catch { n = "?"; }
            types[n] = types.TryGetValue(n, out var k) ? k + 1 : 1;
        }
        sb.Append($"\n  MonoBehaviour on: {behaviours}; types: " + string.Join(", ", types.OrderByDescending(kv => kv.Value).Take(40).Select(kv => $"{kv.Key} {kv.Value}")));
        sb.Append($"\n  active GameObjects: {UnityEngine.Object.FindObjectsOfType<Transform>().Count}");
    }

    static void Settings(StringBuilder sb)
    {
        int q = QualitySettings.GetQualityLevel();
        string qn = "?";
        try { var names = QualitySettings.names; if (q >= 0 && q < names.Length) qn = names[q]; } catch { }
        sb.Append(FormattableString.Invariant(
            $"screen {Screen.width}x{Screen.height}, vSync {QualitySettings.vSyncCount}, targetFrameRate {Application.targetFrameRate}, quality {q} '{qn}', AA {QualitySettings.antiAliasing}, shadows {QualitySettings.shadows}, pixel lights {QualitySettings.pixelLightCount}, lodBias {QualitySettings.lodBias}, soft particles {QualitySettings.softParticles}, device {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}, instancing {SystemInfo.supportsInstancing}, cpu {SystemInfo.processorCount}, unity {Application.unityVersion}"));
        try { sb.Append($", pipeline {(GraphicsSettings.renderPipelineAsset != null ? GraphicsSettings.renderPipelineAsset.name : "built-in")}, SRP batcher {GraphicsSettings.useScriptableRenderPipelineBatching}"); } catch { sb.Append(", pipeline ?"); }
    }

    static int Each<T>(Func<T, bool> off, Action<T> undo) where T : Component
    {
        int n = 0;
        foreach (var x in UnityEngine.Object.FindObjectsOfType<T>())
        {
            try
            {
                if (!off(x))
                    continue;
                var y = x;
                back.Add(() => { try { if (y != null) undo(y); } catch { } });
                n++;
            }
            catch
            {
            }
        }
        return n;
    }

    /// <summary>One kind of object off (On puts it back) -> how many were switched off.</summary>
    public static int Off(string cat)
    {
        On();
        switch (cat)
        {
            case "particles":
                return Each<ParticleSystemRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "psim":
                return Each<ParticleSystem>(x => { if (!x.isPlaying) return false; x.Pause(false); return true; }, x => x.Play(false));
            case "animators":
                return Each<Animator>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "lines":
                return Each<LineRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true)
                     + Each<TrailRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "meshes":
                return Each<MeshRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true)
                     + Each<SkinnedMeshRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "sprites":
                return Each<SpriteRenderer>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "worldtext":
                return Each<TextMeshPro>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "uitext":
                return Each<TextMeshProUGUI>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "canvases":
                return Each<Canvas>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "lights":
                return Each<Light>(x => { if (!x.enabled) return false; x.enabled = false; return true; }, x => x.enabled = true);
            case "audio":
                return Each<AudioSource>(x => { if (x.mute) return false; x.mute = true; return true; }, x => x.mute = false);
        }
        if (cat == "offanim" || cat == "offsprites" || cat == "offlabels")      // only what is off the screen (nothing a player sees changes)
        {
            var cam = Camera.main;
            if (cat == "offanim")
                return Each<Animator>(x => { if (!x.enabled || OnScreen(cam, x.transform.position)) return false; x.enabled = false; return true; },
                                      x => x.enabled = true);
            if (cat == "offsprites")
                return Each<SpriteRenderer>(x => { if (!x.enabled || OnScreen(cam, x.bounds.center)) return false; x.enabled = false; return true; },
                                            x => x.enabled = true);
            return Each<MonoBehaviour>(x =>
            {
                if (!x.enabled || x.GetIl2CppType().Name != "UnitInfoBind" || LabelOnScreen(x.transform))
                    return false;
                x.gameObject.SetActive(false);
                return true;
            }, x => x.gameObject.SetActive(true));
        }
        if (cat == "nopixel")                           // every canvas without pixel snapping (moving labels re-snap each frame)
        {
            int n = 0;
            foreach (var cv in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (!cv.pixelPerfect)
                    continue;
                var c1 = cv;
                c1.pixelPerfect = false;
                back.Add(() => { try { if (c1 != null) c1.pixelPerfect = true; } catch { } });
                n++;
            }
            return n;
        }
        if (cat == "nocull")                            // the crowd culling (CrowdCull.cs) paused: its hidden ships and labels back on
        {
            CrowdCull.Paused = true;
            back.Add(() => CrowdCull.Paused = false);
            return 1;
        }
        if (cat == "noamb")                             // (2026-12-12) the background ships and battles (BgAmbience.cs) paused: nothing drawn,
        {                                               // nothing runs
            BgAmbience.Paused = true;
            back.Add(() => BgAmbience.Paused = false);
            return 1;
        }
        if (cat == "nestlabels")                        // every ship label (child of Global/UnitInfoRoot) its own nested canvas: batched apart
        {
            int n = 0;
            foreach (var cv in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (cv.name != "UnitInfoRoot")
                    continue;
                var root = cv.transform;
                for (int i = 0; i < root.childCount; i++)
                {
                    var go = root.GetChild(i).gameObject;
                    if (go.GetComponent<Canvas>() != null)
                        continue;
                    var added = go.AddComponent<Canvas>();
                    back.Add(() => { try { if (added != null) UnityEngine.Object.Destroy(added); } catch { } });
                    n++;
                }
            }
            return n;
        }
        if (cat == "offships" || cat == "offall")       // the ship objects (children of ShipRoot) off the screen inactive; offall: + labels, animators
        {
            var cam = Camera.main;
            int n = 0;
            foreach (var b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            {
                try
                {
                    if (!b.enabled || b.GetIl2CppType().Name != "UnitInfoBind" || OnScreen(cam, b.transform.position, 0.25f))
                        continue;
                    var go = b.gameObject;
                    if (!go.activeSelf)
                        continue;
                    go.SetActive(false);
                    hiddenShips.Add(go);
                    back.Add(() => { try { if (go != null) go.SetActive(true); } catch { } });
                    n++;
                }
                catch
                {
                }
            }
            if (cat == "offall")
            {
                var keep = new List<Action>(back);
                back.Clear();
                n += Off("offinfo");
                var a = new List<Action>(back);
                back.Clear();
                n += Off("offanim");
                back.AddRange(keep);
                back.AddRange(a);
            }
            return n;
        }
        if (cat == "offinfo")                           // the ship labels (children of Global/UnitInfoRoot) off the screen hidden
        {
            Camera ui = null;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
                if (c.name == "UICamera")
                    ui = c;
            int n = 0;
            foreach (var cv in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (cv.name != "UnitInfoRoot")
                    continue;
                var root = cv.transform;
                for (int i = 0; i < root.childCount; i++)
                {
                    var t = root.GetChild(i);
                    if (!t.gameObject.activeSelf)
                        continue;
                    var p = RectTransformUtility.WorldToScreenPoint(ui, t.position);
                    if (p.x > -200 && p.x < Screen.width + 200 && p.y > -200 && p.y < Screen.height + 200)
                        continue;
                    var go = t.gameObject;
                    go.SetActive(false);
                    back.Add(() => { try { if (go != null) go.SetActive(true); } catch { } });
                    n++;
                }
            }
            return n;
        }
        if (cat.StartsWith("canvas:"))                  // "canvas:<name>": one canvas off (the census lists their names)
        {
            string name = cat.Substring(7);
            return Each<Canvas>(x => { if (!x.enabled || x.name != name) return false; x.enabled = false; return true; }, x => x.enabled = true);
        }
        if (cat.StartsWith("type:"))                    // "type:<behaviour type name>": that client script switched off
        {
            string t = cat.Substring(5);
            return Each<MonoBehaviour>(x =>
            {
                if (!x.enabled || x.GetIl2CppType().Name != t)
                    return false;
                x.enabled = false;
                return true;
            }, x => x.enabled = true);
        }
        if (cat.StartsWith("root:"))                    // "root:<root name without digits>": that hierarchy's renderers off
        {
            string r = cat.Substring(5);
            return Each<Renderer>(x => { if (!x.enabled || Root(x.transform) != r) return false; x.enabled = false; return true; }, x => x.enabled = true);
        }
        return 0;
    }

    /// <summary>The client's unit for a ship object named ShipBase_2D_&lt;id&gt; (null if none).</summary>
    public static DarkOrbit.Unit UnitOf(GameObject go)
    {
        string n = go.name;
        int i = n.LastIndexOf('_');
        if (i < 0 || !long.TryParse(n.Substring(i + 1), out long id))
            return null;
        var zone = DarkOrbit.Game.ZoneScene;
        var uc = zone != null ? DarkOrbit.UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
        return uc != null ? DarkOrbit.UnitComponentSystem.Get(uc, id.ToString()) : null;     // the client keys its units by the id's text
    }

    /// <summary>Which object is a unit's GameObject: the ShipRoot child itself (ShipBase_2D_<id>) or another one; the selected target's
    /// object; inactive ShipRoot children without a unit (the client's pool?). For CrowdCull's "is this still the unit's ship" check.</summary>
    public static string UnitObjects()
    {
        var sb = new StringBuilder();
        var root = GameObject.Find("ShipRoot");
        if (root == null)
            return "no ShipRoot";
        var t = root.transform;
        int n = t.childCount, same = 0, other = 0, none = 0, inactive = 0, inactiveNone = 0;
        var samples = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            var go = t.GetChild(i).gameObject;
            if (!go.activeSelf)
                inactive++;
            DarkOrbit.Unit u = null;
            try { u = UnitOf(go); } catch { }
            if (u == null)
            {
                none++;
                if (!go.activeSelf)
                    inactiveNone++;
                if (samples.Length < 600)
                    samples.Append($" [no unit: {go.name} active {go.activeSelf}]");
                continue;
            }
            GameObject ug = null;
            try { ug = u.GameObject; } catch { }
            if (ug != null && ug.Pointer == go.Pointer)
                same++;
            else
            {
                other++;
                if (samples.Length < 600)
                    samples.Append($" [{go.name}: unit object {(ug != null ? ug.name + " parent " + (ug.transform.parent != null ? ug.transform.parent.name : "-") : "null")}]");
            }
        }
        string target = "none";
        try
        {
            var tu = (DarkOrbit.UnitHelper.Target as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)?.TryCast<DarkOrbit.Unit>();
            var tg = tu != null ? tu.GameObject : null;
            target = tg != null ? tg.name + " parent " + (tg.transform.parent != null ? tg.transform.parent.name : "-") : (tu != null ? "unit without object" : "none");
        }
        catch (Exception e) { target = "error " + e.Message; }
        sb.Append($"{n} ShipRoot children ({inactive} inactive): unit object is the child {same}, another object {other}, no unit {none} ({inactiveNone} of them inactive); target {target};{samples}");
        return sb.ToString();
    }

    /// <summary>Do the switched-off ship objects keep their place while inactive: their transform against the client's unit position.</summary>
    public static string Stale()
    {
        int n = 0, far = 0;
        double sum = 0, max = 0;
        var sample = new StringBuilder();
        foreach (var a in hiddenShips)
        {
            try
            {
                if (a == null)
                    continue;
                var u = UnitOf(a);
                if (u == null)
                    continue;
                var p = u.GetPosition();
                double d = Vector2.Distance(new Vector2(a.transform.position.x, a.transform.position.y), new Vector2(p.x, p.y));
                n++;
                sum += d;
                max = Math.Max(max, d);
                if (d > 50)
                    far++;
                if (n <= 3)
                    sample.Append(FormattableString.Invariant($" [{a.name} object {a.transform.position} unit {p} real {u.RealPosition}]"));
            }
            catch (Exception e)
            {
                sample.Append(" !" + e.GetType().Name);
            }
        }
        return FormattableString.Invariant($"{n} inactive ships: object vs unit position mean {(n > 0 ? sum / n : 0):0.#}, max {max:0.#}, over 50 units {far};{sample}");
    }

    static readonly List<GameObject> hiddenShips = new();

    public static void On()
    {
        hiddenShips.Clear();
        foreach (var a in back)
            a();
        back.Clear();
    }

    /// <summary>The frame rate of one measured window into the log -> its average fps.</summary>
    public static double Window(string name, List<float> frames)
    {
        var ms = (frames ?? new List<float>()).Select(f => f * 1000.0).OrderBy(x => x).ToList();
        double total = ms.Sum() / 1000.0;
        double Q(double qq) => ms.Count == 0 ? 0 : ms[Math.Min(ms.Count - 1, (int)(qq * ms.Count))];
        double fps = total > 0 ? ms.Count / total : 0;
        Log?.LogInfo(FormattableString.Invariant($"live check: window {name}: {ms.Count} frames, {fps:0.0} fps, median {Q(0.5):0.0} ms, p95 {Q(0.95):0.0} ms, max {(ms.Count > 0 ? ms[ms.Count - 1] : 0):0.0} ms"));
        return fps;
    }
}
