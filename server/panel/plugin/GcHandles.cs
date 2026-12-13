// Il2CppInterop wrapper finalizers kept off the game's GC-handle lock (2026-12-13, the freeze hunt; user: "также вижу что есть фризы,
// исправь"). What froze the game for 80-165 ms one to three times a minute, in every config (all of the day's features off too):
// every IL2CPP object the plugin touches gets an Il2CppInterop wrapper (Il2CppObjectBase) that holds a strong IL2CPP GC handle
// (il2cpp_gchandle_new); the wrapper's .NET finalizer frees it (il2cpp_gchandle_free) on the .NET finalizer thread, so after every .NET
// collection that thread frees the handles of all the wrappers that died, thousands of them in one burst. libil2cpp guards ALL its GC
// handles with ONE lock (GCHandle::New / Free / GetTarget; GameAssembly 1.1.120 +0x1e63c0 / +0x1e5a20 / +0x1e5ef0) and that lock is a
// counter plus a kernel semaphore with no spinning: a second thread at the lock always sleeps in the kernel and gets the lock handed
// over by the next release. Unity's main thread takes the same lock for every script call (il2cpp_gchandle_get_target: the managed
// object of each MonoBehaviour it runs) and the plugin for every wrapper it uses (Il2CppObjectBase.Pointer), so while the finalizer's
// burst ran, each of the main thread's thousands of lock takes per frame became a kernel sleep and hand-over (a lock convoy) until the
// burst was over. The native sampler (2026-12-13 07:28-07:31, pass S) found the main thread waiting in ntdll under GCHandle::GetTarget,
// GCHandle::New and the lock's release in ~95 % of the samples of those frames, called from Unity's script calls.
// The fix: the wrapper's finalizer (a Harmony prefix on Il2CppObjectBase.Finalize) only queues the handle; the main thread frees the
// queue in its next Update (this component), where nobody else wants the lock (a free then costs ~0.1 us). The wrapper's pool entry is
// removed in the finalizer as before (Il2CppObjectPool.Remove). Safety nets: the original finalizer runs as before while the main thread
// has not emptied the queue for a second (a map load, this component not running) or when the queue is full (262,144 handles), and on
// any error.
// LiveCheck: "live check: gc handles: ..." at every check's start; the perfab part switches the queue per window ("+g0" off / "+g1" on
// after a config name, PerfAb.cs). Once a minute with work done: "gc handles: ..." in the plugin log.
using System;
using System.Diagnostics;
using System.Threading;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.Runtime;
using UnityEngine;

namespace OpenOrbit;

public class GcHandles : MonoBehaviour
{
    public GcHandles(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal static volatile bool Enabled = true;   // the queue on (LiveCheck's perfab switches it per window for an A/B)
    const int MAX = 262144;                         // handles queued at most (1 MB): beyond it the finalizer frees them itself

    static AccessTools.FieldRef<Il2CppObjectBase, IntPtr> handleOf, pooledOf;
    static Action<IntPtr> poolRemove;               // Il2CppObjectPool.Remove (internal)
    static bool patched;
    static readonly object qLock = new();
    static IntPtr[] q = new IntPtr[16384], spare = new IntPtr[16384];
    static int qn;
    static long lastPump;                           // QPC of the main thread's last Update here (0: not yet: the finalizer frees as before)
    // counters (the finalizer thread writes the first ones, the main thread the others; read for the reports only)
    static long queued, direct, full, removeFailed;
    static long freed, batches, maxBatch, pumpTicks, maxPumpTicks;
    static long nextLine, lineQueued, lineDirect, lineFull, lineFreed, lineBatches, lineMaxBatch, lineMaxTicks;
    static int lines;

    internal static long Queued => Interlocked.Read(ref queued);
    internal static long Freed => Interlocked.Read(ref freed);

    internal static void Apply(Harmony h)
    {
        var fin = AccessTools.DeclaredMethod(typeof(Il2CppObjectBase), "Finalize");
        var rm = AccessTools.Method(typeof(Il2CppObjectPool), "Remove", new[] { typeof(IntPtr) });
        if (fin == null || rm == null)
            throw new MissingMethodException("Il2CppObjectBase.Finalize / Il2CppObjectPool.Remove not found (another Il2CppInterop?)");
        handleOf = AccessTools.FieldRefAccess<Il2CppObjectBase, IntPtr>("myGcHandle");
        pooledOf = AccessTools.FieldRefAccess<Il2CppObjectBase, IntPtr>("pooledPtr");
        poolRemove = AccessTools.MethodDelegate<Action<IntPtr>>(rm);
        h.Patch(fin, prefix: new HarmonyMethod(typeof(GcHandles), nameof(Finalizing)));
        patched = true;
    }

    // the wrapper's finalizer (the .NET finalizer thread): queue the IL2CPP handle instead of freeing it under the game's lock
    static bool Finalizing(Il2CppObjectBase __instance)
    {
        if (!Enabled || !patched)
            return true;
        IntPtr handle, pooled;
        try
        {
            handle = handleOf(__instance);
            pooled = pooledOf(__instance);
        }
        catch (Exception)
        {
            return true;
        }
        if (handle == IntPtr.Zero)
            return true;
        if (Stopwatch.GetTimestamp() - Interlocked.Read(ref lastPump) > Stopwatch.Frequency)
        {
            Interlocked.Increment(ref direct);          // no main-thread pump for a second: the original finalizer frees it
            return true;
        }
        lock (qLock)
        {
            if (qn >= MAX)
            {
                Interlocked.Increment(ref full);
                return true;
            }
            if (qn == q.Length)
            {
                var bigger = new IntPtr[q.Length * 2];
                Array.Copy(q, bigger, qn);
                q = bigger;
            }
            q[qn] = handle;
            Volatile.Write(ref qn, qn + 1);
        }
        Interlocked.Increment(ref queued);
        // from here on the handle belongs to the queue: the original must not run (it would free the handle a second time)
        if (pooled != IntPtr.Zero)
        {
            try
            {
                poolRemove(pooled);
            }
            catch (Exception)
            {
                Interlocked.Increment(ref removeFailed);
            }
        }
        return false;
    }

    void Update() => Pump();

    // the main thread: free what the finalizer queued
    internal static void Pump()
    {
        long t0 = Stopwatch.GetTimestamp();
        Interlocked.Exchange(ref lastPump, t0);
        if (Volatile.Read(ref qn) > 0)
        {
            IntPtr[] batch;
            int count;
            lock (qLock)
            {
                batch = q;
                count = qn;
                q = spare != null && spare.Length >= 16384 ? spare : new IntPtr[16384];
                spare = null;
                Volatile.Write(ref qn, 0);
            }
            for (int i = 0; i < count; i++)
                IL2CPP.il2cpp_gchandle_free(batch[i]);
            lock (qLock)
            {
                if (spare == null && batch.Length <= 65536)   // kept for the next swap (a bigger one is let go)
                    spare = batch;
            }
            long dt = Stopwatch.GetTimestamp() - t0;
            Interlocked.Add(ref freed, count);
            batches++;
            pumpTicks += dt;
            if (count > maxBatch)
                maxBatch = count;
            if (dt > maxPumpTicks)
                maxPumpTicks = dt;
            if (count > lineMaxBatch)
                lineMaxBatch = count;
            if (dt > lineMaxTicks)
                lineMaxTicks = dt;
            lineBatches++;
        }
        if (t0 >= nextLine)
            MinuteLine(t0);
    }

    static void MinuteLine(long now)
    {
        bool first = nextLine == 0;
        nextLine = now + 60 * Stopwatch.Frequency;
        if (first)
            return;
        long qd = Queued - lineQueued, fd = Freed - lineFreed, dd = Interlocked.Read(ref direct) - lineDirect, fu = Interlocked.Read(ref full) - lineFull;
        lineQueued += qd;
        lineFreed += fd;
        lineDirect += dd;
        lineFull += fu;
        if ((qd > 0 || dd > 0 || fu > 0) && lines++ < 600)
            Log?.LogInfo(FormattableString.Invariant(
                $"gc handles: last minute {fd} wrapper handles freed on the main thread in {lineBatches} batches (largest {lineMaxBatch}, longest {lineMaxTicks * 1000.0 / Stopwatch.Frequency:0.00} ms), {dd + fu} freed by the finalizer itself (no pump for a second {dd}, queue full {fu}); queue {(Enabled ? "on" : "OFF")}"));
        lineBatches = lineMaxBatch = lineMaxTicks = 0;
    }

    // LiveCheck / perfab
    internal static string Report()
    {
        double f = Stopwatch.Frequency;
        long b = batches;
        return FormattableString.Invariant(
            $"{(patched ? (Enabled ? "queue on" : "queue OFF (the finalizer frees as before)") : "NOT patched")}; queued {Queued}, freed on the main thread {Freed} in {b} batches (largest {maxBatch}, longest {maxPumpTicks * 1000.0 / f:0.00} ms, mean {(b > 0 ? pumpTicks * 1000.0 / f / b : 0):0.000} ms), freed by the finalizer itself {Interlocked.Read(ref direct) + Interlocked.Read(ref full)} (no pump for a second {Interlocked.Read(ref direct)}, queue full {Interlocked.Read(ref full)}), pool removes failed {Interlocked.Read(ref removeFailed)}; waiting now {Volatile.Read(ref qn)}");
    }
}
