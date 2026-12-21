// The save's panel settings that the plugin's own features follow (2026-11-28: the P.E.T. kamikaze key, the EMP / Smart Bomb / Insta-Shield
// effect style). PLAY writes the save's settings file path to BepInEx/openorbit/settings_path.txt (VacuumKeys writes "box_vacuum" there);
// the file is read again when it changes, looked at no more than once a second, so a change on the panel applies in the running game.
// (2026-12-13, freeze audit) No file work on the game's thread any more: the once-a-second look (settings_path.txt read, the settings file's
// write time, a JSON parse on a change) ran inside whichever caller came first after the second was up (PetKamikazeKey every frame,
// TargetWindow / LogWindow / BgAmbience / EffectStyle a few times a second), plus a Time.unscaledTime read (an il2cpp_runtime_invoke) on
// every call; 0.1-0.3 ms a second normally and 10-50+ ms frames when the disk was busy (server saves, LiveCheck screenshots, Defender).
// Now a background thread looks once a second and publishes the parsed settings through a volatile field; Flag / Level only read that
// field. The very first call still reads the file itself (once, on the calling thread), so the first answers come from the file, as
// before, not from the defaults. Toggle still reads and writes the file itself and publishes what it wrote at once (the old code re-read
// it at the next call), so a Flag right after a Toggle sees the new value.
using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using BepInEx;

namespace OpenOrbit;

static class PanelSettings
{
    static readonly object gate = new();
    static volatile JsonObject data;                     // the last settings read (null: none, or not a JSON object)
    static string file;                                  // the settings file settings_path.txt named at the last look (under gate)
    static string stampFile;                             // the file `data` was read from and its write time then (under gate)
    static DateTime stamp = DateTime.MinValue;
    static int generation;                               // Toggle's writes: a look begun before one does not publish (under gate)
    static int started;                                  // the watcher runs (1)

    static string Pointer() => Path.Combine(Paths.BepInExRootPath, "openorbit", "settings_path.txt");

    static JsonObject Data()
    {
        if (Volatile.Read(ref started) == 0)
            Start();
        return data;
    }

    // the first call: one look on the caller's thread, then the watcher thread takes over (a plain managed thread: it never touches
    // the game's objects, only files and JSON)
    static void Start()
    {
        lock (gate)
        {
            if (started != 0)
                return;
            try
            {
                Look();
            }
            catch (Exception)
            {
            }
            try
            {
                new Thread(Watch) { IsBackground = true, Name = "openorbit panel settings", Priority = ThreadPriority.BelowNormal }.Start();
            }
            catch (Exception)
            {
            }
            Volatile.Write(ref started, 1);
        }
    }

    static void Watch()
    {
        while (true)
        {
            Thread.Sleep(1000);
            try
            {
                Look();
            }
            catch (Exception)
            {
                // the file was being written or is not valid JSON: looked at again in a second (the old code waited for the next change)
            }
        }
    }

    // settings_path.txt, then the file it names: parsed again when its write time (or the file) changed
    static void Look()
    {
        int gen;
        string f;
        string was;
        DateTime wasStamp;
        lock (gate)
        {
            gen = generation;
            f = file;
            was = stampFile;
            wasStamp = stamp;
        }
        string pointer = Pointer();
        if (File.Exists(pointer))
            f = File.ReadAllText(pointer, Encoding.UTF8).Trim();
        if (string.IsNullOrEmpty(f) || !File.Exists(f))
        {
            lock (gate)
                if (gen == generation)
                    file = f;
            return;                                      // no settings file: the last settings stay
        }
        var ts = File.GetLastWriteTimeUtc(f);
        if (ts == wasStamp && f == was)
        {
            lock (gate)
                if (gen == generation)
                    file = f;
            return;
        }
        var parsed = Parse(File.ReadAllText(f, Encoding.UTF8));
        lock (gate)
        {
            if (gen != generation)
                return;                                  // Toggle wrote meanwhile: its settings stand
            data = parsed;
            file = f;
            stampFile = f;
            stamp = ts;
        }
    }

    // a JSON object with its properties made here (JsonObject builds them on the first read: not on the game's thread later)
    static JsonObject Parse(string text)
    {
        var d = JsonNode.Parse(text) as JsonObject;
        if (d != null)
            _ = d.Count;
        return d;
    }

    // a 'level' setting (the index of its option) or def
    internal static int Level(string key, int def)
    {
        var d = Data();
        if (d != null && d[key] is JsonValue v)
        {
            if (v.TryGetValue(out int i))
                return i;
            if (v.TryGetValue(out double x))
                return (int)x;
        }
        return def;
    }

    internal static bool Flag(string key, bool def)
    {
        var d = Data();
        return d != null && d[key] is JsonValue v && v.TryGetValue(out bool b) ? b : def;
    }

    // switches an on/off setting in the save's settings file (2026-12-08: the target HP / shield line on I, TargetInfoKey.cs); read from the
    // file itself (not the cache), written atomically like VacuumKeys; the game server picks the change up within a second. -> the new value,
    // null when there is no settings file (the game was not started from the panel)
    // (2026-12-21) `to`: set the setting to that value instead of switching it (the auto-lock: Ё off, Q on); no write when it already is
    internal static bool? Toggle(string key, bool def, bool? to = null)
    {
        string pointer = Pointer();
        if (!File.Exists(pointer))
            return null;
        string path = File.ReadAllText(pointer, Encoding.UTF8).Trim();
        if (string.IsNullOrEmpty(path))
            return null;
        JsonObject d = null;
        if (File.Exists(path))
            d = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject;
        d ??= new JsonObject();
        bool cur = d[key] is JsonValue v && v.TryGetValue(out bool b) ? b : def;
        if (to.HasValue && to.Value == cur)
            return cur;
        d[key] = to ?? !cur;
        string text = d.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        string tmp = path + ".plugin.tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, path, true);
        // (2026-12-13) what was written is the settings now, at once (the old code re-read the file at the next call); a look of the
        // watcher that began before this write is not published
        JsonObject now = null;
        try
        {
            now = Parse(text);
        }
        catch (Exception)
        {
        }
        DateTime ts = DateTime.MinValue;
        try
        {
            ts = File.GetLastWriteTimeUtc(path);
        }
        catch (Exception)
        {
        }
        lock (gate)
        {
            generation++;
            data = now;
            file = path;
            stampFile = path;
            stamp = ts;
        }
        return !cur;
    }
}
