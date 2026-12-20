// The name label of a ship far off the screen laid out when it nears the screen (2026-12-20, the user watching a live check: "вижу
// микрофризы, когда подлетают боты и дерутся между собой, проверь FPS и почини фризы").
// What the freezes were (live f_fps, client 1.1.121 on the user's laptop, 4-4 with bots flying in and fighting): every client frame over
// 100 ms followed a server step that announced ship(s); a group of 12 bots flying into view was one frame of 185-500 ms. The native
// sampler put 81 % of those frames in the network dispatch building the new units, and 43 % of them in one method:
// UnitDataComponentSystem.UpdateLayout, the layout of a unit's name label (name, clan, title, rank icons, bars: nine
// LayoutRebuilder.ForceRebuildLayoutImmediate calls, ~3-4 ms each time on this laptop). It runs when the label is made
// (UnitDataComponentSystem.Awake), again for the drones line (Redraw) and for every lock change; a bot ship and its P.E.T. are two units, so
// a bot flying in laid out labels three times. With the server's view range x3 (5,400 units) almost every ship is made far off the
// screen, where nobody sees its label (CrowdCull.cs even hides it in a crowd).
// Now UpdateLayout of a unit whose ship is beyond the screen plus FAR_SHARE of it (at least FAR_MIN units) is not run but remembered; it
// runs once when the ship comes within the screen plus NEAR_SHARE (at least NEAR_MIN units: before CrowdCull switches a hidden label on
// again at 25 % / 300 units), a few a frame (BUDGET_MS, at least one; more for ships already on the screen and after the camera jumped:
// a map change or a jump). Several calls for one label while it is far become one. A label the client or CrowdCull keeps switched off
// waits until it is shown. A unit gone in the meantime (its InstanceId changed: disposed or given to another unit) is forgotten. Nothing
// is held back in the 3D view (perspective camera), without a known view, while LiveCheck pauses it ("+l0" in a perfab window) or for a
// unit that is not a ship unit; on any error the client's own call runs.
// LiveCheck: Report() in the perfab windows and the crowd cull line ("label defer: ...").
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace OpenOrbit;

static class LabelDefer
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal static bool Paused;                    // LiveCheck A/B ("+l0"): every UpdateLayout runs at once, the held ones are run by Pump
    const float FAR_SHARE = 0.6f, FAR_MIN = 700f;   // held back beyond the screen + 60 % of it around (at least 700 map units)
    const float NEAR_SHARE = 0.45f, NEAR_MIN = 500f;   // run within the screen + 45 % (at least 500 units)
    const int EVERY = 4;                            // frames in which every held label is looked at once
    const double BUDGET_MS = 3.0;                   // held layouts run a frame (time; at least one)
    const double SCREEN_MS = 12.0;                  // ... for labels whose ship is already on the screen (a zoom out, a turn)
    const double JUMP_MS = 40.0;                    // ... in the frames after the camera jumped (map change, jump): all near ones at once
    const float JUMP_UNITS = 2500f;                 // the view's centre moved this far in one frame: a jump

    sealed class Held
    {
        public UnitDataComponent comp;              // kept wrappers: the IL2CPP objects stay alive while held
        public Unit unit;
        public IntPtr compPtr, unitPtr;
        public long compId, unitId;                 // their InstanceIds when held (0 / another: disposed or reused)
        public Transform ship;                      // the ship object's transform (null until the client made it)
        public int tries;
    }

    static readonly Dictionary<IntPtr, Held> held = new();
    static readonly List<IntPtr> order = new();     // round-robin over the held labels
    static bool running, started;
    static int cursor, jumpFrames, logged;
    static float lastCx = float.NaN, lastCy = float.NaN;
    static long deferred, merged, laid, dropped, atOnce, waitedHidden;
    static double laidMs, maxMs;
    static int offInst = -1, offPos, offVal;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(UnitDataComponentSystem), nameof(UnitDataComponentSystem.UpdateLayout));
        if (m == null)
            throw new MissingMethodException("UnitDataComponentSystem.UpdateLayout");
        h.Patch(m, prefix: new HarmonyMethod(typeof(LabelDefer), nameof(Before)));
        started = true;
    }

    // ---- field offsets (from IL2CPP once): Entity.InstanceId, Unit._position -> WrapVector3.Value
    static bool Offsets()
    {
        if (offInst >= 0)
            return offInst > 0;
        offInst = 0;
        try
        {
            int a = FieldOffset(typeof(Entity), "_InstanceId_k__BackingField"), b = FieldOffset(typeof(Unit), "_position"),
                c = FieldOffset(typeof(WrapVector3), "Value");
            if (a >= 8 && b >= 8 && c >= 8)
            {
                offPos = b;
                offVal = c;
                offInst = a;
            }
            else
                Log?.LogWarning($"label defer: unexpected field offsets {a} / {b} / {c}: off");
        }
        catch (Exception e)
        {
            Log?.LogWarning("label defer: field offsets unknown (" + e.Message + "): off");
        }
        return offInst > 0;
    }

    static int FieldOffset(Type t, string field)
    {
        var f = t.GetField("NativeFieldInfoPtr_" + field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        IntPtr p = f != null && f.FieldType == typeof(IntPtr) ? (IntPtr)f.GetValue(null) : IntPtr.Zero;
        return p != IntPtr.Zero ? (int)IL2CPP.il2cpp_field_get_offset(p) : 0;
    }

    static bool Alive(UnityEngine.Object o) => o is not null && o.m_CachedPtr != IntPtr.Zero;

    // the ship's drawn place: its object's transform once the client made it (it keeps moving it, also while CrowdCull has it off), else
    // the unit's own position (where it was made: the client sets Unit._position from ShipCreateCommand; later it can be a move's end)
    static bool Place(Held h, out float x, out float y)
    {
        x = y = 0f;
        if (Alive(h.ship))
        {
            h.ship.get_position_Injected(out var p);
            x = p.x;
            y = p.y;
            return true;
        }
        if (h.tries++ % 8 == 0)
        {
            try
            {
                var go = h.unit.GameObject;
                if (go != null)
                {
                    h.ship = go.transform;
                    h.ship.get_position_Injected(out var p);
                    x = p.x;
                    y = p.y;
                    return true;
                }
            }
            catch
            {
            }
        }
        IntPtr w = Marshal.ReadIntPtr(h.unitPtr, offPos);
        if (w == IntPtr.Zero)
            return false;
        x = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(w, offVal));
        y = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(w, offVal + 4));
        return !float.IsNaN(x) && !float.IsNaN(y) && !float.IsInfinity(x) && !float.IsInfinity(y);
    }

    static bool Outside(float x, float y, float share, float min)
    {
        if (!CrowdCull.ViewNow(out float cx, out float cy, out float hw, out float hh))
            return false;
        float mx = Math.Max(hw * share, min), my = Math.Max(hh * share, min);
        return x < cx - hw - mx || x > cx + hw + mx || y < cy - hh - my || y > cy + hh + my;
    }

    static bool OnScreen(float x, float y)
    {
        if (!CrowdCull.ViewNow(out float cx, out float cy, out float hw, out float hh))
            return true;
        return x >= cx - hw && x <= cx + hw && y >= cy - hh && y <= cy + hh;
    }

    // ---- Harmony prefix on UnitDataComponentSystem.UpdateLayout(UnitDataComponent self): false = held back
    static bool Before(UnitDataComponent __0)
    {
        if (running || Paused || __0 is null)
            return true;
        try
        {
            if (!Offsets() || !CrowdCull.ViewNow(out _, out _, out _, out _))
                return true;
            IntPtr cp = __0.Pointer;
            if (held.TryGetValue(cp, out var h) && Marshal.ReadInt64(cp, offInst) == h.compId)
            {
                if (Place(h, out float hx, out float hy) && Outside(hx, hy, FAR_SHARE, FAR_MIN))
                {
                    merged++;                       // still far: the held layout covers this call too
                    return false;
                }
                Forget(cp);
                atOnce++;
                return true;
            }
            var parent = __0.Parent;
            var unit = parent?.TryCast<Unit>();
            if (unit is null)
                return true;
            IntPtr up = unit.Pointer;
            h = new Held { comp = __0, unit = unit, compPtr = cp, unitPtr = up, compId = Marshal.ReadInt64(cp, offInst),
                           unitId = Marshal.ReadInt64(up, offInst) };
            if (h.compId == 0 || h.unitId == 0 || !Place(h, out float x, out float y) || !Outside(x, y, FAR_SHARE, FAR_MIN))
            {
                atOnce++;
                return true;
            }
            if (held.ContainsKey(cp))
                Forget(cp);                         // a stale entry of a reused component
            held[cp] = h;
            order.Add(cp);
            deferred++;
            return false;
        }
        catch (Exception e)
        {
            if (logged++ < 3)
                Log?.LogWarning("label defer: " + e.Message);
            return true;
        }
    }

    static void Forget(IntPtr cp)
    {
        if (held.Remove(cp))
        {
            int i = order.IndexOf(cp);
            if (i >= 0)
            {
                order.RemoveAt(i);
                if (i < cursor)
                    cursor--;
            }
        }
    }

    // ---- every frame (CrowdCull.LateUpdate, after its pass): held labels whose ship came near are laid out
    internal static void Pump()
    {
        if (held.Count == 0 || running)
            return;
        bool view = CrowdCull.ViewNow(out float cx, out float cy, out _, out _) && !Paused;
        if (view)
        {
            if (!float.IsNaN(lastCx) && Math.Abs(cx - lastCx) + Math.Abs(cy - lastCy) > JUMP_UNITS)
                jumpFrames = 30;                    // the camera jumped (map change, jump): the labels around it now
            lastCx = cx;
            lastCy = cy;
        }
        long t0 = Stopwatch.GetTimestamp();
        double budget = jumpFrames > 0 || !view ? JUMP_MS : BUDGET_MS;
        if (jumpFrames > 0)
            jumpFrames--;
        int n = order.Count, look = jumpFrames > 0 || !view ? n : (n + EVERY - 1) / EVERY, ran = 0;
        for (int k = 0; k < look && order.Count > 0; k++)
        {
            if (cursor >= order.Count)
                cursor = 0;
            IntPtr cp = order[cursor];
            var h = held[cp];
            bool keep;
            try
            {
                keep = Visit(h, view, ref ran, t0, ref budget);
            }
            catch (Exception e)
            {
                keep = false;
                dropped++;
                if (logged++ < 3)
                    Log?.LogWarning("label defer (pump): " + e.Message);
            }
            if (keep)
                cursor++;
            else
            {
                held.Remove(cp);
                order.RemoveAt(cursor);
            }
            if (ran > 0 && Ms(t0) >= budget)
                break;
        }
    }

    static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    // one held label: false = done (laid out or forgotten)
    static bool Visit(Held h, bool view, ref int ran, long t0, ref double budget)
    {
        if (Marshal.ReadInt64(h.compPtr, offInst) != h.compId || Marshal.ReadInt64(h.unitPtr, offInst) != h.unitId)
        {
            dropped++;                              // the unit is gone (disposed) or the component was given to another unit
            return false;
        }
        if (view)
        {
            if (!Place(h, out float x, out float y))
                return true;
            if (Outside(x, y, NEAR_SHARE, NEAR_MIN))
                return true;                        // still far
            if (OnScreen(x, y))
                budget = Math.Max(budget, SCREEN_MS);
            var obj = h.comp.Obj;
            if (!Alive(obj))
            {
                dropped++;
                return false;
            }
            if (!obj.activeInHierarchy)
            {
                waitedHidden++;
                return true;                        // CrowdCull (or the client) keeps it off: laid out once it is shown
            }
        }
        if (ran > 0 && Ms(t0) >= budget)
            return true;                            // the next frame
        long s = Stopwatch.GetTimestamp();
        running = true;
        try
        {
            UnitDataComponentSystem.UpdateLayout(h.comp);
        }
        finally
        {
            running = false;
        }
        double ms = Ms(s);
        laidMs += ms;
        if (ms > maxMs)
            maxMs = ms;
        laid++;
        ran++;
        return false;
    }

    internal static string Report() => !started ? "not applied" : FormattableString.Invariant(
        $"{(Paused ? "PAUSED" : "on")}, {held.Count} held now; since start {deferred} held back, {merged} more calls merged into held ones, ")
        + FormattableString.Invariant($"{laid} laid out later (mean {(laid > 0 ? laidMs / laid : 0):0.00} ms, max {maxMs:0.0} ms), {dropped} forgotten (unit gone), ")
        + FormattableString.Invariant($"{atOnce} run at once (near or not a ship unit), {waitedHidden} looks at a near label kept off");
}
