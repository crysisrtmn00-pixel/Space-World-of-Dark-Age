// The "perfab" live-check part (2026-12-13, the freeze hunt after the new HUD features; user: "также вижу что есть фризы, исправь и фпс с
// теми же кораблями которые были перед тесты на фпс"). A/B windows WITHOUT screenshots (a LiveCheck screenshot is a 300-600 ms frame
// itself: the 2026-12-09 "perf" windows held 5 of them), the settings switched by the check itself, so ONE trigger runs a whole A/B:
//   for every window of "order": the four feature settings (+ bg_density) written into the save's settings file (the file
//   settings_path.txt names; the same atomic write as PanelSettings.Toggle; the features and the game server read it again within a
//   second; values the file holds already are not written again, so nothing is rebuilt), "settle_sec" seconds, then "win_sec" seconds
//   measured.
// Recorded from the first step to the last (lead and settle phases too, tagged): every frame's QueryPerformanceCounter stamp
// (Stopwatch.GetTimestamp: the clock an outside sampler uses, so a long frame can be matched with the sampler's stacks), Unity's
// unscaledDeltaTime (the number the "perf" / "toggles" parts use), the IL2CPP heap and its used part (the exports il2cpp_gc_get_heap_size /
// il2cpp_gc_get_used_size: plain native calls, no boxing), the IL2CPP collections so far (Il2CppSystem.GC.CollectionCount: the exact count
// of the game heap's collections, where the used part alone misses collections because Boehm sweeps lazily; one runtime invoke a frame),
// the .NET collections of the plugin's own runtime (GC.CollectionCount 0, 1, 2); every BepInEx log event (the plugin's lines and, with
// UnityLogListening = true, the client's own Debug.Log / LogError lines that BepInEx does not write to LogOutput.log) with its stamp and
// frame.
// Each window ends with a log line ("live check: perfab window <k>/<n> <config> ...": fps, median, p95, p99, max, frames over 50 / 100 /
// 250 ms, the largest QPC gap between two updates, the long frames with their second in the window, the IL2CPP heap and collections,
// .NET collections, log events) and one with the features' reports; per config a summary line at the end. Files in the run folder:
// perfab_frames.csv, perfab_events.csv (texts clipped to 400 characters), perfab_windows.json.
// The settings get back the values they had before the check (a key that was missing is removed again; no write when they are so
// already), also when the run is cut short.
//   live_check.json: {"only": ["perfab"], "order": "off,on,tw,lw,ships,battles,battles,ships,lw,tw,on,off", "win_sec": 60,
//                     "settle_sec": 3, "lead_sec": 2, "hitch_ms": 60, "density": 1, "census": 0}
//   configs: off (target_window, log_window, bg_ships, bg_battles all false), on (all true), tw / lw / ships / battles (that one alone on),
//   bg (bg_ships + bg_battles), win (target_window + log_window), keep (the file left as it is); "+dN" after a name: bg_density N for
//   that window (0 Calm, 1 Normal, 2 Busy; default "density"); "+g0" / "+g1" after a name (2026-12-13, GcHandles.cs): the wrapper
//   handles' queue off / on for that window (in the plugin only, no settings file; put back as it was at the end).
//   "+l0" / "+l1" after a name (2026-12-20, LabelDefer.cs): far labels' layout held back off / on for that window (plugin only; put back
//   at the end).
//   "+w0" / "+w1" after a name (2026-12-20, GlyphWarm.cs): new letters added in batches off / on for that window (plugin only; put back at
//   the end).
//   "gctrace": 1 / 2 (2026-12-13, GcTrace.cs): the plugin runtime's GC events into perfab_gc.csv (1 Informational; 2 Verbose, which
//   slows the finalizer thread: not for timing). Every run also records per frame the main thread's and the whole runtime's allocated
//   KB (columns mta, tota) and the wrapper handles queued / freed so far (ghq, ghf).
// Hooks in LiveCheck.cs (two lines): PerfAb.Frame() in Update (every frame; returns at once when no perfab run is on) and
// PerfAb.AddSteps(steps, dir, args, Log) in Begin when "only" names "perfab". Nothing here runs in a normal game.
// GcCounts / GcAdd / GcText also serve LiveCheck's own measured windows (perf, toggles, amb): the collections during each window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace OpenOrbit;

static class PerfAb
{
    internal static ManualLogSource Log;
    static readonly string[] FEATURES = { "target_window", "log_window", "bg_ships", "bg_battles" };
    const string DENSITY = "bg_density";
    const int EV_CAP = 400000;                       // log events kept at most (a flood beyond it is counted as dropped)
    const long EV_CHARS = 16_000_000;                // and their texts at most 16 M characters (32 MB): the client is a 32-bit process
    const int EV_CHUNK = 2048;                       // events kept in fixed blocks (64 KB, small-object heap): a growing List would copy
                                                     // itself on the logging thread (the main thread for the client's lines) mid-window
    static readonly CultureInfo INV = CultureInfo.InvariantCulture;

    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    static extern long il2cpp_gc_get_heap_size();

    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    static extern long il2cpp_gc_get_used_size();

    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    static extern bool il2cpp_gc_is_incremental();

    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    static extern long il2cpp_gc_get_max_time_slice_ns();

    sealed class Win
    {
        public int k;
        public string name;
        public Dictionary<string, object> values;        // null: the settings file is left as it is
        public int gfix = -1;                            // "+g0" / "+g1": GcHandles' queue off / on in this window (-1: as it is)
        public int wfix = -1;                            // "+w0" / "+w1": GlyphWarm off / on in this window (-1: as it is)
        public int lfix = -1;                            // "+l0" / "+l1": LabelDefer off / on in this window (-1: as it is)
        public int settleAt = -1, start = -1, end = -1, frames, o50, o100, o250;
        public bool written;                             // the settings file got this window's values (false: kept, or the write failed)
        public long startQ, endQ;
        public double sec, fps, med, p95, p99, max;
        public JsonObject result;
    }

    struct Ev
    {
        public long q;
        public int frame;
        public short phase;
        public LogLevel level;
        public string source, text;
    }

    static readonly List<Win> wins = new();
    static readonly Dictionary<string, string> original = new();   // key -> its JSON before the check (null: the key was missing)
    static readonly List<Ev[]> chunks = new();
    static readonly object evLock = new();
    static int evCount, evDropped;
    static long evChars;
    static int[] evByPhase = new int[0];             // per phase slot (phase + 1): [2 * slot] Unity's lines, [2 * slot + 1] the others
    static string dir, settingsPath, orderText;
    static bool active, recording, gcOk, il2Ok, restored;
    static int n, cap, overflow, phase, density;
    static long[] qpc, heap, used;
    static float[] dt;
    static int[] gc0, gc1, gc2, il2;
    static int[] mta, tota, ghq, ghf;                // (2026-12-13) allocated KB: main thread, runtime; GcHandles queued / freed so far
    static int gcTrace;                              // "gctrace" of the run: 0 off, 1 Informational, 2 Verbose (GcTrace.cs)
    static bool gcFixBefore;                         // GcHandles.Enabled before the run (put back at the end)
    static bool glyphPausedBefore;                   // GlyphWarm.Paused before the run (put back at the end)
    static bool labelPausedBefore;                   // LabelDefer.Paused before the run (put back at the end)
    static short[] ph;
    static long startQ, deadlineQ;
    static DateTime startLocal;
    static float hitchMs, winSec, settleSec, leadSec;
    static Listener listener;

    // every BepInEx log event (Info and above, like the disk log) with the frame it came in; any thread (BepInEx's listener list is
    // copy-on-write, the event store is locked)
    sealed class Listener : ILogListener
    {
        public LogLevel LogLevelFilter => LogLevel.Fatal | LogLevel.Error | LogLevel.Warning | LogLevel.Message | LogLevel.Info;

        public void LogEvent(object sender, LogEventArgs e)
        {
            if (!recording || e == null)
                return;
            long q = Stopwatch.GetTimestamp();
            if (q > deadlineQ)
            {
                recording = false;                          // the run never finished (LiveCheck stopped?): collect no more
                return;
            }
            string text, src;
            try { text = Clip(e.Data as string ?? e.Data?.ToString() ?? "", 400); } catch (Exception) { text = "?"; }   // a log flood stays small
            try { src = e.Source?.SourceName ?? "?"; } catch (Exception) { src = "?"; }
            bool unity = src.StartsWith("Unity", StringComparison.Ordinal);
            int p = phase, f = n;
            lock (evLock)
            {
                int slot = p + 1;                           // -1 (lead) .. 2 x windows (tail)
                if (slot >= 0 && 2 * slot + 1 < evByPhase.Length)
                    evByPhase[2 * slot + (unity ? 0 : 1)]++;   // counted also when the text is dropped
                if (evCount >= EV_CAP || evChars + text.Length > EV_CHARS)
                {
                    evDropped++;
                    return;
                }
                int c = evCount / EV_CHUNK;
                if (c == chunks.Count)
                    chunks.Add(new Ev[EV_CHUNK]);
                chunks[c][evCount % EV_CHUNK] = new Ev { q = q, frame = f, phase = (short)p, level = e.Level, source = src, text = text };
                evCount++;
                evChars += text.Length;
            }
        }

        public void Dispose()
        {
        }
    }

    // ------------------------------------------------------------------ garbage collections (also LiveCheck's perf / toggles / amb windows)
    // (2026-12-13) the collections so far: [0] IL2CPP's (the game's Boehm heap, generation-less: CollectionCount(0) counts every collection;
    // one runtime invoke and one boxed int), [1..3] the plugin runtime's .NET gen 0 / 1 / 2; -1 = not available. LiveCheck reads them at
    // the start and end of its perf / toggles / amb windows, so their long frames can be put next to collections (a perfab run records
    // the same numbers every frame in its own arrays, see Frame).
    internal static int[] GcCounts()
    {
        var c = new int[4];
        try
        {
            c[0] = Il2CppSystem.GC.CollectionCount(0);
        }
        catch (Exception)
        {
            c[0] = -1;
        }
        c[1] = GC.CollectionCount(0);
        c[2] = GC.CollectionCount(1);
        c[3] = GC.CollectionCount(2);
        return c;
    }

    // sum += the collections since "from" (a counter that is not available stays -1)
    internal static void GcAdd(int[] sum, int[] from)
    {
        if (sum == null || from == null)
            return;
        var now = GcCounts();
        for (int i = 0; i < 4; i++)
            sum[i] = sum[i] < 0 || from[i] < 0 || now[i] < 0 ? -1 : sum[i] + now[i] - from[i];
    }

    internal static string GcText(int[] d) => d == null || d.Length < 4 ? "no numbers" : FormattableString.Invariant(
        $"IL2CPP {(d[0] < 0 ? "?" : d[0].ToString(INV))} collections, .NET gc {d[1]}/{d[2]}/{d[3]}");

    // ------------------------------------------------------------------ every frame (LiveCheck.Update)
    internal static void Frame()
    {
        if (!active)
            return;
        try
        {
            long q = Stopwatch.GetTimestamp();
            if (q > deadlineQ)                              // checked before "recording": the listener stops collecting at the deadline
            {                                               // too, the settings must still come back
                Stop("the run passed its deadline (LiveCheck's steps stopped?)");
                return;
            }
            if (!recording)
                return;
            if (n >= cap)
            {
                overflow++;
                return;
            }
            qpc[n] = q;
            dt[n] = Time.unscaledDeltaTime;
            if (gcOk)
            {
                heap[n] = il2cpp_gc_get_heap_size();
                used[n] = il2cpp_gc_get_used_size();
            }
            il2[n] = -1;
            if (il2Ok)
            {
                try
                {
                    il2[n] = Il2CppSystem.GC.CollectionCount(0);
                }
                catch (Exception)
                {
                    il2Ok = false;                          // the rest of the run without it (the used part's drops still show)
                }
            }
            gc0[n] = GC.CollectionCount(0);
            gc1[n] = GC.CollectionCount(1);
            gc2[n] = GC.CollectionCount(2);
            mta[n] = (int)(GC.GetAllocatedBytesForCurrentThread() >> 10);
            tota[n] = (int)(GC.GetTotalAllocatedBytes(false) >> 10);
            ghq[n] = (int)GcHandles.Queued;
            ghf[n] = (int)GcHandles.Freed;
            ph[n] = (short)phase;
            if (n > 0 && gc0[n] != gc0[n - 1] && GcTrace.On)
                GcTrace.NoteMemoryInfo();                // after a .NET collection: the runtime's own numbers of it (GcTrace.cs)
            n++;
        }
        catch (Exception e)
        {
            recording = false;                              // the steps go on; Finish still puts the settings back and writes the files
            Log?.LogWarning("live check: perfab: the frame recorder stopped: " + e.Message);
        }
    }

    // ------------------------------------------------------------------ the part's steps (LiveCheck.Begin)
    internal static void AddSteps(List<Func<float>> steps, string runDir, JsonElement args, ManualLogSource log)
    {
        Log = log;
        dir = runDir;
        orderText = Str(args, "order", "off,on,tw,lw,ships,battles,battles,ships,lw,tw,on,off");
        winSec = Math.Max(1f, Num(args, "win_sec", 60f));
        settleSec = Math.Max(0.5f, Num(args, "settle_sec", 3f));
        leadSec = Math.Max(0.5f, Num(args, "lead_sec", 2f));
        hitchMs = Num(args, "hitch_ms", 60f);
        density = (int)Num(args, "density", 1f);
        gcTrace = (int)Num(args, "gctrace", 0f);
        bool census = Num(args, "census", 0f) > 0f;
        wins.Clear();
        foreach (var c in orderText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string name = c;
            int gfix = -1, gp = c.IndexOf("+g", StringComparison.Ordinal);
            if (gp >= 0)                                 // "+g0" / "+g1" (GcHandles' queue for this window), anywhere after the name
            {
                int e = gp + 2;
                while (e < c.Length && char.IsDigit(c[e]))
                    e++;
                if (int.TryParse(c.Substring(gp + 2, e - gp - 2), NumberStyles.Integer, INV, out int g))
                    gfix = g > 0 ? 1 : 0;
                name = c.Substring(0, gp) + c.Substring(e);
            }
            int lfix = -1, lp = name.IndexOf("+l", StringComparison.Ordinal);
            if (lp >= 0)                                 // "+l0" / "+l1" (LabelDefer for this window)
            {
                int e = lp + 2;
                while (e < name.Length && char.IsDigit(name[e]))
                    e++;
                if (int.TryParse(name.Substring(lp + 2, e - lp - 2), NumberStyles.Integer, INV, out int l))
                    lfix = l > 0 ? 1 : 0;
                name = name.Substring(0, lp) + name.Substring(e);
            }
            int wfix = -1, wp = name.IndexOf("+w", StringComparison.Ordinal);
            if (wp >= 0)                                 // "+w0" / "+w1" (GlyphWarm for this window)
            {
                int e = wp + 2;
                while (e < name.Length && char.IsDigit(name[e]))
                    e++;
                if (int.TryParse(name.Substring(wp + 2, e - wp - 2), NumberStyles.Integer, INV, out int wv))
                    wfix = wv > 0 ? 1 : 0;
                name = name.Substring(0, wp) + name.Substring(e);
            }
            wins.Add(new Win { k = wins.Count, name = c, values = Wanted(name), gfix = gfix, lfix = lfix, wfix = wfix });
        }
        steps.Add(() => { Begin(census); return leadSec; });
        foreach (var w in wins)
        {
            var ww = w;
            steps.Add(() => { Settle(ww); return settleSec; });
            steps.Add(() => { Measure(ww); return winSec; });
            steps.Add(() => { EndWindow(ww); return 0.05f; });
        }
        steps.Add(() => { Finish(census); return 1f; });
    }

    static string Str(JsonElement a, string key, string def) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(key, out var v)
        ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString()) : def;

    static float Num(JsonElement a, string key, float def) => float.TryParse(Str(a, key, null), NumberStyles.Float, INV, out float f) ? f : def;

    static IEnumerable<string> Keys()
    {
        foreach (var f in FEATURES)
            yield return f;
        yield return DENSITY;
    }

    static Dictionary<string, object> Wanted(string name)
    {
        int plus = name.IndexOf("+d", StringComparison.Ordinal);
        string b = plus >= 0 ? name.Substring(0, plus) : name;
        int dens = plus >= 0 && int.TryParse(name.Substring(plus + 2), NumberStyles.Integer, INV, out int dd) ? dd : density;
        string[] on;
        switch (b)
        {
            case "off": on = Array.Empty<string>(); break;
            case "on": on = FEATURES; break;
            case "tw": on = new[] { "target_window" }; break;
            case "lw": on = new[] { "log_window" }; break;
            case "ships": on = new[] { "bg_ships" }; break;
            case "battles": on = new[] { "bg_battles" }; break;
            case "bg": on = new[] { "bg_ships", "bg_battles" }; break;
            case "win": on = new[] { "target_window", "log_window" }; break;
            case "keep": return null;
            default:
                Log?.LogWarning($"live check: perfab: unknown config '{name}': the settings are left as they are for it");
                return null;
        }
        var d = new Dictionary<string, object>();
        foreach (var f in FEATURES)
            d[f] = Array.IndexOf(on, f) >= 0;
        d[DENSITY] = dens;
        return d;
    }

    static void Begin(bool census)
    {
        active = recording = restored = false;
        settingsPath = null;
        original.Clear();
        try
        {
            string pointer = Path.Combine(Paths.BepInExRootPath, "openorbit", "settings_path.txt");
            if (File.Exists(pointer))
                settingsPath = File.ReadAllText(pointer, Encoding.UTF8).Trim();
            if (!string.IsNullOrEmpty(settingsPath) && File.Exists(settingsPath))
            {
                var d = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject;
                foreach (var key in Keys())
                    original[key] = d != null && d.TryGetPropertyValue(key, out var v) && v != null ? v.ToJsonString() : null;
            }
            else
                settingsPath = null;
        }
        catch (Exception e)
        {
            settingsPath = null;
            Log?.LogWarning("live check: perfab: the settings file could not be read (" + e.Message + "): every window runs with the settings as they are");
        }
        // the frame arrays preallocated for up to 400 frames a second (the client did 229 without bots on 2026-12-09): ~42 B a frame,
        // nothing is allocated or copied while frames are recorded
        double total = leadSec + wins.Count * (settleSec + winSec + 0.5) + 30;
        cap = (int)Math.Min(2_000_000, Math.Max(20_000, total * 400));
        qpc = new long[cap];
        heap = new long[cap];
        used = new long[cap];
        dt = new float[cap];
        gc0 = new int[cap];
        gc1 = new int[cap];
        gc2 = new int[cap];
        il2 = new int[cap];
        mta = new int[cap];
        tota = new int[cap];
        ghq = new int[cap];
        ghf = new int[cap];
        ph = new short[cap];
        n = overflow = 0;
        gcFixBefore = GcHandles.Enabled;
        labelPausedBefore = LabelDefer.Paused;
        glyphPausedBefore = GlyphWarm.Paused;
        lock (evLock)
        {
            chunks.Clear();
            evCount = evDropped = 0;
            evChars = 0;
            evByPhase = new int[2 * (2 * wins.Count + 2)];
        }
        gcOk = false;
        long hs = -1, us = -1, slice = -1;
        bool inc = false;
        try
        {
            hs = il2cpp_gc_get_heap_size();
            us = il2cpp_gc_get_used_size();
            gcOk = true;
            inc = il2cpp_gc_is_incremental();
            slice = il2cpp_gc_get_max_time_slice_ns();
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: perfab: IL2CPP heap numbers " + (gcOk ? "partly " : "") + "not available: " + e.Message);
        }
        int il2Now = -1;
        il2Ok = false;
        try
        {
            il2Now = Il2CppSystem.GC.CollectionCount(0);  // the first call here (the lead phase), not in a measured window
            il2Ok = true;
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: perfab: IL2CPP collection count not available (the used part's drops only): " + e.Message);
        }
        startQ = Stopwatch.GetTimestamp();
        deadlineQ = startQ + (long)((total + 120) * Stopwatch.Frequency);
        startLocal = DateTime.Now;
        phase = -1;
        try
        {
            listener = new Listener();
            BepInEx.Logging.Logger.Listeners.Add(listener);
        }
        catch (Exception e)
        {
            listener = null;
            Log?.LogWarning("live check: perfab: no log listener (no log events in the files): " + e.Message);
        }
        string trace = "off";
        if (gcTrace > 0)
        {
            try
            {
                GcTrace.Log = Log;
                trace = GcTrace.Start(gcTrace);
            }
            catch (Exception e)
            {
                trace = "failed: " + e.Message;
            }
        }
        Log?.LogInfo("live check: perfab gc trace " + trace + "; gc handles " + GcHandles.Report());
        active = recording = true;
        Log?.LogInfo(FormattableString.Invariant(
            $"live check: perfab start: {wins.Count} windows [{orderText}], win {winSec:0.#} s, settle {settleSec:0.#} s, lead {leadSec:0.#} s, hitch {hitchMs:0} ms; clock QPC {Stopwatch.Frequency} Hz, start {startQ} = {startLocal:yyyy-MM-dd HH:mm:ss.fff}; settings {settingsPath ?? "NONE (windows run as they are)"}; before {string.Join(", ", Originals())}; il2cpp heap {hs / 1048576.0:0.0} MB, used {us / 1048576.0:0.0} MB, incremental {inc}, slice {slice / 1e6:0.##} ms, collections so far {il2Now}; frames cap {cap}"));
        if (census)
        {
            FpsProbe.Log = Log;
            Log?.LogInfo("live check: perfab census before: " + FpsProbe.Census());
        }
    }

    static void Settle(Win w)
    {
        if (!active)
            return;
        phase = 2 * w.k;
        w.settleAt = n;
        if (w.gfix >= 0)
        {
            GcHandles.Enabled = w.gfix == 1;
            GcTrace.Note("gc handles queue", GcHandles.Enabled ? "on" : "off");
            Log?.LogInfo($"live check: perfab window {w.k + 1}/{wins.Count} {w.name}: gc handles queue {(GcHandles.Enabled ? "on" : "OFF (the finalizer frees as before)")}");
        }
        if (w.lfix >= 0)
        {
            LabelDefer.Paused = w.lfix == 0;
            Log?.LogInfo($"live check: perfab window {w.k + 1}/{wins.Count} {w.name}: far labels' layout {(LabelDefer.Paused ? "OFF (laid out at once, as before)" : "held back")}");
        }
        if (w.wfix >= 0)
        {
            GlyphWarm.Paused = w.wfix == 0;
            Log?.LogInfo($"live check: perfab window {w.k + 1}/{wins.Count} {w.name}: new letters {(GlyphWarm.Paused ? "OFF (added by TMP one by one, as before)" : "added in batches")}; glyph warm: {GlyphWarm.Report()}");
        }
        string res = "kept as they are";
        if (w.values != null && settingsPath != null)
        {
            try
            {
                if (Same(w.values))                      // already so (a repeated config, or set from outside before the run): no write,
                    res = Describe(w.values) + " (unchanged: the file not written)";      // nothing rebuilt
                else
                {
                    Edit(d =>
                    {
                        foreach (var kv in w.values)
                            d[kv.Key] = kv.Value is bool b ? JsonValue.Create(b) : JsonValue.Create(Convert.ToInt32(kv.Value, INV));
                    });
                    res = Describe(w.values);
                }
                w.written = true;
            }
            catch (Exception e)
            {
                res = "NOT written (the window runs with the settings before it): " + e.Message;
            }
        }
        Log?.LogInfo($"live check: perfab window {w.k + 1}/{wins.Count} {w.name}: settings {res}");
    }

    static void Measure(Win w)
    {
        if (!active)
            return;
        w.start = n;
        w.startQ = Stopwatch.GetTimestamp();
        phase = 2 * w.k + 1;
        GcTrace.Note("measure start", $"{w.k + 1} {w.name}");
    }

    static void EndWindow(Win w)
    {
        if (!active)
            return;
        w.end = n;
        w.endQ = Stopwatch.GetTimestamp();
        phase = 2 * w.k + 2;                             // the next window's settle number (or the tail after the last one)
        GcTrace.Note("measure end", $"{w.k + 1} {w.name}");
        try
        {
            Stats(w);
            Log?.LogInfo("live check: perfab window " + Line(w));
        }
        catch (Exception e)
        {
            Log?.LogWarning($"live check: perfab window {w.k + 1}: no numbers: {e}");
        }
        Log?.LogInfo($"live check: perfab window {w.k + 1} state: {StateLine()}");
    }

    static void Finish(bool census)
    {
        if (!active)
            return;
        phase = 2 * wins.Count;
        if (census)
        {
            try { Log?.LogInfo("live check: perfab census after: " + FpsProbe.Census()); } catch (Exception) { }
        }
        Stop("finished");
    }

    // the end of a run (finished, or cut short at the deadline): recording off, the listener out, the settings back, the files written
    static void Stop(string why)
    {
        bool was = active;
        recording = false;
        active = false;
        try
        {
            if (listener != null)
                BepInEx.Logging.Logger.Listeners.Remove(listener);
        }
        catch (Exception) { }
        listener = null;
        RestoreSettings();
        if (GcHandles.Enabled != gcFixBefore)
        {
            GcHandles.Enabled = gcFixBefore;              // the wrapper handles' queue as it was before the run
            Log?.LogInfo("live check: perfab: gc handles queue back " + (gcFixBefore ? "on" : "off"));
        }
        if (GlyphWarm.Paused != glyphPausedBefore)
        {
            GlyphWarm.Paused = glyphPausedBefore;          // as before the run
            Log?.LogInfo("live check: perfab: glyph warm back " + (glyphPausedBefore ? "paused" : "on"));
        }
        Log?.LogInfo("live check: perfab: glyph warm: " + GlyphWarm.Report());
        if (LabelDefer.Paused != labelPausedBefore)
        {
            LabelDefer.Paused = labelPausedBefore;         // as before the run
            Log?.LogInfo("live check: perfab: label defer back " + (labelPausedBefore ? "paused" : "on"));
        }
        if (!was)
        {
            if (GcTrace.On)
                GcTrace.Stop(dir);
            return;
        }
        WriteFiles(why);
        if (GcTrace.On)
        {
            string t;
            try { t = GcTrace.Stop(dir); } catch (Exception e) { t = "failed: " + e.Message; }
            Log?.LogInfo("live check: perfab gc trace: " + t);
        }
        Log?.LogInfo("live check: perfab gc handles: " + GcHandles.Report());
        Summary();
        qpc = heap = used = null;                        // the frame arrays let go (~58 B a frame of the run; the next run allocates its own)
        dt = null;
        gc0 = gc1 = gc2 = il2 = null;
        mta = tota = ghq = ghf = null;
        ph = null;
    }

    // ------------------------------------------------------------------ the settings file
    static void Edit(Action<JsonObject> change)
    {
        var d = (File.Exists(settingsPath) ? JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject : null) ?? new JsonObject();
        change(d);
        string tmp = settingsPath + ".perfab.tmp";
        File.WriteAllText(tmp, d.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        for (int i = 0; ; i++)
        {
            try
            {
                File.Move(tmp, settingsPath, true);
                return;
            }
            catch (IOException) when (i < 4)
            {
                System.Threading.Thread.Sleep(25);          // the panel or the game server reading it this moment
            }
            catch (UnauthorizedAccessException) when (i < 4)
            {
                System.Threading.Thread.Sleep(25);
            }
        }
    }

    // whether the settings file holds these values already (JSON text compared: true / false / the integer)
    static bool Same(Dictionary<string, object> values)
    {
        var d = File.Exists(settingsPath) ? JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject : null;
        if (d == null)
            return false;
        foreach (var kv in values)
        {
            string want = kv.Value is bool b ? (b ? "true" : "false") : Convert.ToInt32(kv.Value, INV).ToString(INV);
            if (!d.TryGetPropertyValue(kv.Key, out var v) || v == null || v.ToJsonString() != want)
                return false;
        }
        return true;
    }

    static void RestoreSettings()
    {
        if (restored || settingsPath == null)
            return;
        restored = true;
        try
        {
            var cur = File.Exists(settingsPath) ? JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject : null;
            bool same = cur != null;
            foreach (var kv in original)
            {
                if (!same)
                    break;
                bool has = cur.TryGetPropertyValue(kv.Key, out var v) && v != null;
                same = kv.Value == null ? !has : has && v.ToJsonString() == JsonNode.Parse(kv.Value).ToJsonString();
            }
            if (same)
            {
                Log?.LogInfo("live check: perfab: settings already as before (not written): " + string.Join(", ", Originals()));
                return;
            }
            Edit(d =>
            {
                foreach (var kv in original)
                {
                    if (kv.Value == null)
                        d.Remove(kv.Key);
                    else
                        d[kv.Key] = JsonNode.Parse(kv.Value);
                }
            });
            Log?.LogInfo("live check: perfab: settings back as before: " + string.Join(", ", Originals()));
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: perfab: the settings could NOT be put back (" + e.Message + "); they were: " + string.Join(", ", Originals()));
        }
    }

    static IEnumerable<string> Originals()
    {
        foreach (var kv in original)
            yield return kv.Key + "=" + (kv.Value ?? "missing");
    }

    static string Describe(Dictionary<string, object> v)
    {
        var parts = new List<string>();
        foreach (var f in FEATURES)
            parts.Add(f + (v.TryGetValue(f, out var x) && x is bool b && b ? " on" : " off"));
        parts.Add("density " + (v.TryGetValue(DENSITY, out var dn) ? Convert.ToString(dn, INV) : "?"));
        return string.Join(", ", parts);
    }

    // ------------------------------------------------------------------ numbers
    static void Stats(Win w)
    {
        int s = Math.Max(0, w.start), e = Math.Min(w.end, n);
        int cnt = Math.Max(0, e - s);
        var ms = new double[cnt];
        double tot = 0;
        for (int i = 0; i < cnt; i++)
        {
            ms[i] = dt[s + i] * 1000.0;
            tot += dt[s + i];
        }
        var sorted = (double[])ms.Clone();
        Array.Sort(sorted);
        double Q(double q) => cnt == 0 ? 0 : sorted[Math.Min(cnt - 1, (int)(q * cnt))];
        int Over(double t)
        {
            int c = 0;
            foreach (double x in ms)
                if (x > t)
                    c++;
            return c;
        }
        double f = Stopwatch.Frequency;
        double gapMax = 0;                               // the main thread's time between two LiveCheck updates (QPC): where a stall was
        int g50 = 0, g100 = 0;
        for (int i = s + 1; i < e; i++)
        {
            double gp = (qpc[i] - qpc[i - 1]) * 1000.0 / f;
            if (gp > gapMax)
                gapMax = gp;
            if (gp > 50)
                g50++;
            if (gp > 100)
                g100++;
        }
        var longs = new JsonArray();
        for (int i = 0; i < cnt; i++)
            if (ms[i] > hitchMs && longs.Count < 300)
                longs.Add(new JsonArray(JsonValue.Create(Math.Round((qpc[s + i] - w.startQ) / f, 3)), JsonValue.Create(Math.Round(ms[i], 1)),
                                        JsonValue.Create(s + i), JsonValue.Create(qpc[s + i])));
        long uMin = long.MaxValue, uMax = 0, alloc = 0, freed = 0;
        int drops = 0;
        if (gcOk)
            for (int i = s; i < e; i++)
            {
                uMin = Math.Min(uMin, used[i]);
                uMax = Math.Max(uMax, used[i]);
                if (i > s)
                {
                    long d = used[i] - used[i - 1];
                    if (d > 0)
                        alloc += d;
                    else if (d < -262144)               // more than 256 KB given back between two frames: a collection finished
                    {
                        drops++;
                        freed -= d;
                    }
                }
            }
        // the exact IL2CPP collections in the window (-1: the count was not available)
        int il2c = cnt > 0 && il2[s] >= 0 && il2[e - 1] >= 0 ? il2[e - 1] - il2[s] : -1;
        int unity = 0, plugin = 0;
        lock (evLock)
        {
            int slot = 2 * w.k + 2;                      // the measured phase 2k+1, its slot (phase + 1)
            if (2 * slot + 1 < evByPhase.Length)
            {
                unity = evByPhase[2 * slot];
                plugin = evByPhase[2 * slot + 1];
            }
        }
        const double MB = 1048576.0;
        w.frames = cnt;
        w.sec = tot;
        w.fps = tot > 0 ? cnt / tot : 0;
        w.med = Q(0.5);
        w.p95 = Q(0.95);
        w.p99 = Q(0.99);
        w.max = cnt > 0 ? sorted[cnt - 1] : 0;
        w.o50 = Over(50);
        w.o100 = Over(100);
        w.o250 = Over(250);
        bool g = gcOk && cnt > 0;
        w.result = new JsonObject
        {
            ["k"] = w.k + 1,
            ["config"] = w.name,
            ["settings"] = w.values == null ? "kept" : Describe(w.values),
            ["written"] = w.written,
            ["settle_i"] = w.settleAt,
            ["start_i"] = s,
            ["end_i"] = e,
            ["start_qpc"] = w.startQ,
            ["end_qpc"] = w.endQ,
            ["frames"] = cnt,
            ["seconds"] = Math.Round(tot, 3),
            ["fps"] = Math.Round(w.fps, 2),
            ["median_ms"] = Math.Round(w.med, 2),
            ["p95_ms"] = Math.Round(w.p95, 2),
            ["p99_ms"] = Math.Round(w.p99, 2),
            ["max_ms"] = Math.Round(w.max, 1),
            ["over_50"] = w.o50,
            ["over_100"] = w.o100,
            ["over_250"] = w.o250,
            ["gap_max_ms"] = Math.Round(gapMax, 1),
            ["gaps_over_50"] = g50,
            ["gaps_over_100"] = g100,
            ["long"] = longs,
            ["heap_mb_start"] = g ? Math.Round(heap[s] / MB, 1) : -1,
            ["heap_mb_end"] = g ? Math.Round(heap[e - 1] / MB, 1) : -1,
            ["used_mb_min"] = g ? Math.Round(uMin / MB, 1) : -1,
            ["used_mb_max"] = g ? Math.Round(uMax / MB, 1) : -1,
            ["used_drops"] = drops,
            ["freed_mb"] = Math.Round(freed / MB, 1),
            ["alloc_mb_s"] = tot > 0 ? Math.Round(alloc / MB / tot, 2) : 0,
            ["il2cpp_gc"] = il2c,
            ["clr_gc"] = cnt > 0 ? new JsonArray(JsonValue.Create(gc0[e - 1] - gc0[s]), JsonValue.Create(gc1[e - 1] - gc1[s]),
                                                 JsonValue.Create(gc2[e - 1] - gc2[s])) : new JsonArray(),
            ["unity_log_events"] = unity,
            ["plugin_log_events"] = plugin,
            ["mt_alloc_kb_s"] = tot > 0 && cnt > 1 ? Math.Round((mta[e - 1] - mta[s]) / tot, 1) : 0,     // (2026-12-13) .NET allocations
            ["alloc_kb_s"] = tot > 0 && cnt > 1 ? Math.Round((tota[e - 1] - tota[s]) / tot, 1) : 0,
            ["gch_queued"] = cnt > 0 ? ghq[e - 1] - ghq[s] : 0,                                              // GcHandles.cs
            ["gch_freed"] = cnt > 0 ? ghf[e - 1] - ghf[s] : 0,
        };
    }

    static string Line(Win w)
    {
        var r = w.result;
        var longs = new List<string>();
        foreach (var x in (JsonArray)r["long"])
            if (longs.Count < 12)
                longs.Add(FormattableString.Invariant($"{(double)x[0]:0.00} ({(double)x[1]:0})"));
        var clr = (JsonArray)r["clr_gc"];
        int il2c = (int)r["il2cpp_gc"];
        return FormattableString.Invariant(
            $"{w.k + 1}/{wins.Count} {w.name} ({(w.values == null ? "settings kept" : (w.written ? "" : "NOT WRITTEN: ") + Describe(w.values))}): {w.frames} frames, {w.sec:0.0} s, {w.fps:0.0} fps, median {w.med:0.0} ms, p95 {w.p95:0.0}, p99 {w.p99:0.0}, max {w.max:0.0}; over 50 ms {w.o50}, over 100 ms {w.o100}, over 250 ms {w.o250}; max gap {(double)r["gap_max_ms"]:0.0} ms; long (> {hitchMs:0} ms) at s: {(longs.Count > 0 ? string.Join(", ", longs) : "none")}{(((JsonArray)r["long"]).Count > 12 ? " ..." : "")}; il2cpp heap {(double)r["heap_mb_start"]:0.0} -> {(double)r["heap_mb_end"]:0.0} MB, used {(double)r["used_mb_min"]:0.0}..{(double)r["used_mb_max"]:0.0} MB, {(int)r["used_drops"]} drops (freed {(double)r["freed_mb"]:0.0} MB), {(double)r["alloc_mb_s"]:0.0} MB/s allocated, {(il2c < 0 ? "?" : il2c.ToString(INV))} collections; .NET gc {(clr.Count == 3 ? $"{(int)clr[0]}/{(int)clr[1]}/{(int)clr[2]}" : "-")}; log events Unity {(int)r["unity_log_events"]}, plugin {(int)r["plugin_log_events"]}; .NET allocated {(double)r["mt_alloc_kb_s"]:0.0} KB/s on the main thread, {(double)r["alloc_kb_s"]:0.0} KB/s in all; gc handles queued {(int)r["gch_queued"]}, freed on the main thread {(int)r["gch_freed"]}");
    }

    static string StateLine()
    {
        var parts = new List<string>();
        void Add(string name, Func<string> f)
        {
            try { parts.Add(name + " " + Clip(f(), 900)); }
            catch (Exception e) { parts.Add(name + " failed: " + e.Message); }
        }
        Add("zoom", () => FormattableString.Invariant($"x{Zoom.factor:0.00}"));
        Add("ShipRoot", () =>
        {
            var r = GameObject.Find("ShipRoot");
            if (r == null)
                return "none";
            var t = r.transform;
            int all = t.childCount, on = 0;
            for (int i = 0; i < all; i++)
                if (t.GetChild(i).gameObject.activeSelf)
                    on++;
            return $"{all} children, {on} active";
        });
        Add("amb", BgAmbience.Report);
        Add("twin", TargetWindow.Report);
        Add("logwin", LogWindow.Report);
        Add("omega", OmegaWindowGuard.Report);
        Add("gc handles", GcHandles.Report);
        Add("label defer", LabelDefer.Report);
        Add("glyph warm", GlyphWarm.Report);
        return string.Join("; ", parts);
    }

    static void Summary()
    {
        var order = new List<string>();
        var by = new Dictionary<string, List<Win>>();
        foreach (var w in wins)
        {
            if (w.result == null)
                continue;
            if (!by.TryGetValue(w.name, out var l))
            {
                by[w.name] = l = new List<Win>();
                order.Add(w.name);
            }
            l.Add(w);
        }
        foreach (var name in order)
        {
            var l = by[name];
            double fps = 0, p99 = 0, sec = 0;
            int o50 = 0, o100 = 0;
            var each = new List<string>();
            foreach (var w in l)
            {
                fps += w.fps;
                p99 += w.p99;
                sec += w.sec;
                o50 += w.o50;
                o100 += w.o100;
                each.Add(w.fps.ToString("0.0", INV));
            }
            double min = Math.Max(sec / 60.0, 1e-9);
            Log?.LogInfo(FormattableString.Invariant(
                $"live check: perfab summary {name}: {l.Count} windows, {fps / l.Count:0.0} fps ({string.Join(" / ", each)}), p99 {p99 / l.Count:0.0} ms, per minute {o50 / min:0.0} frames over 50 ms, {o100 / min:0.0} over 100 ms"));
        }
    }

    // ------------------------------------------------------------------ files (written once, after the last window)
    // streamed in 64 KB pieces (2026-12-13): one string of a whole run (300k frames x 64 characters) plus its copy would ask the 32-bit
    // process for ~80 MB at once
    static void WriteFiles(string why)
    {
        try
        {
            var enc = new UTF8Encoding(false);
            using (var fw = new StreamWriter(Path.Combine(dir, "perfab_frames.csv"), false, enc, 1 << 16))
            {
                var sb = new StringBuilder(1 << 16);
                sb.Append("i,phase,qpc,dt_ms,heap,used,gc0,gc1,gc2,il2gc,mta,tota,ghq,ghf\n");
                for (int i = 0; i < n; i++)
                {
                    sb.Append(i.ToString(INV)).Append(',').Append(ph[i].ToString(INV)).Append(',').Append(qpc[i].ToString(INV)).Append(',')
                      .Append((dt[i] * 1000.0).ToString("0.###", INV)).Append(',').Append(heap[i].ToString(INV)).Append(',')
                      .Append(used[i].ToString(INV)).Append(',').Append(gc0[i].ToString(INV)).Append(',').Append(gc1[i].ToString(INV)).Append(',')
                      .Append(gc2[i].ToString(INV)).Append(',').Append(il2[i].ToString(INV)).Append(',').Append(mta[i].ToString(INV)).Append(',')
                      .Append(tota[i].ToString(INV)).Append(',').Append(ghq[i].ToString(INV)).Append(',').Append(ghf[i].ToString(INV)).Append('\n');
                    if (sb.Length > 60000)
                    {
                        fw.Write(sb);
                        sb.Clear();
                    }
                }
                fw.Write(sb);
            }
            int evN, evD;
            using (var ew = new StreamWriter(Path.Combine(dir, "perfab_events.csv"), false, enc, 1 << 16))
            {
                var sb = new StringBuilder(1 << 16);
                sb.Append("qpc,frame,phase,level,source,text\n");
                lock (evLock)
                {
                    evN = evCount;
                    evD = evDropped;
                    for (int i = 0; i < evCount; i++)
                    {
                        var ev = chunks[i / EV_CHUNK][i % EV_CHUNK];
                        sb.Append(ev.q.ToString(INV)).Append(',').Append(ev.frame.ToString(INV)).Append(',').Append(ev.phase.ToString(INV)).Append(',')
                          .Append(ev.level.ToString()).Append(',').Append(Csv(ev.source)).Append(',').Append(Csv(ev.text)).Append('\n');
                        if (sb.Length > 60000)
                        {
                            ew.Write(sb);
                            sb.Clear();
                        }
                    }
                }
                ew.Write(sb);
            }
            var before = new JsonObject();
            foreach (var kv in original)
                before[kv.Key] = kv.Value == null ? null : JsonNode.Parse(kv.Value);
            var arr = new JsonArray();
            foreach (var w in wins)                           // a copy: a node can have one parent only (.NET 6 has no DeepClone)
                arr.Add(w.result != null ? JsonNode.Parse(w.result.ToJsonString()) : new JsonObject { ["k"] = w.k + 1, ["config"] = w.name, ["measured"] = false });
            var root = new JsonObject
            {
                ["what"] = "LiveCheck perfab (PerfAb.cs): A/B windows without screenshots",
                ["stopped"] = why,
                ["order"] = orderText,
                ["win_sec"] = winSec,
                ["settle_sec"] = settleSec,
                ["lead_sec"] = leadSec,
                ["hitch_ms"] = hitchMs,
                ["qpc_frequency"] = Stopwatch.Frequency,
                ["start_qpc"] = startQ,
                ["start_local"] = startLocal.ToString("yyyy-MM-dd HH:mm:ss.fff", INV),
                ["frames"] = n,
                ["frames_cap"] = cap,
                ["frames_overflow"] = overflow,
                ["events"] = evN,
                ["events_dropped"] = evD,
                ["il2cpp_numbers"] = gcOk,
                ["il2cpp_collections"] = n > 0 && il2[0] >= 0,
                ["settings_file"] = settingsPath,
                ["settings_before"] = before,
                ["screen"] = $"{Screen.width}x{Screen.height}",
                ["windows"] = arr,
            };
            File.WriteAllText(Path.Combine(dir, "perfab_windows.json"), root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), enc);
            Log?.LogInfo($"live check: perfab done ({why}): perfab_frames.csv ({n} frames{(overflow > 0 ? $", {overflow} past the cap" : "")}), perfab_events.csv ({evN} events{(evD > 0 ? $", {evD} dropped" : "")}), perfab_windows.json in {dir}");
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: perfab: files not written: " + e);
        }
        finally
        {
            lock (evLock)                                    // the texts let go (the next run starts empty anyway)
            {
                chunks.Clear();
                evCount = 0;
                evChars = 0;
            }
        }
    }

    static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " | ") + "\"";

    static string Clip(string s, int max) => s == null ? "" : s.Length <= max ? s : s.Substring(0, max) + " ...";
}
