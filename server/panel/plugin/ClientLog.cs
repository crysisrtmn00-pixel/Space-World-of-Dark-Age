// The client's own debug lines off (2026-12-13, user: "также вижу что есть фризы, исправь"). The client logs every missile, ship, drone,
// cargo box and ship skin it creates or removes with UnityEngine.Debug.Log: DarkOrbit.LogHelper.LogColor ("[developLog]: Create missile",
// "Create a drone", "Add display object", "Remove ship", "ship skin" ...; no switch of its own: it always builds the line and logs it) and
// plain Debug.Log calls ("CreateShip ShipCreateCommand", "RefreshHP ... not added on NumericComponent", "Add tospaceship UnitIDComponent",
// "Remove mineral success"). Each one is written with its stack trace to the client log (-logFile: server/logs/client.log): in the 500-bot
// test of 2026-12-13 that was ~40,000 entries and ~50 MB an hour, ~95 % of the log, and in a crowd hundreds of them in one frame (an IL2CPP
// stack walk and a file write each). Every long frame of that morning's live benchmark passes (the 2026-12-09 replica and Spaceball) came
// with such a burst.
// The panel setting "Client debug log" (Developer group, client_debug_log, off by default) decides. Off: Unity's logger drops messages of
// type Log (Debug.unityLogger.filterLogType = Warning, so Logger.IsLogTypeAllowed refuses them before any formatting, stack trace or file
// write); warnings, errors, asserts and exceptions are logged as before. On: the client's default (Log) comes back. Read live (PanelSettings,
// looked at once a second); the plugin's own log (BepInEx LogOutput.log) is not affected.
// (2026-12-13, live benchmark) Two more pieces of TextMeshPro work nobody sees, in the same look:
//   * its missing-letter warnings ("The character with Unicode value Ԍ was not found in the [ARIALUNI SDF] font asset or any
//     potential fallbacks ...", a warning with its stack trace for every label drawn with such a letter: 1,637 in 50 minutes of the 500-bot
//     test, bot names and clan tags, _nameLable / _clanLable; two long frames of 122 ms came with four of them inside) are off with the
//     setting off (TMP_Settings.m_warningsDisabled, the client's own value back with it on);
//   * kerning lookups for letters added at run time: every new letter in a dynamic font (a new bot name) queued the font for
//     UpdateGlyphAdjustmentRecords, which asks the font file for the pairs of all its letters (FontEngine.GetGlyphPairAdjustmentRecords:
//     11 % of the long frames' samples in the sampled crowd, none in normal frames). TMP_Settings.m_GetFontFeaturesAtRuntime is set false
//     (always: letters added at run time then go without kerning pairs, which these fonts barely have).
using System;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

public class ClientLog : MonoBehaviour
{
    public ClientLog(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string SETTING = "client_debug_log";
    const bool DEFAULT = false;                     // = settings.py's default
    static UnityEngine.Logger logger;               // Debug.unityLogger: the client's one logger, kept (no new wrapper at each look)
    static long next;                               // Environment.TickCount64 of the next look
    static int set, kept, failed;                   // filter changes made / looks that found it as wanted / failures
    static string last = "not looked at yet";
    static TMP_Settings tmp;                        // TMP's settings asset (kept)
    static int tmpWarnOwn = -1;                     // the client's own m_warningsDisabled (-1: not read yet; 0 / 1)
    static string tmpSaid = "not looked at yet";
    static int tmpFailed;

    void Update()
    {
        long now = Environment.TickCount64;         // a managed clock: no il2cpp call in the frames between the looks
        if (now < next)
            return;
        next = now + 1000;
        try
        {
            Look();
        }
        catch (Exception e)
        {
            last = "failed: " + e.Message;
            if (failed++ < 5)
                Log?.LogWarning("client log: " + e.Message);
        }
    }

    static void Look()
    {
        bool on = PanelSettings.Flag(SETTING, DEFAULT);
        try
        {
            Text(on);
        }
        catch (Exception e)
        {
            tmpSaid = "failed: " + e.Message;
            if (tmpFailed++ < 5)
                Log?.LogWarning("client log: TextMeshPro settings: " + e.Message);
        }
        if (logger is null || logger.Pointer == IntPtr.Zero)
        {
            // the ILogger interface's interop class has no filterLogType: the object is Unity's own Logger class
            logger = Debug.unityLogger?.TryCast<UnityEngine.Logger>();
            if (logger is null)
                throw new InvalidOperationException("Debug.unityLogger is not a UnityEngine.Logger");
        }
        var want = on ? LogType.Log : LogType.Warning;
        var was = logger.filterLogType;
        if (was == want)
        {
            kept++;
            last = on ? "debug lines logged (the client's default)" : "debug lines dropped (warnings, errors and exceptions logged)";
            return;
        }
        logger.filterLogType = want;
        set++;
        last = on ? "debug lines logged (the client's default)" : "debug lines dropped (warnings, errors and exceptions logged)";
        if (set <= 20)
            Log?.LogInfo($"client log: {last} (filter {was} -> {want}; panel setting {SETTING} {(on ? "on" : "off")})");
    }

    // TextMeshPro: missing-letter warnings with the setting (off: none; on: the client's own value), kerning lookups at run time off
    static void Text(bool on)
    {
        if (tmp is null || tmp.m_CachedPtr == IntPtr.Zero)
        {
            tmp = TMP_Settings.instance;                // TMP loads "TMP Settings" from Resources on first use (the client's texts did long ago)
            if (tmp is null)
            {
                tmpSaid = "no TMP settings";
                return;
            }
        }
        bool warnOff = tmp.m_warningsDisabled;
        if (tmpWarnOwn < 0)
            tmpWarnOwn = warnOff ? 1 : 0;
        bool wantOff = on ? tmpWarnOwn == 1 : true;
        string said = null;
        if (warnOff != wantOff)
        {
            tmp.m_warningsDisabled = wantOff;
            said = $"missing-letter warnings {(wantOff ? "off" : "on")}";
        }
        if (tmp.m_GetFontFeaturesAtRuntime)
        {
            tmp.m_GetFontFeaturesAtRuntime = false;
            said = (said != null ? said + ", " : "") + "kerning lookups for letters added at run time off";
        }
        tmpSaid = $"missing-letter warnings {(tmp.m_warningsDisabled ? "off" : "on")} (the client's own: {(tmpWarnOwn == 1 ? "off" : "on")}), "
                  + $"kerning lookups at run time {(tmp.m_GetFontFeaturesAtRuntime ? "on" : "off")}";
        if (said != null)
            Log?.LogInfo("client log: TextMeshPro: " + said);
    }

    // LiveCheck
    internal static string Report()
    {
        string now;
        try
        {
            now = logger is null ? "not read yet" : logger.filterLogType.ToString();
        }
        catch (Exception e)
        {
            now = "unreadable (" + e.Message + ")";
        }
        return $"{last}; filter now {now}, setting {(PanelSettings.Flag(SETTING, DEFAULT) ? "on" : "off")}, changed {set}x, kept {kept}x, failed {failed}x; "
               + $"TextMeshPro: {tmpSaid}";
    }
}
