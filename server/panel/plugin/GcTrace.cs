// Diagnostics of the plugin runtime's (CoreCLR 6) garbage collections (2026-12-13, the freeze hunt): OFF unless a LiveCheck "perfab" run
// asks for it ("gctrace": 1 = the GC and lock-contention events of the runtime at Informational level; 2 = also Verbose: allocation ticks
// with the allocated type's name every ~100 KB, and one event per finalized object, which slows the finalizer thread: not for timing).
// An in-process EventListener on "Microsoft-Windows-DotNETRuntime" (keywords GC 0x1 + Contention 0x4000): GCTriggered, GCStart / GCEnd,
// GCSuspendEEBegin / End, GCRestartEEBegin / End, GCMarkWithType, GCHeapStats, GCGlobalHeapHistory, GCPerHeapHistory, GCFinalizersBegin /
// End, ContentionStart / Stop ..., each with its QPC stamp (the EventPipe session's own clock read back to QPC: the perfab frames' clock),
// the OS thread that wrote it and its payload. PerfAb adds after every .NET collection a "GCMemoryInfo" row (GC.GetGCMemoryInfo: the
// pause the runtime measured, promoted bytes, finalization pending, pinned objects, memory load) and, per frame, the main thread's and the
// process's allocated bytes. Files in the run folder: perfab_gc.csv (qpc,tid,id,name,payload) and perfab_gc.json (the GC's settings, the
// clock, the process's threads with their priorities).
using System;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BepInEx.Logging;

namespace OpenOrbit;

static class GcTrace
{
    internal static ManualLogSource Log;
    const int CAP = 300000;                          // rows kept at most (a flood beyond it is counted as dropped)
    static readonly CultureInfo INV = CultureInfo.InvariantCulture;
    static readonly object lk = new();
    static Listener listener;
    static string[] rows;
    static int rowN, dropped, events, gcs;
    static long syncQ, syncTicks;
    static double qpcPerTick = 1.0;
    static string clock = "none";
    static int level;
    static long startQ;

    internal static bool On => listener != null;

    sealed class Listener : EventListener
    {
        internal static EventLevel Lvl = EventLevel.Informational;   // static: OnEventSourceCreated runs inside the base constructor
        internal static EventKeywords Kw = (EventKeywords)0x4001;

        protected override void OnEventSourceCreated(EventSource s)
        {
            if (s.Name == "Microsoft-Windows-DotNETRuntime")
                EnableEvents(s, Lvl, Kw);
        }

        protected override void OnEventWritten(EventWrittenEventArgs e) => Add(e);
    }

    // lvl 1 Informational, 2 Verbose
    internal static string Start(int lvl)
    {
        if (listener != null)
            return "already on";
        level = lvl;
        rows = new string[CAP];
        rowN = dropped = events = gcs = 0;
        startQ = Stopwatch.GetTimestamp();
        Listener.Lvl = lvl >= 2 ? EventLevel.Verbose : EventLevel.Informational;
        Listener.Kw = (EventKeywords)0x4001;
        try
        {
            // the runtime's event source made first (a host without the default event sources would not have it yet)
            typeof(EventSource).Assembly.GetType("System.Diagnostics.Tracing.NativeRuntimeEventSource")
                ?.GetField("Log", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null);
        }
        catch (Exception) { }
        listener = new Listener();
        ReadClock();
        Note("trace start", $"level {(lvl >= 2 ? "Verbose" : "Informational")}, keywords 0x4001, clock {clock}");
        return $"on ({(lvl >= 2 ? "Verbose: allocation ticks and every finalized object" : "Informational")}), clock {clock}";
    }

    // the EventPipe session's sync point (QPC + UTC): its event stamps are DateTimes made from QPC with it, so they go back to QPC exactly
    static void ReadClock()
    {
        try
        {
            var t = typeof(EventSource).Assembly.GetType("System.Diagnostics.Tracing.EventPipeEventDispatcher");
            var inst = t?.GetField("Instance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null);
            const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic;
            if (inst != null)
            {
                var utc = (DateTime)t.GetField("m_syncTimeUtc", I).GetValue(inst);
                long q = (long)t.GetField("m_syncTimeQPC", I).GetValue(inst);
                long f = (long)t.GetField("m_timeQPCFrequency", I).GetValue(inst);
                if (utc.Ticks != 0 && q != 0 && f != 0)
                {
                    syncTicks = utc.Ticks;
                    syncQ = q;
                    qpcPerTick = f / 1e7;
                    clock = $"EventPipe session (QPC {f} Hz, same as Stopwatch {f == Stopwatch.Frequency})";
                    return;
                }
            }
        }
        catch (Exception) { }
        syncTicks = DateTime.UtcNow.Ticks;
        syncQ = Stopwatch.GetTimestamp();
        qpcPerTick = Stopwatch.Frequency / 1e7;
        clock = "UtcNow (approximate: EventPipe's sync point not readable)";
    }

    static long ToQpc(DateTime ts) => syncQ + (long)Math.Round((ts.Ticks - syncTicks) * qpcPerTick);

    static void Add(EventWrittenEventArgs e)
    {
        try
        {
            long q = ToQpc(e.TimeStamp);
            var sb = new StringBuilder(200);
            var names = e.PayloadNames;
            var vals = e.Payload;
            if (names != null && vals != null)
                for (int i = 0; i < names.Count && i < vals.Count; i++)
                {
                    if (i > 0)
                        sb.Append(';');
                    sb.Append(names[i]).Append('=').Append(Convert.ToString(vals[i], INV));
                }
            string line = q.ToString(INV) + "," + e.OSThreadId.ToString(INV) + "," + e.EventId.ToString(INV) + "," + (e.EventName ?? "?") + "," + Csv(sb.ToString());
            lock (lk)
            {
                events++;
                if (e.EventId == 1)
                    gcs++;
                if (rows == null)
                    return;
                if (rowN >= CAP)
                {
                    dropped++;
                    return;
                }
                rows[rowN++] = line;
            }
        }
        catch (Exception) { }
    }

    // a row of our own (the main thread's GCMemoryInfo after a collection, marks)
    internal static void Note(string name, string payload)
    {
        if (listener == null)
            return;
        string line = Stopwatch.GetTimestamp().ToString(INV) + "," + CurrentTid().ToString(INV) + ",-1," + name + "," + Csv(payload);
        lock (lk)
        {
            if (rows == null || rowN >= CAP)
            {
                dropped++;
                return;
            }
            rows[rowN++] = line;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32")]
    static extern uint GetCurrentThreadId();

    static long CurrentTid()
    {
        try { return GetCurrentThreadId(); } catch (Exception) { return -1; }
    }

    // after a .NET collection (PerfAb.Frame on the main thread): what the runtime says about it
    internal static void NoteMemoryInfo()
    {
        if (listener == null)
            return;
        try
        {
            var m = GC.GetGCMemoryInfo(GCKind.Any);
            var p = m.PauseDurations;
            Note("GCMemoryInfo", FormattableString.Invariant(
                $"Index={m.Index};Generation={m.Generation};Compacted={m.Compacted};Concurrent={m.Concurrent};PauseMs0={(p.Length > 0 ? p[0].TotalMilliseconds : -1):0.###};PauseMs1={(p.Length > 1 ? p[1].TotalMilliseconds : -1):0.###};PauseTimePercentage={m.PauseTimePercentage:0.##};PromotedBytes={m.PromotedBytes};FinalizationPendingCount={m.FinalizationPendingCount};PinnedObjectsCount={m.PinnedObjectsCount};HeapSizeBytes={m.HeapSizeBytes};FragmentedBytes={m.FragmentedBytes};MemoryLoadBytes={m.MemoryLoadBytes};HighMemoryLoadThresholdBytes={m.HighMemoryLoadThresholdBytes};TotalAvailableMemoryBytes={m.TotalAvailableMemoryBytes};TotalCommittedBytes={m.TotalCommittedBytes}"));
        }
        catch (Exception e)
        {
            Note("GCMemoryInfo", "failed: " + e.Message);
        }
    }

    // the end of the run: the listener off, the files written; returns the log line's text
    internal static string Stop(string dir)
    {
        if (listener == null)
            return "was off";
        try { listener.Dispose(); } catch (Exception) { }
        listener = null;
        string[] r;
        int n, d, ev, g;
        lock (lk)
        {
            r = rows;
            n = rowN;
            d = dropped;
            ev = events;
            g = gcs;
            rows = null;
        }
        try
        {
            var enc = new UTF8Encoding(false);
            using (var w = new StreamWriter(Path.Combine(dir, "perfab_gc.csv"), false, enc, 1 << 16))
            {
                w.Write("qpc,tid,id,name,payload\n");
                for (int i = 0; i < n; i++)
                {
                    w.Write(r[i]);
                    w.Write('\n');
                }
            }
            File.WriteAllText(Path.Combine(dir, "perfab_gc.json"), Info().ToJsonString(new JsonSerializerOptions { WriteIndented = true }), enc);
        }
        catch (Exception e)
        {
            return "files NOT written: " + e.Message;
        }
        return $"{ev} runtime events ({g} collections started), {n} rows in perfab_gc.csv{(d > 0 ? $", {d} dropped" : "")}, clock {clock}";
    }

    static JsonObject Info()
    {
        var o = new JsonObject
        {
            ["what"] = "GcTrace.cs: the plugin runtime's GC events (perfab_gc.csv) and its settings",
            ["level"] = level >= 2 ? "Verbose" : "Informational",
            ["clock"] = clock,
            ["sync_qpc"] = syncQ,
            ["sync_utc_ticks"] = syncTicks,
            ["qpc_frequency"] = Stopwatch.Frequency,
            ["start_qpc"] = startQ,
        };
        void Try(string k, Func<JsonNode> f)
        {
            try { o[k] = f(); } catch (Exception e) { o[k] = "failed: " + e.Message; }
        }
        Try("runtime", () => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        Try("server_gc", () => GCSettings.IsServerGC);
        Try("latency_mode", () => GCSettings.LatencyMode.ToString());
        Try("max_generation", () => GC.MaxGeneration);
        Try("collections", () => new JsonArray(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)));
        Try("total_allocated_bytes", () => GC.GetTotalAllocatedBytes(false));
        Try("memory_info", () =>
        {
            var m = GC.GetGCMemoryInfo();
            return new JsonObject
            {
                ["heap_size"] = m.HeapSizeBytes,
                ["committed"] = m.TotalCommittedBytes,
                ["memory_load"] = m.MemoryLoadBytes,
                ["high_memory_load_threshold"] = m.HighMemoryLoadThresholdBytes,
                ["total_available"] = m.TotalAvailableMemoryBytes,
                ["fragmented"] = m.FragmentedBytes,
                ["pause_time_percentage"] = m.PauseTimePercentage,
            };
        });
        Try("env", () =>
        {
            var e = new JsonObject();
            foreach (System.Collections.DictionaryEntry kv in Environment.GetEnvironmentVariables())
            {
                string k = kv.Key as string ?? "";
                if (k.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("COMPlus_", StringComparison.OrdinalIgnoreCase)
                    || k.StartsWith("DOORSTOP", StringComparison.OrdinalIgnoreCase))
                    e[k] = kv.Value as string;
            }
            return e;
        });
        Try("appcontext_gc", () =>
        {
            var e = new JsonObject();
            foreach (var k in new[] { "System.GC.Server", "System.GC.Concurrent", "System.GC.RetainVM", "GCgen0size", "System.GC.Gen0Size", "System.GC.HeapHardLimit", "System.GC.ConserveMemory" })
                e[k] = AppContext.GetData(k)?.ToString();
            return e;
        });
        Try("process", () =>
        {
            using var p = Process.GetCurrentProcess();
            return new JsonObject
            {
                ["virtual_mb"] = Math.Round(p.VirtualMemorySize64 / 1048576.0, 1),
                ["private_mb"] = Math.Round(p.PrivateMemorySize64 / 1048576.0, 1),
                ["working_set_mb"] = Math.Round(p.WorkingSet64 / 1048576.0, 1),
                ["priority_class"] = p.PriorityClass.ToString(),
            };
        });
        Try("threads", () =>
        {
            var a = new JsonArray();
            using var p = Process.GetCurrentProcess();
            foreach (ProcessThread t in p.Threads)
            {
                var x = new JsonObject { ["id"] = t.Id };
                try { x["base_priority"] = t.BasePriority; } catch (Exception) { }
                try { x["current_priority"] = t.CurrentPriority; } catch (Exception) { }
                try { x["state"] = t.ThreadState.ToString(); } catch (Exception) { }
                try { x["cpu_ms"] = Math.Round(t.TotalProcessorTime.TotalMilliseconds, 1); } catch (Exception) { }
                a.Add(x);
            }
            return a;
        });
        Try("pool_cache", () =>
        {
            var f = typeof(Il2CppInterop.Runtime.Runtime.Il2CppObjectPool).GetField("s_cache", BindingFlags.Static | BindingFlags.NonPublic);
            var c = f?.GetValue(null) as System.Collections.ICollection;
            return c == null ? "unreadable" : (JsonNode)c.Count;
        });
        Try("gc_handles", () => GcHandles.Report());
        return o;
    }

    internal static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "'").Replace("\r", " ").Replace("\n", " | ") + "\"";
}
