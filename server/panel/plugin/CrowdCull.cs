// Ships far off the screen switched off while a big crowd is around (2026-12-09, user: "60+ fps with all the bots"). The client keeps
// every ship it knows about (the server's view range: 5,400 units with "view range x3") alive in full: sprites, drones, animations,
// effects and its label in Global/UnitInfoRoot. With 500 bot ships packed around the Spaceball that was ~450 ships and ~1,300 label
// elements for the ~70 ships on the screen; the main thread was the limit (Unity's own work 56% and the game's code 33% of it, the
// render thread and the GPU idled), ~31 fps. With more than CROWD ship objects, the ones beyond the screen (MARGIN of it around, at least
// MIN_UNITS) are made inactive and the labels beyond the screen hidden; they come back as they near the screen (live: ~31 -> ~46 fps, the
// labels the largest part). The client keeps moving inactive ship objects (it sets their transforms itself: checked live, 0.9 units off
// the unit's position after 8 s inactive), so they come back in the right place. Only objects this component switched off are switched on
// again (the client's own hidden ones stay hidden), and only while it keeps the name it had: the client renames a ship object it gives
// back to its pool (ShipComponentSystem.ReleaseShip -> AAObjectPool.Release, which also moves it out of ShipRoot), so an object taken out
// again for another ship is left to the client. The selected target is never switched off. Few ships (normal play): nothing changes.
// (2026-12-13, freeze audit) Every 4th frame one pass went over all ShipRoot children and all labels at once (GetChild, gameObject,
// position, activeSelf: four il2cpp calls each, 1,000-2,000 children in the packed scene, 2-4 ms in that frame: a saw-tooth of frame
// times, and ~5k il2cpp allocations a pass). Now each frame looks at a quarter of the ship objects (each one still every 4th frame, the
// same test against that frame's view) and an eighth of the labels (each every 8th frame: the labels' margin is a quarter of the screen,
// far more than a ship crosses in 8 frames); the children are kept by pointer with their Transform and GameObject wrappers (no new
// wrapper or GC handle each look), the position is read without a boxed result, and activeSelf only where the answer can change what
// happens (an object near the view that this component did not switch off is left alone either way).
// (2026-12-13, benchmark review) Three fixes:
//   * the view was measured with the camera's orthographicSize, which is the client's own value: the zoom (Zoom.cs) works through the
//     camera's projection matrix, so zoomed out past ~x1.25 (the margin) ships near the screen's edges were switched off while on the
//     screen. The view is now read from the projection matrix itself (orthographic: half height 1 / m11, half width 1 / m00), which holds
//     the zoom and anything else that changes the view; orthographicSize x Zoom.factor only if the matrix cannot be read;
//   * when the camera turned perspective (3D view) the pass stopped where it was: ships and labels it had switched off stayed off. Now
//     they are switched on again (the same checks as the live check's pause) and nothing is culled while the camera is perspective;
//   * the tables kept objects the client had taken back (a released ship object given to another ship, a label the client switched on
//     itself): 419 ship objects and 442 labels after leaving the 4-4 crowd, and with entries left the pass ran every frame on a quiet map.
//     The minute's clean-up now also lets go of objects that are active again or (ships) renamed by the client.
// (2026-12-13, live benchmark) A hidden label never came back: the client moves a label only while it is active
//   (UnitDataComponentSystem.Update returns at once when the label object, UnitDataComponent.Obj, is inactive), so a label hidden beyond
//   the screen stayed where it was hidden, and tested by its own place it stayed hidden when its ship came on the screen: in a crowd the
//   ships that had once been off the screen flew without names (live: zoomed out x3 only the labels of the middle third were left, and
//   at x1 most labels around a moving ship were gone; with the cull paused all came back). Since 2026-12-09. Now a label is tested by
//   its unit's place in the world, the same test as the ships: the label's UnitInfoBind -> its Unit -> Unit.Position (the WrapVector3
//   behind it), read straight from the client's objects (no wrapper, no il2cpp call; the field offsets come from IL2CPP once). A label
//   without a unit, or with the offsets unknown, is never hidden. The UI camera is no longer needed.
// (2026-12-13, live check of that build) No label was hidden at all: UnitInfoBind is not on the labels but on the world objects (ships,
//   cargo boxes, portals: its Unit is that object's unit), so no label found one (live, the packed 4-4 crowd: "last round 0 with a unit /
//   227 without") and only ship objects were switched off (zoomed out x3: 43-46 fps with the cull, 40-45 paused; x1 with the hero flying
//   through the crowd 40-44 vs 37-41). Now each label goes with its ship: the ship object's UnitInfoBind -> Unit -> its UnitDataComponent
//   .Obj (the label under UnitInfoRoot), looked up once per ship object (at most LOOKUPS a frame; again when the client gives the object
//   to another unit, seen by the Unit read straight from the UnitInfoBind), and the label is hidden and shown in the ship pass with the
//   ship's own test (each every 4th frame; the client keeps moving inactive ship objects). Labels of units without a ship object under
//   ShipRoot (stations, portals, the hero's pet ...) are never hidden; nor is any label while the offsets are unknown.
// (2026-12-20, micro-freezes when bots fly in) The pass also keeps the main camera's view for LabelDefer.cs (ViewNow: every frame while
//   the camera is orthographic, crowd or not) and runs its pump after the pass (labels held back far off the screen laid out as they near).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using DarkOrbit;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace OpenOrbit;

public class CrowdCull : MonoBehaviour
{
    public CrowdCull(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const int CROWD = 60;                       // ship objects under ShipRoot at which culling starts (below it nothing is touched)
    const float MARGIN = 0.25f;                 // the share of the screen around it that still counts as on it
    const float MIN_UNITS = 300f;               // and at least this many map units
    const int EVERY = 4;                        // frames in which every ship object is looked at once (a quarter of them each frame)
    const int LOOKUPS = 16;                     // label look-ups a frame at most (il2cpp calls: a new crowd's labels over ~30 frames)
    readonly Dictionary<IntPtr, GameObject> ships = new();   // GameObject pointer -> ship object this component made inactive
    readonly Dictionary<IntPtr, string> names = new();       // GameObject pointer -> its name then
    readonly Dictionary<IntPtr, GameObject> labels = new();  // GameObject pointer -> label object this component hid
    readonly Children shipKids = new();
    Transform shipRoot, labelRoot, camT;
    Camera cam;
    bool camOrtho;
    IntPtr target;                              // the selected unit's ship object (looked up every EVERY frames, as the old pass did)
    int frame, culled, logged, shipCursor, released, budget;
    int withLabel, withoutLabel;                // the last full round over the ship objects: with their label found / without (LiveCheck)
    int withNow, withoutNow;
    float nextFind, nextReport;
    string viewFrom = "not measured yet";       // where the view's size came from (LiveCheck)
    static CrowdCull Instance;
    // (2026-12-20) the main camera's view as last measured (map units: centre, half width / height) and the frame it was measured in
    static float viewCx, viewCy, viewHw, viewHh;
    static int viewFrame = int.MinValue;

    // the view of this frame or the last one (orthographic camera, culling not paused); false: not known (LabelDefer holds nothing back)
    internal static bool ViewNow(out float cx, out float cy, out float hw, out float hh)
    {
        cx = viewCx;
        cy = viewCy;
        hw = viewHw;
        hh = viewHh;
        var c = Instance;
        return c is not null && !Paused && c.frame - viewFrame <= 2 && hw > 0f && hh > 0f;
    }

    void Awake() => Instance = this;

    // a root's children as this component knows them: Transform pointer -> the wrappers (kept: the client's objects are looked at by
    // pointer, and a kept wrapper's address cannot be taken by a new object)
    sealed class Child
    {
        public Transform t;
        public GameObject go;
        public IntPtr goPtr;
        public int seen;                        // the round in which it was last looked at
        // ship objects: the unit's label (its UnitDataComponent.Obj under UnitInfoRoot), found through the object's UnitInfoBind
        public UnitInfoBind bind;               // the ship object's binding to its unit (looked up once; null: none)
        public bool looked;                     // bind was looked up
        public IntPtr unit;                     // the unit the label was looked up for (UnitInfoBind.Unit read straight)
        public GameObject label;                // that unit's label object (null: none found yet)
        public IntPtr labelPtr;
        public int retry;                       // the round from which a missing label is looked up again
    }

    // ---- a ship object's unit, read straight from the client's objects: UnitInfoBind.Unit; for the live check also the unit's place:
    // Unit._position (the WrapVector3 behind Unit.Position, which returns its Value) -> Value (x, y, z). The offsets come from IL2CPP once
    // (Il2CppInterop keeps each field's IL2CPP handle in the wrapper's static NativeFieldInfoPtr_<name>); 0: unknown, the labels are then
    // never hidden.
    static int offUnit = -1, offPos, offVal;
    static string offsetsSaid = "not looked up yet";

    static bool Offsets()
    {
        if (offUnit >= 0)
            return offUnit > 0;
        offUnit = 0;
        try
        {
            int a = FieldOffset(typeof(UnitInfoBind), "Unit"), b = FieldOffset(typeof(Unit), "_position"), c = FieldOffset(typeof(WrapVector3), "Value");
            if (a >= 8 && b >= 8 && c >= 8 && a % IntPtr.Size == 0 && b % IntPtr.Size == 0)
            {
                offPos = b;
                offVal = c;
                offUnit = a;
                offsetsSaid = $"UnitInfoBind.Unit +0x{a:x}, Unit._position +0x{b:x}, WrapVector3.Value +0x{c:x}";
            }
            else
                offsetsSaid = $"unexpected offsets {a} / {b} / {c}: labels are not hidden";
        }
        catch (Exception e)
        {
            offsetsSaid = "offsets unknown (" + e.Message + "): labels are not hidden";
        }
        Log?.LogInfo("crowd cull: labels by their unit's place: " + offsetsSaid);
        return offUnit > 0;
    }

    static int FieldOffset(Type t, string field)
    {
        var f = t.GetField("NativeFieldInfoPtr_" + field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        IntPtr p = f != null && f.FieldType == typeof(IntPtr) ? (IntPtr)f.GetValue(null) : IntPtr.Zero;
        return p != IntPtr.Zero ? (int)IL2CPP.il2cpp_field_get_offset(p) : 0;
    }

    // the unit a ship object shows now (zero: none, or the offsets unknown). The read holds: the kept wrapper keeps the UnitInfoBind's
    // IL2CPP object alive (also when the client destroys the game object), and the IL2CPP GC does not move objects.
    static IntPtr UnitNow(Child ch)
    {
        var b = ch.bind;
        if (offUnit <= 0 || b is null)
            return IntPtr.Zero;
        IntPtr o = b.Pointer;                           // the IL2CPP object (one GC handle lookup)
        return o == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(o, offUnit);
    }

    // a unit's place (map units, the main camera's space) for the live check's sample; u: just read from its UnitInfoBind (which holds it)
    static bool UnitPlace(IntPtr u, out float x, out float y)
    {
        x = y = 0f;
        if (offUnit <= 0 || u == IntPtr.Zero)
            return false;
        IntPtr w = Marshal.ReadIntPtr(u, offPos);
        if (w == IntPtr.Zero)
            return false;
        x = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(w, offVal));
        y = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(w, offVal + 4));
        return !float.IsNaN(x) && !float.IsNaN(y) && !float.IsInfinity(x) && !float.IsInfinity(y);
    }

    sealed class Children
    {
        public readonly Dictionary<IntPtr, Child> byPtr = new();
        public int round;                       // full rounds over the root's children

        public Child Of(Transform t)
        {
            IntPtr p = t.Pointer;                       // a GC handle lookup (native): once
            if (!byPtr.TryGetValue(p, out var c))
            {
                var go = t.gameObject;
                byPtr[p] = c = new Child { t = t, go = go, goPtr = go.Pointer };
            }
            c.seen = round;
            return c;
        }

        // a round is over; every 16th: children not looked at in the last two rounds left the root (or were destroyed) and are let go
        public void EndRound()
        {
            if (++round % 16 != 0)
                return;
            List<IntPtr> gone = null;
            foreach (var kv in byPtr)
                if (round - kv.Value.seen > 2)
                    (gone ??= new List<IntPtr>()).Add(kv.Key);
            if (gone != null)
                foreach (var p in gone)
                    byPtr.Remove(p);
        }
    }

    // Unity's == null without an il2cpp call: a missing wrapper or a destroyed object (its native pointer cleared)
    static bool Alive(UnityEngine.Object o) => o is not null && o.m_CachedPtr != IntPtr.Zero;    // `is not null`: no user operator

    void LateUpdate()
    {
        frame++;
        try
        {
            Pass();
        }
        catch (Exception e)
        {
            if (logged++ < 3)
                Log?.LogWarning("crowd cull: " + e.Message);
        }
        LabelDefer.Pump();                              // (2026-12-20) held labels whose ship came near (LabelDefer.cs; catches its own errors)
        GlyphWarm.Pump();                               // (2026-12-20) new name letters into the font atlases, before the frame is drawn (GlyphWarm.cs)
    }

    void Find(float now)
    {
        nextFind = now + 2f;
        if (!Alive(shipRoot))
        {
            var go = GameObject.Find("ShipRoot");
            shipRoot = go != null ? go.transform : null;
        }
        if (!Alive(labelRoot))
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c.name == "UnitInfoRoot")
                    labelRoot = c.transform;
        }
    }

    internal static bool Paused;                // the live check's "nocull" (FpsProbe): everything back on, no culling meanwhile

    void Pass()
    {
        if (Paused)
        {
            if (ships.Count == 0 && labels.Count == 0)
                return;
            foreach (var go in ships.Values)
                if (go != null && !go.activeSelf)
                    go.SetActive(true);
            foreach (var go in labels.Values)
                if (go != null && !go.activeSelf)
                    go.SetActive(true);
            ships.Clear();
            names.Clear();
            labels.Clear();
            return;
        }
        float now = HudKit.Now();                       // the managed clock (Time.unscaledTime: an il2cpp invoke and a boxed float)
        if ((!Alive(shipRoot) || !Alive(labelRoot)) && now >= nextFind)
            Find(now);
        // the main camera and the selected unit: looked up every EVERY frames as the old pass did (the camera at once when it went)
        bool look = frame % EVERY == 0;
        if (look || !Alive(cam))
        {
            var c = Camera.main;                        // a live camera or none
            if (c is null)
            {
                cam = null;
                return;
            }
            if (cam is null || c.Pointer != cam.Pointer)
            {
                cam = c;
                camT = c.transform;
            }
            camOrtho = c.orthographic;
        }
        if (Alive(cam) && !camOrtho)
        {
            // 3D view: nothing is culled (the test below is for an orthographic view along z); what was switched off comes back
            if (ships.Count > 0 || labels.Count > 0)
                RestoreAll("the camera is perspective (3D view)");
            return;
        }
        if (Alive(cam) && Alive(camT))
        {
            // (2026-12-20) the view for LabelDefer, every frame (two il2cpp calls), also without a crowd
            camT.get_position_Injected(out var cv);
            View(out viewHw, out viewHh);
            viewCx = cv.x;
            viewCy = cv.y;
            viewFrame = frame;
        }
        if (!Alive(cam) || !Alive(shipRoot))
            return;
        int count = shipRoot.childCount;
        if (count < CROWD && ships.Count == 0 && labels.Count == 0)
        {
            if (shipKids.byPtr.Count > 0)
                shipKids.byPtr.Clear();                 // no crowd: the kept wrappers are let go
            return;
        }
        bool crowd = count >= CROWD;
        if (look)
        {
            IntPtr was = target;
            target = IntPtr.Zero;
            try
            {
                var tu = (UnitHelper.Target as Il2CppObjectBase)?.TryCast<Unit>();
                var tg = tu != null ? tu.GameObject : null;
                target = tg != null ? tg.Pointer : IntPtr.Zero;
            }
            catch
            {
            }
            // a newly selected ship this component had switched off comes back at once (the old pass looked at all ships in this frame)
            if (target != was && target != IntPtr.Zero && ships.TryGetValue(target, out var tgo) && Alive(tgo) && !tgo.activeSelf)
                Restore(target, tgo);
        }
        // the main camera's view in map units (orthographic, looking along z), from the projection matrix: it holds the zoom (measured
        // above in this frame)
        float hw = viewHw, hh = viewHh;
        float mx = Math.Max(hw * MARGIN, MIN_UNITS), my = Math.Max(hh * MARGIN, MIN_UNITS);
        float x0 = viewCx - hw - mx, x1 = viewCx + hw + mx, y0 = viewCy - hh - my, y1 = viewCy + hh + my;
        if (count > 0)
        {
            bool withLabels = Offsets();                // the labels go with their ships (see the header); unknown offsets: never hidden
            budget = LOOKUPS;
            if (shipCursor >= count)
            {
                shipCursor = 0;
                shipKids.EndRound();
                withLabel = withNow;
                withoutLabel = withoutNow;
                withNow = withoutNow = 0;
            }
            int end = Math.Min(count, shipCursor + (count + EVERY - 1) / EVERY);
            for (int i = shipCursor; i < end; i++)
            {
                var ch = shipKids.Of(shipRoot.GetChild(i));
                var go = ch.go;
                ch.t.get_position_Injected(out var p);
                bool near = !crowd || (p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1) || ch.goPtr == target;
                if (near)
                {
                    // only an object this component switched off can come back on (activeSelf read only then)
                    if (ships.Count > 0 && ships.ContainsKey(ch.goPtr) && !go.activeSelf)
                        Restore(ch.goPtr, go);
                }
                else if (go.activeSelf)
                {
                    go.SetActive(false);
                    ships[ch.goPtr] = go;
                    names[ch.goPtr] = go.name;
                    culled++;
                }
                if (withLabels)
                    LabelWith(this, ch, near);
            }
            shipCursor = end;
        }
        if (now >= nextReport)
        {
            nextReport = now + 60f;
            int lost = Prune(ships, shipKids) + PruneLabels();
            if (lost > 0 && released++ < 20)
                Log?.LogInfo($"crowd cull: let go of {lost} objects the client took back (left their root, switched on again or "
                             + $"destroyed); now {ships.Count} ship objects off, {labels.Count} labels hidden");
            if (names.Count > ships.Count)
            {
                var keep = new List<IntPtr>();
                foreach (var k in names.Keys)
                    if (!ships.ContainsKey(k))
                        keep.Add(k);
                foreach (var k in keep)
                    names.Remove(k);
            }
            if (culled > 0)
                Log?.LogInfo($"crowd cull: {count} ship objects, {ships.Count} off the screen inactive, {labels.Count} labels hidden");
            culled = 0;
        }
    }

    // a ship object this component switched off, near again: back on if it still has its name (else the client took it for another ship)
    void Restore(IntPtr p, GameObject go)
    {
        ships.Remove(p);
        if (!names.TryGetValue(p, out string was) || was == go.name)
            go.SetActive(true);
        names.Remove(p);
    }

    // once a minute: objects this component switched off that the client has taken back are let go: destroyed, no longer under their
    // root (a ship object released to the client's pool is moved out of ShipRoot and renamed; the client switches it on itself when it
    // gives it to another ship), or switched on again by someone else. The root's children are known from the passes (kids: seen in the
    // last rounds), so this asks Unity only activeSelf of those still under the root. -> how many were let go
    static int Prune(Dictionary<IntPtr, GameObject> d, Children kids)
    {
        if (d.Count == 0)
            return 0;
        var under = new HashSet<IntPtr>();
        foreach (var c in kids.byPtr.Values)
            under.Add(c.goPtr);
        var gone = new List<IntPtr>();
        foreach (var kv in d)
            if (!Alive(kv.Value) || !under.Contains(kv.Key) || kv.Value.activeSelf)
                gone.Add(kv.Key);
        foreach (var k in gone)
            d.Remove(k);
        return gone.Count;
    }

    // the same for the labels: let go of those destroyed, switched on again by the client, or no longer the label of a ship object under
    // ShipRoot (its unit is gone: the client releases or reuses its label; this component never switches such a label on itself)
    int PruneLabels()
    {
        if (labels.Count == 0)
            return 0;
        var mine = new HashSet<IntPtr>();
        foreach (var c in shipKids.byPtr.Values)
            if (c.labelPtr != IntPtr.Zero)
                mine.Add(c.labelPtr);
        var gone = new List<IntPtr>();
        foreach (var kv in labels)
            if (!Alive(kv.Value) || !mine.Contains(kv.Key) || kv.Value.activeSelf)
                gone.Add(kv.Key);
        foreach (var k in gone)
            labels.Remove(k);
        return gone.Count;
    }

    // a ship object's label goes with it: hidden while the ship is beyond the view, switched on again (only if this component hid it) as
    // it nears. The label is found once per ship object (budget: LOOKUPS il2cpp look-ups a frame) and again when the object shows another unit.
    // (static, with the component passed in: Il2CppInterop registers an injected class's instance methods with IL2CPP and warns at every
    // start about one taking a managed type such as Child)
    static void LabelWith(CrowdCull c, Child ch, bool near)
    {
        if (!ch.looked)
        {
            if (c.budget <= 0)
                return;
            c.budget--;
            ch.looked = true;
            try
            {
                ch.bind = ch.go.GetComponentInChildren<UnitInfoBind>(true);
            }
            catch
            {
                ch.bind = null;
            }
        }
        IntPtr u = UnitNow(ch);
        if (u != ch.unit || (ch.label is null && u != IntPtr.Zero && c.shipKids.round >= ch.retry))
        {
            if (c.budget <= 0)
                return;
            c.budget--;
            LabelOf(c, ch, u);
        }
        var l = ch.label;
        if (l is null)
        {
            c.withoutNow++;
            return;
        }
        c.withNow++;
        if (!Alive(l))
            return;
        var labels = c.labels;
        if (near)
        {
            if (labels.Count > 0 && labels.ContainsKey(ch.labelPtr) && !l.activeSelf)
            {
                labels.Remove(ch.labelPtr);
                l.SetActive(true);
            }
        }
        else if (!labels.ContainsKey(ch.labelPtr) && l.activeSelf)
        {
            l.SetActive(false);
            labels[ch.labelPtr] = l;
        }
    }

    // the label of the unit a ship object shows now (that unit's UnitDataComponent.Obj); a label hidden for the unit it showed before is
    // let go (its unit is gone: the client's again). None found: looked up again in 4 rounds (the client may make it later).
    static void LabelOf(CrowdCull c, Child ch, IntPtr u)
    {
        if (ch.labelPtr != IntPtr.Zero)
            c.labels.Remove(ch.labelPtr);
        ch.unit = u;
        ch.label = null;
        ch.labelPtr = IntPtr.Zero;
        if (u != IntPtr.Zero)
        {
            try
            {
                var obj = new Unit(u).GetComponent<UnitDataComponent>()?.Obj;
                if (Alive(obj))
                {
                    ch.label = obj;
                    ch.labelPtr = obj.Pointer;
                }
            }
            catch
            {
            }
        }
        if (ch.label is null)
            ch.retry = c.shipKids.round + 4;
    }

    // the main camera's half width and height in map units, from its projection matrix: the zoom's matrix when zoomed (Zoom.cs), the
    // client's own otherwise (orthographic: m00 = 1 / half width, m11 = 1 / half height, m33 = 1); orthographicSize x the zoom factor
    // only if the matrix cannot be read
    void View(out float hw, out float hh)
    {
        try
        {
            cam.get_projectionMatrix_Injected(out var m);
            if (m.m33 == 1f && m.m00 != 0f && m.m11 != 0f)
            {
                hw = Math.Abs(1f / m.m00);
                hh = Math.Abs(1f / m.m11);
                if (hw > 0f && hh > 0f && !float.IsInfinity(hw) && !float.IsInfinity(hh) && !float.IsNaN(hw) && !float.IsNaN(hh))
                {
                    viewFrom = "matrix";
                    return;
                }
            }
        }
        catch (Exception e)
        {
            if (logged++ < 3)
                Log?.LogWarning("crowd cull: projection matrix unreadable: " + e.Message);
        }
        float f = Zoom.factor > 0f && !float.IsInfinity(Zoom.factor) ? Zoom.factor : 1f;
        hh = cam.orthographicSize * f;
        hw = hh * cam.aspect;
        viewFrom = "size x zoom";
    }

    // everything this component switched off comes back (the camera turned perspective): ship objects only while they keep their name
    // and are still under ShipRoot (else the client took them for another ship or put them in its pool), labels while still the label of
    // a ship object under ShipRoot
    void RestoreAll(string why)
    {
        int back = 0;
        var underShips = new HashSet<IntPtr>();
        var underLabels = new HashSet<IntPtr>();
        foreach (var c in shipKids.byPtr.Values)
        {
            underShips.Add(c.goPtr);
            if (c.labelPtr != IntPtr.Zero)
                underLabels.Add(c.labelPtr);
        }
        foreach (var kv in ships)
        {
            var go = kv.Value;
            if (!Alive(go) || !underShips.Contains(kv.Key) || go.activeSelf)
                continue;
            if (!names.TryGetValue(kv.Key, out string was) || was == go.name)
            {
                go.SetActive(true);
                back++;
            }
        }
        foreach (var kv in labels)
        {
            var go = kv.Value;
            if (Alive(go) && underLabels.Contains(kv.Key) && !go.activeSelf)
            {
                go.SetActive(true);
                back++;
            }
        }
        ships.Clear();
        names.Clear();
        labels.Clear();
        if (released++ < 20)
            Log?.LogInfo($"crowd cull: {back} objects switched on again: {why}");
    }

    // LiveCheck
    internal static string Report()
    {
        var c = Instance;
        if (c is null)
            return "not running";
        float zf = Zoom.factor;
        int under = 0;
        try
        {
            under = Alive(c.labelRoot) ? c.labelRoot.childCount : 0;
        }
        catch
        {
        }
        return $"view from {c.viewFrom} (zoom x{zf:0.##}), camera {(c.camOrtho ? "orthographic" : "perspective")}, {c.ships.Count} ship objects off, "
               + $"{c.labels.Count} labels hidden, known children {c.shipKids.byPtr.Count} ships / {under} labels under UnitInfoRoot; "
               + $"labels with their ship ({offsetsSaid}; -> UnitDataComponent.Obj): last round {c.withLabel} ship objects with their label / "
               + $"{c.withoutLabel} without; {c.Sample()}; label defer: {LabelDefer.Report()}";
    }

    // LiveCheck: a few ships in the view, their unit's place (read straight, UnitInfoBind -> Unit -> Unit.Position) against the ship
    // object's own place (which the pass tests) and their label; whether the hidden labels' ships are really beyond the view
    string Sample()
    {
        try
        {
            var sb = new System.Text.StringBuilder("sample:");
            int shown = 0, hiddenNear = 0, hiddenFar = 0;
            float x0 = 0, x1 = 0, y0 = 0, y1 = 0;
            bool view = Alive(cam) && Alive(camT);
            if (view)
            {
                camT.get_position_Injected(out var c0);
                View(out float hw, out float hh);
                float mx = Math.Max(hw * MARGIN, MIN_UNITS), my = Math.Max(hh * MARGIN, MIN_UNITS);
                x0 = c0.x - hw - mx; x1 = c0.x + hw + mx; y0 = c0.y - hh - my; y1 = c0.y + hh + my;
            }
            var withShip = new HashSet<IntPtr>();
            int offByOthers = 0, inViewWithLabel = 0;
            foreach (var ch in shipKids.byPtr.Values)
            {
                if (ch.labelPtr == IntPtr.Zero || !Alive(ch.go) || !Alive(ch.t))
                    continue;
                withShip.Add(ch.labelPtr);
                ch.t.get_position_Injected(out var p);
                bool inView = view && p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1;
                if (labels.ContainsKey(ch.labelPtr))
                {
                    if (inView)
                        hiddenNear++;
                    else
                        hiddenFar++;
                }
                else if (inView && Alive(ch.label))
                {
                    inViewWithLabel++;
                    if (!ch.label.activeSelf && ch.go.activeSelf)
                        offByOthers++;                  // a shown ship whose label someone else switched off (the client: cloak, pool ...)
                }
                if (shown >= 3 || !inView || !Alive(ch.label))
                    continue;
                if (!UnitPlace(UnitNow(ch), out float ux, out float uy))
                    continue;
                sb.Append(FormattableString.Invariant($" '{ch.go.name}' unit {ux:0.#},{uy:0.#} its object {p.x:0.#},{p.y:0.#} (off by {Math.Sqrt((ux - p.x) * (ux - p.x) + (uy - p.y) * (uy - p.y)):0.#}), label '{ch.label.name}' {(ch.label.activeSelf ? "shown" : "hidden")}"));
                shown++;
            }
            int unknown = 0;
            foreach (var k in labels.Keys)
                if (!withShip.Contains(k))
                    unknown++;
            sb.Append($"; hidden labels: {hiddenFar} with the ship beyond the view, {hiddenNear} with it in the view (shown within {EVERY} frames), {unknown} not with a known ship; "
                      + $"ships in the view with their label not hidden by this component: {inViewWithLabel}, of them {offByOthers} with the label off while the ship shows");
            return sb.ToString();
        }
        catch (Exception e)
        {
            return "sample failed: " + e.Message;
        }
    }
}
