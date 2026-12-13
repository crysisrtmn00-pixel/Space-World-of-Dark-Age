// The Log tab with its gains strip (user request 2026-12-12: "найди на моем пк клиент и извлечь из него таргет и лог и бэкграунд бои
// и бэкграунд корабли и добавь комне в space world с возможностью отключение"): the reference client's Log rebuilt in code from its measured settings
// (nothing of the reference client is in it; the shapes are drawn by HudKit.cs, the icons are the client's own "Items" pictures).
//   * A tab at the top centre right under the client's two rows of menu icons (y 100; row 2 ends at y 94; draggable by the tab; its place
//     in BepInEx/openorbit/log_tab.txt): "Log", with the unread entries "Log  12" (99+) in the glow colour, the alert colour after a
//     high-priority line; a short flash on every new entry. While the tab hangs over the client's own message lines (InstantLog: the top
//     centre's 300-unit column, newest on top, a kill and a cargo box reach y 200) they go below everything it shows (ClientLines.cs);
//     dragged away, hidden, out of space or switched off, they are back at their own place.
//   * The gains strip in the tab while the drawer is closed: one chip per currency or item (credits, uridium, experience, honor first, in
//     their colours, then ores and items in white in the order they came), each the total since the strip appeared, counting up to it, a
//     small falling "+N" for every later gain (gains within 0.15 s are one), at most two rows; 4 s after the last gain the strip fades and
//     its totals start again.
//   * A note in the tab for the log-only lines the screen does not show (the client's 'LO' lines, the welcome line): 4 s. A big centre
//     text (MessageHelper.AddGlobalNotification) is also logged as 'LO' right after it: a history row, no note (it was on the screen).
//   * The server's target line ("Spinel: HP 8 208 / 40 000 · Shield …", world.target_info_tick, up to once a second): one row per
//     target that keeps its last numbers, without a new unread count each second (2026-12-13: the server now says it on the screen only;
//     the merge stays for an older server).
//   * A click on the tab opens the drawer (400 x 204, slides down in 0.22 s): up to 200 rows "HH:mm:ss" + text, a gain row with the
//     client's icons ("+1.600 Credits  +30 Prometium"), gains within 0.4 s in one row, a new row flashes; the mouse wheel scrolls it. A
//     click on the tab closes it. The first row after a login (HudKit counts the client's own LoginRequests, not the map changes):
//     "Welcome to <the build's name>" (BepInEx/openorbit/build_name.txt, which the panel writes at PLAY; else Space World of Dark Age).
//   * Fixes 2026-12-13 (review): the tab's title was not drawn (its box was lower than a line), a welcome line after every jump and two at
//     the first login, the strip sat 3 units above the tab (now centred in it and clipped to it like the reference's content clip), the
//     tab under the client's message lines, and no Unity call on an idle frame but the mouse button (own clock, Unity values kept here).
//   * Second fix 2026-12-13: at y 132 the tab still sat in the middle of a kill's burst of lines (they have no fixed bottom): it is back
//     under the menu (y 100, a new place file, so the places saved during the tests are not read) and the client's lines go below it. The
//     client's map build (crash review): the icons are names tried in order and loaded only when HudKit allows a load (never inside the
//     client's own gain handlers, never while a map is built; a refused one is tried again at the next layout, never taken as missing); the
//     tab is built on a settled map; on a new map the strip and the history rows take their icons anew.
//   * Freeze audit 2026-12-13 (only faster, the same look): opening the drawer built or refilled up to 30 rows a frame (several frames of
//     15-30 ms with 200 entries) and every jump refilled them all again. Now the history is virtual: a row's height is measured without a
//     row (hidden measurers, part widths kept by their text), only the rows in the history's 184 units have objects (about 13, from a
//     pool; the others inactive), at most ROWS_PER_FRAME filled a frame, the newest first; a row's place is written only when it moved;
//     the rows sit on a canvas of their own; a new map only swaps the pictures of the rows shown (no text set, no measuring). Fades (the
//     falling "+N", the title, the note, the flashes, the top line) go through CanvasGroups (no text mesh rebuilt for an alpha); the
//     chips count at 10 texts a second; a chip's width is measured once per text. The pictures are painted ahead on a worker (HudKit).
// Feeds: every line of the client's own log (UINoticeSystem.LogMessage, the sink of its native Log window, which stays as it is) for text
// entries, its type from MessageHelper.ShowLog / ShowLogByKey; the gains from the server's gain lines (BoxCollectResponseAssemblyHelper.
// AssembleBoxCollectResponse: 0|LM|ST|CRE / URI / EP / HON / LOT / BAT / ROK / RL / XEN / LOG / JV / PFL / JPE) and the cargo box ores
// (LmCollectResourcesHandler.Handle) and the server's gather lines sent as localized log messages (SetAttributeAssemblyHelper.
// AssembleLocalizedLogMessage: 0|A|STM|log_msg_gather_extra-energy_[s_|p_]collected / _repair-voucher_[s|p] / _mine_[s|p], %COUNT% and
// %TYPE%; 2026-12-13: Galaxy Gate energy comes so, its count is not in the client's XEN line); the client's own text line of a gain comes
// in the same call and is left out (no gain twice).
// The panel setting "log_window" (Interface) removes all of it or brings it back within a second.
// The client's own on-screen line of each gain (2026-12-13, user: "убери эти надписи" with a screenshot of "Получено 1400 URI!", "Получена
// доп. энергия (x 40) для генератора межгалактических ворот." and twice "Получено лазерных боеприпасов: 60, тип: MCB-25" under the strip) is
// left out while the tab shows: InstantLogComponentSystem.AddMessage is skipped for a line made inside a gain's call (the same InGain that
// keeps it out of the history; a line coming a moment later is known by the gain's number). The gain is in the strip and the log, the
// client's own Log window still lists it, every other line (warnings, a box too big, quests ...) shows as before. The panel setting
// "gain_lines" (Interface, off by default) shows them again; with the tab off, not built or not in space they always show.
using System;
using System.Collections.Generic;
using System.Globalization;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using net.bigpoint.darkorbit.com.module;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public class LogWindow : MonoBehaviour
{
    public LogWindow(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    internal const string SETTING = "log_window";
    internal const string LINES_SETTING = "gain_lines";        // (2026-12-13) the client's own gain lines on the screen too (default off)
    // (2026-12-13) a new place file: the places saved in log_window.txt during the 2026-12-12 tests are not read
    const string ROOT = "openorbit_log_window", PLACE = "log_tab", BUILD_NAME = "Space World of Dark Age";
    // top centre, right under the two rows of menu icons (row 2 ends at y 94; one unit is one pixel at every resolution); the client's
    // message lines there go below the tab (ClientLines.cs: at y 132 the tab sat in the middle of a kill's burst, which reaches y 200)
    static readonly Vector2 DEFAULT_POS = new(0f, -100f);
    // the lip under the tab's middle reaches 7 units below the tab (Art.LIP); the client's lines start this far below that
    const float LIP_DEPTH = 7f, LINES_GAP = 4f;

    // the measured tab and drawer (LogSettings)
    const float TAB_W = 96f, TAB_H = 20f, CUT = 8f, SIDE = 48f, NOTE_H = 18f, MAX_TAB = 620f, MARGIN = 12f, LINE = 2f;
    const float DRAWER_W = 400f, DRAWER_H = 204f, DRAWER_PAD = 10f;
    const float GAIN_HOLD = 4f, NOTE_HOLD = 4f, ALERT_HOLD = 7f, DRAWER_SEC = 0.22f, EASE = 12f, PULSE = 1.1f, BODY_A = 0.94f;
    const int UNREAD_CAP = 99;
    // the strip ((2026-12-13) a counting chip's text 10 times a second at most: was 20)
    const float ROW = 22f, CHIP_GAP = 18f, TEXT_EVERY = 0.1f, DELTA_BATCH = 0.15f, DELTA_LIFE = 0.9f, DELTA_Y = 12f, DELTA_DROP = 9f;
    const float COUNT_RATE = 9f, POP_SEC = 0.5f, POP_LIFT = 2f, CUR_ICON = 14f, ITEM_ICON = 18f, ICON_GAP = 5f;
    const int MAX_ROWS = 2;
    // the history
    const float STAMP_W = 58f, TEXT_W = 322f, LINE_H = 15f, ROW_GAP = 3f, FLOW_GAP = 14f, GROUP_SEC = 0.4f, FLASH_SEC = 1.4f, FLASH_A = 0.28f;
    const float HIST_W = 380f, HIST_H = 184f, H_CUR_ICON = 11f, H_ITEM_ICON = 14f, H_ICON_GAP = 4f, SCROLL = 30f;
    // (2026-12-13, freeze audit) the virtual history: rows filled a frame (was 30 built), TMP measurings a frame for the entries out of view
    // (a text's height or a part's width not measured before; those in view are always measured), and the units round the history's 184
    // that still count as in view (a row's flash reaches 1 unit above and below it)
    const int MAX_ENTRIES = 200, ROWS_PER_FRAME = 6, MEASURE_PER_FRAME = 24;
    const float VIEW_PAD = 1f;

    static readonly Color TEXT = HudKit.Col(0xFFFFFF), DIM = HudKit.Col(0x8FA9BB), FRAME = HudKit.Col(0x287490), GLOW = HudKit.Col(0x6FD3FF),
        ALERT = HudKit.Col(0xFFB347), BODY = HudKit.Col(0x101C24, BODY_A), EURO = HudKit.Col(0xF5C542);

    // ------------------------------------------------------------ what a gain is
    sealed class Kind
    {
        internal string Key, Lang, Name, Glyph;
        internal string[] IconNames;                        // the client's pictures to try, in order (the first the Items atlas has)
        internal int Order, Decimals;
        internal bool Currency;
        internal Color Color = TEXT;
        internal Func<string> Naming;
        // the client's picture, looked up when drawn (never in the client's own handlers): loaded again if its atlas was released; null and
        // `waiting` while HudKit refuses a load (a map is being built: Animate lays out again once loads are allowed)
        internal Sprite IconNow(out bool waiting) => HudKit.FirstIcon(IconNames, out waiting);
        internal Sprite Icon => HudKit.FirstIcon(IconNames, out _);
    }

    sealed class Part
    {
        internal Kind Kind;
        internal long Amount;
    }

    sealed class Entry
    {
        internal string Stamp, Text, Head;                  // Head: the target's name of a server target line (else null)
        internal float At;
        internal List<Part> Parts;
        internal Row View;                                  // its row while it is in view (2026-12-13: the history is virtual)
        internal bool Changed;                              // new text or amounts: measured and filled again
        // (2026-12-13) measured without a row: its height (-1: not yet), its place from the content's top, a gain row's parts laid out;
        // Refill: its row shows old content; the flash decided when it first showed (from its time, as when its row was made)
        internal float H = -1f, Y, FlashFrom = -10f;
        internal PartLay[] Lay;
        internal bool Refill, Seen;
        internal int Epoch;                                 // the layoutEpoch it was laid out in (a gain entry: names and pictures)
    }

    // a gain row's part as measured (2026-12-13): what it shows and where (the row's fill writes these, measuring nothing)
    sealed class PartLay
    {
        internal Kind Kind;
        internal string Text;
        internal Sprite Icon;
        internal float X, Y, Iw, Ih, Tw;
    }

    sealed class Chip
    {
        internal Kind Kind;
        internal int Seq, RowIndex;
        internal long Total, ShownInt = long.MinValue;
        internal double Shown;
        internal float PopAt = -10f, PendingAt, TextAt, X, W, IconW, IconH, Lift;
        internal long Pending;
        internal bool Visible;
        internal ChipView View;
    }

    sealed class ChipView
    {
        internal GameObject Go;
        internal RectTransform Rt, IconRt, AmountRt;
        internal Image Icon;
        internal Sprite Shown;                              // the picture given to Icon (a later layout gives a new one)
        internal TextMeshProUGUI Glyph, Amount;
        // (2026-12-13) as last written (no activeSelf / enabled read, no colour set again per layout)
        internal bool On, IconOn, GlyphOn;
        internal Kind ColorOf;
    }

    sealed class Delta
    {
        internal GameObject Go;
        internal RectTransform Rt;
        internal TextMeshProUGUI Text;
        internal CanvasGroup Group;                         // (2026-12-13) its fade: no text mesh rebuilt a frame
        internal float Start, X, Y;
        internal Color Color, TextColor;                    // TextColor: the text's colour as last set
        internal bool Live;
    }

    sealed class Row
    {
        internal GameObject Go;
        internal RectTransform Rt, FlashRt, TextRt;
        internal TextMeshProUGUI Stamp, Text;
        internal Image Flash;
        internal CanvasGroup FlashGroup;                    // (2026-12-13) the flash's fade
        internal readonly List<PartView> Parts = new();
        // (2026-12-13) as last written: its place (NaN: none yet), its flash on, its text object active
        internal float SetY = float.NaN;
        internal bool FlashOn, TextOn = true;
    }

    sealed class PartView
    {
        internal GameObject Go;
        internal RectTransform Rt, IconRt, AmountRt;
        internal Image Icon;
        internal TextMeshProUGUI Glyph, Amount;
        internal bool On = true;                            // (2026-12-13) Go's active state as last set
    }

    // ------------------------------------------------------------ state
    static bool on = true, inSpace, shown;
    static bool gainLines;                                  // (2026-12-13) the panel's gain_lines: the client's own gain lines stay on the screen
    static bool lineSync;                                   // a gain's on-screen line was seen inside the gain's call (the usual way)
    static int linesLeftOut, linesLeftLate;
    static float nextSetting, nextCheck, nextBuild, lastNow;
    static int said;

    static readonly List<Entry> entries = new();
    static readonly Dictionary<string, Kind> kinds = new(StringComparer.Ordinal);
    static readonly List<Chip> chips = new();
    static readonly List<ChipView> chipPool = new();
    static readonly List<Delta> deltas = new();
    static readonly List<Row> rowPool = new();
    static readonly List<Entry> flashing = new();           // (2026-12-13) entries whose flash runs (their row, while in view, shows it)
    static int chipSeq, unread, welcomedAt = -1, loginIndex = -1;
    static bool alert, stripOn, layoutDirty, rowsDirty;
    static float holdUntil, stripAlpha, pulseFrom = -10f;
    static string note;
    static bool noteAlert;
    static float noteUntil, noteAlpha, noteW;
    // the drawer
    static bool open;
    static float drawerP, scroll, contentH;
    static bool stick = true;
    // the tab's size, eased
    static float tabW = TAB_W, tabH = TAB_H, wantW = TAB_W, wantH = TAB_H;
    static int shownUnread = -1;
    static string shownLang;
    static bool shownAlert, titleDirty = true;
    static Color lineColor, titleRgb;
    // what was last written to Unity, kept here (reading a colour, an alpha or activeSelf back is an il2cpp call and a boxed value: an idle
    // frame asks Unity nothing but the mouse button)
    static float titleA = 1f, noteA = -1f, flashA, groupA, topA = 1f;
    static bool noteShown, flashAlert;
    // (2026-12-13) the colour the note and the tab's flash were last given (-1 none yet, 0 the usual, 1 the alert): their alpha is their
    // group's, the colour itself is set only when it changes
    static int noteHue = -1, flashHue = -1;
    // the content's size and place as last written (NaN: not yet)
    static float shownScroll = float.NaN, shownContentH = float.NaN;
    static bool iconCheck, paintedAhead;                    // iconCheck: a new map, the rows in view take their pictures anew
    // a text's width as measured (2026-12-13: a chip's total and a history part's text, each measured once: TMP lays a text out to measure)
    static readonly Dictionary<string, float> chipWidths = new(StringComparer.Ordinal), partWidths = new(StringComparer.Ordinal);

    // the objects (all rebuilt when the root is gone)
    static RectTransform root, parentRt, viewport, drawer, history, content, tab, strip, deltaRoot, lipRt, fillRt, arrowRt, topLineRt;
    static GameObject rootGo, drawerGo, noteGo;
    static Image tabFill, tabLine, lipFill, lipLine, flashFill, flashLip, arrow, topLine, drawerLine;
    static TextMeshProUGUI title, noteText;
    static CanvasGroup stripGroup, deltaGroup;
    // (2026-12-13) the fades' groups (an alpha without a text mesh or an image rebuilt) and the history's hidden measurers
    static CanvasGroup titleGroup, noteGroup, flashFillGroup, flashLipGroup, topLineGroup;
    static TextMeshProUGUI measureText, measurePart;
    static Camera cam;
    static bool pressed, moved;
    static Vector3 pressAt;
    static Vector2 dragFrom, dragStart;
    static Vector2 rootPos;                                 // the root's anchored place as last written (the client's lines follow it)
    static int seenEpoch = -1;                              // HudKit.MapEpoch the icons were taken in
    static bool iconWait;                                   // a chip or a row went without its picture (a load refused): taken again
    static float nextIconTry;

    // ------------------------------------------------------------ hooks
    internal static void Apply(Harmony h)
    {
        int n = 0;
        var sink = AccessTools.Method(typeof(UINoticeSystem), nameof(UINoticeSystem.LogMessage));
        if (sink == null)
            throw new MissingMethodException("UINoticeSystem.LogMessage");
        h.Patch(sink, postfix: new HarmonyMethod(typeof(LogWindow), nameof(Logged)));
        n++;
        var show = AccessTools.Method(typeof(MessageHelper), nameof(MessageHelper.ShowLog));
        if (show != null)
        {
            h.Patch(show, prefix: new HarmonyMethod(typeof(LogWindow), nameof(TypeOfLine)), finalizer: new HarmonyMethod(typeof(LogWindow), nameof(TypeDone)));
            n++;
        }
        var byKey = AccessTools.Method(typeof(MessageHelper), nameof(MessageHelper.ShowLogByKey));
        if (byKey != null)
        {
            h.Patch(byKey, prefix: new HarmonyMethod(typeof(LogWindow), nameof(TypeOfKeyLine)), finalizer: new HarmonyMethod(typeof(LogWindow), nameof(TypeDone)));
            n++;
        }
        var big = AccessTools.Method(typeof(MessageHelper), nameof(MessageHelper.AddGlobalNotification));
        if (big != null)
        {
            h.Patch(big, prefix: new HarmonyMethod(typeof(LogWindow), nameof(BigShown)));
            n++;
        }
        var gains = AccessTools.Method(typeof(BoxCollectResponseAssemblyHelper), nameof(BoxCollectResponseAssemblyHelper.AssembleBoxCollectResponse));
        if (gains != null)
        {
            h.Patch(gains, prefix: new HarmonyMethod(typeof(LogWindow), nameof(GainLine)), finalizer: new HarmonyMethod(typeof(LogWindow), nameof(GainDone)));
            n++;
        }
        else
            Log?.LogWarning("log window: AssembleBoxCollectResponse not found (no gains strip)");
        var ores = AccessTools.Method(typeof(LmCollectResourcesHandler), nameof(LmCollectResourcesHandler.Handle));
        if (ores != null)
        {
            h.Patch(ores, prefix: new HarmonyMethod(typeof(LogWindow), nameof(OreLine)), finalizer: new HarmonyMethod(typeof(LogWindow), nameof(OreDone)));
            n++;
        }
        // (2026-12-13) the server's gather lines as localized log messages (Galaxy Gate energy, repair vouchers, untexted mines): gains
        var stm = AccessTools.Method(typeof(SetAttributeAssemblyHelper), nameof(SetAttributeAssemblyHelper.AssembleLocalizedLogMessage));
        if (stm != null)
        {
            h.Patch(stm, prefix: new HarmonyMethod(typeof(LogWindow), nameof(GatherLine)), finalizer: new HarmonyMethod(typeof(LogWindow), nameof(GainDone)));
            n++;
        }
        else
            Log?.LogWarning("log window: SetAttributeAssemblyHelper.AssembleLocalizedLogMessage not found (Galaxy Gate energy stays a text line)");
        // (2026-12-13) the client's own on-screen line of a gain the strip and the log show: left out while the tab shows (KeepLine)
        var screen = AccessTools.Method(typeof(InstantLogComponentSystem), nameof(InstantLogComponentSystem.AddMessage));
        if (screen != null)
        {
            h.Patch(screen, prefix: new HarmonyMethod(typeof(LogWindow), nameof(KeepLine)));
            n++;
        }
        else
            Log?.LogWarning("log window: InstantLogComponentSystem.AddMessage not found (the client's gain lines stay on the screen)");
        try
        {
            ClientLines.Log = Log;                          // (2026-12-13) the client's message lines below the tab
            if (ClientLines.Apply(h))
                n++;
        }
        catch (Exception e)
        {
            Log?.LogWarning("log window: the client's message lines are not followed: " + e.Message);
        }
        Log?.LogInfo($"log window: {n} client methods watched");
    }

    // the type of the line being logged ('ST' screen and log, 'HP' high priority, 'LO' log only); a small stack for nested calls
    static readonly string[] types = new string[8];
    static int typeDepth;
    const string LO_SHOWN = "LO+";                              // an 'LO' line that was the big centre text a moment ago

    static void TypeOfLine(string __0, string __1) => PushType(__1 == "LO" && WasBig(__0) ? LO_SHOWN : __1);

    // the big centre text: MessageCommandHandler (display style big, target both) calls MessageHelper.AddGlobalNotification(text) and then
    // ShowLog(text, "LO") with the same text (client 1.1.120); that line was on the screen, it is no note
    static string bigText;
    static int bigFrame = -1;

    static void BigShown(string __0)
    {
        bigText = __0;
        try { bigFrame = Time.frameCount; } catch (Exception) { bigFrame = -1; }       // (only when a big text comes)
    }

    static bool WasBig(string s)
    {
        if (bigText == null || s == null || !string.Equals(s, bigText, StringComparison.Ordinal))
            return false;
        bigText = null;
        try { return Time.frameCount == bigFrame; } catch (Exception) { return false; }
    }

    static void TypeOfKeyLine(string __2) => PushType(__2);

    static void PushType(string t)
    {
        if (typeDepth < types.Length)
            types[typeDepth] = t;
        typeDepth++;
    }

    static void TypeDone()
    {
        if (typeDepth > 0)
            typeDepth--;
    }

    static string CurrentType() => typeDepth > 0 && typeDepth <= types.Length ? types[typeDepth - 1] : null;

    // a gain is being handled (its own text line comes in the same call: not a text entry of its own)
    static int gainDepth, gainFrom = int.MaxValue;
    static float gainAt = -10f;
    static bool sync;                                           // a gain's own text line was seen inside the gain's call
    static readonly List<string> gainDigits = new();

    static bool InGain => gainDepth >= gainFrom;

    static void BeginGain()
    {
        if (gainFrom > gainDepth)
            gainFrom = gainDepth;
        gainAt = HudKit.Now();
    }

    static void GainDone()
    {
        if (gainDepth <= 0)
            return;
        if (gainFrom == gainDepth)
            gainFrom = int.MaxValue;
        gainDepth--;
    }

    // the cargo box handler's finalizer (freeze audit 2026-12-13): the client's EventLmCollectResources.Run throws an
    // ArgumentOutOfRangeException for some cargo boxes (a server-side cause, fixed there). Rethrown out of our detour, Il2CppInterop caught
    // it in its trampoline anyway (the client never saw it, the handler simply returned) and logged both stack traces, ~25 lines each time.
    // Only that known exception is swallowed here (the client sees the same: the handler returns), logged once and counted; anything else
    // goes on as before (rethrown).
    static int oreErrors;

    static Exception OreDone(Exception __exception)
    {
        GainDone();
        if (__exception == null || !KnownOreError(__exception))
            return __exception;
        if (oreErrors++ == 0)
        {
            string m = __exception.Message ?? "";
            int nl = m.IndexOf('\n');
            Log?.LogWarning("log window: the client's cargo box handler threw (EventLmCollectResources.Run), swallowed (logged once, counted in "
                            + "the Report): " + (nl > 0 ? m.Substring(0, nl).Trim() : m));
        }
        return null;
    }

    // Il2CppInterop's wrap of the client's System.ArgumentOutOfRangeException, thrown in EventLmCollectResources (when its stack says where)
    static bool KnownOreError(Exception e)
    {
        if (e is not Il2CppInterop.Runtime.Il2CppException)
            return false;
        string m = e.Message ?? "";
        if (!m.StartsWith("System.ArgumentOutOfRangeException", StringComparison.Ordinal))
            return false;
        return m.IndexOf("IL2CPP STACK TRACE", StringComparison.Ordinal) < 0 || m.IndexOf("EventLmCollectResources", StringComparison.Ordinal) >= 0;
    }

    // ------------------------------------------------------------ feeds
    // every line of the client's log
    static void Logged(string __1)
    {
        if (!on || string.IsNullOrEmpty(__1))
            return;
        try
        {
            if (InGain)
            {
                sync = true;                                    // the gain's own line came in the same call (the usual way)
                return;
            }
            if (!sync && HudKit.Now() - gainAt < 0.3f && GainText(__1))
                return;                                         // the line of a gain a moment ago, while it is not known that it comes at once
            string type = CurrentType() ?? "ST";
            AddText(__1, type == "HP", type == "LO");           // (LO_SHOWN: the big centre text's line, no note)
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    // (2026-12-13, user: "убери эти надписи") the client's own on-screen line (InstantLogComponentSystem.AddMessage(self, msg, profile)):
    // a gain's line is left out while the tab shows, the gain being in the strip and in the log. Made inside the gain's call (InGain, the
    // usual way) or, if the client made it later, a moment after the gain with its number. The panel's gain_lines keeps them all; with the
    // tab off, not built or not in space nothing is left out. Never throws into the client's call (a failure shows the line).
    static bool KeepLine(string __1)
    {
        if (!on || gainLines || !shown)
            return true;
        try
        {
            if (InGain)
            {
                lineSync = true;
                linesLeftOut++;
                return false;
            }
            if (!lineSync && !string.IsNullOrEmpty(__1) && HudKit.Now() - gainAt < 0.3f && GainText(__1))
            {
                linesLeftLate++;
                return false;
            }
        }
        catch (Exception e)
        {
            Warn(e);
        }
        return true;
    }

    // a line with the gain's number as a whole number of its own ("1,600" / "1.600" / "1 600" read as 1600)
    static bool GainText(string s)
    {
        if (gainDigits.Count == 0)
            return false;
        var b = new System.Text.StringBuilder(16);
        for (int i = 0; i <= s.Length; i++)
        {
            char c = i < s.Length ? s[i] : ' ';
            if (c >= '0' && c <= '9')
            {
                b.Append(c);
                continue;
            }
            bool between = b.Length > 0 && i + 1 < s.Length && s[i + 1] >= '0' && s[i + 1] <= '9' && (c == ',' || c == '.' || c == ' ' || c == '\u00A0');
            if (between)
                continue;                                       // a group separator inside the number
            if (b.Length > 0)
            {
                string token = b.ToString();
                b.Clear();
                foreach (var g in gainDigits)
                    if (token == g)
                        return true;
            }
        }
        return false;
    }

    // 0|LM|ST|<type>|… : the gain lines (the whole split line; BigNumbers cuts a credits / uridium gain above 32 bits only later)
    static void GainLine(Il2CppStringArray __0)
    {
        gainDepth++;
        if (!on || __0 == null)
            return;
        try
        {
            int n = __0.Length, i = -1;
            for (int k = 0; k + 2 < n; k++)
                if (__0[k] == "LM" && __0[k + 1] == "ST")
                {
                    i = k + 2;
                    break;
                }
            if (i < 0 || i >= n)
                return;
            string type = __0[i];
            string A(int k) => i + k < n ? __0[i + k] : null;
            bool any = false;
            switch (type)
            {
                case "CRE": any = Money("credits", A(1)); break;
                case "URI": any = Money("uridium", A(1)); break;
                case "EP": any = Money("experience", A(1)); break;
                case "HON": any = Money("honor", A(1)); break;
                case "LOT":
                case "BAT":
                case "ROK":
                case "RL": any = Loot(A(1), A(2)); break;
                case "XEN": any = Loot("resource_extra-energy", A(1)); break;
                case "LOG": any = Loot("resource_logfile", A(1)); break;
                case "JV": any = Loot("resource_jumpvoucher", A(1)); break;
                case "PFL": any = Loot("resource_pet-fuel", A(1)); break;
                case "JPE": any = Euro(A(1)); break;
            }
            if (any)
                BeginGain();
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    // (2026-12-13) a localized log message (0|A|STM|<key>|<wildcard>|<value> ...): the server's gather lines are gains. The untexted mines
    // carry the code legacy_protocol.UNTEXTED_MINES gives them
    static readonly Dictionary<string, string> MINE_CODES = new() { ["ACM-1"] = "ammunition_mine_acm-01", ["EMP-M01"] = "ammunition_mine_empm-01" };

    static void GatherLine(Il2CppStringArray __0)
    {
        gainDepth++;
        if (!on || __0 == null)
            return;
        try
        {
            int n = __0.Length, i = -1;
            for (int k = 0; k + 1 < n; k++)
                if (__0[k] == "STM")
                {
                    i = k + 1;
                    break;
                }
            if (i < 0 || i >= n)
                return;
            string key = __0[i];
            if (key == null || !key.StartsWith("log_msg_gather_", StringComparison.Ordinal))
                return;
            string count = "1", type = null;
            for (int k = i + 1; k + 1 < n; k += 2)
            {
                if (__0[k] == "%COUNT%")
                    count = __0[k + 1];
                else if (__0[k] == "%TYPE%")
                    type = __0[k + 1];
            }
            bool any = false;
            if (key.StartsWith("log_msg_gather_extra-energy_", StringComparison.Ordinal))
                any = Loot("resource_extra-energy", count);
            else if (key.StartsWith("log_msg_gather_repair-voucher_", StringComparison.Ordinal))
                any = Loot("resource_repairvoucher", count);
            else if (key.StartsWith("log_msg_gather_mine_", StringComparison.Ordinal) && type != null && MINE_CODES.TryGetValue(type, out var mine))
                any = Loot(mine, count);
            if (any)
                BeginGain();
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    // a cargo box's ores (LMCollectResourcesCommand: the client writes their line itself)
    static void OreLine(LMCollectResourcesCommand __0)
    {
        gainDepth++;
        if (!on || __0 == null)
            return;
        try
        {
            var list = __0.contentList;
            if (list == null)
                return;
            bool any = false;
            gainDigits.Clear();
            for (int k = 0; k < list.Count; k++)
            {
                var o = list[k];
                if (o == null || o.oreType == null || o.count <= 0)
                    continue;
                var kind = OreKind(o.oreType.typeValue);
                if (kind == null)
                    continue;
                Gain(kind, o.count);
                gainDigits.Add(o.count.ToString(CultureInfo.InvariantCulture));
                any = true;
            }
            if (any)
                BeginGain();
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    static bool Money(string key, string amount)
    {
        if (!long.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) || v <= 0)
            return false;                                     // a deduction is a text line
        gainDigits.Clear();
        gainDigits.Add(v.ToString(CultureInfo.InvariantCulture));
        Gain(CurrencyKind(key), v);
        return true;
    }

    static bool Loot(string loot, string count)
    {
        if (string.IsNullOrEmpty(loot) || !long.TryParse(count, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) || v <= 0)
            return false;
        var kind = LootKind(loot);
        if (kind == null)
            return false;
        gainDigits.Clear();
        gainDigits.Add(v.ToString(CultureInfo.InvariantCulture));
        Gain(kind, v);
        return true;
    }

    static bool Euro(string amount)
    {
        if (!double.TryParse(amount, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || !(v > 0))
            return false;
        long cents = (long)Math.Round(v * 100.0);
        if (cents <= 0)
            return false;
        gainDigits.Clear();
        Gain(EuroKind(), cents);
        return true;
    }

    // ------------------------------------------------------------ kinds
    static Kind CurrencyKind(string key)
    {
        if (kinds.TryGetValue(key, out var k))
            return Named(k);
        k = key switch
        {
            "credits" => new Kind { Key = key, Order = 0, Currency = true, Color = HudKit.Col(0xF4D58D), IconNames = new[] { "credits_30x30" }, Naming = () => global::OpenOrbit.Lang.L("Credits", "Кредиты") },
            "uridium" => new Kind { Key = key, Order = 1, Currency = true, Color = HudKit.Col(0xC9A0FF), IconNames = new[] { "uridium_30x30" }, Naming = () => global::OpenOrbit.Lang.L("Uridium", "Уридий") },
            "experience" => new Kind { Key = key, Order = 2, Currency = true, Color = HudKit.Col(0x8FE3FF), IconNames = new[] { "experience_30x30" }, Naming = () => global::OpenOrbit.Lang.L("Experience", "Опыт") },
            _ => new Kind { Key = key, Order = 3, Currency = true, Color = HudKit.Col(0xFF9F6B), IconNames = new[] { "honour_30x30" }, Naming = () => global::OpenOrbit.Lang.L("Honor", "Честь") },
        };
        kinds[key] = k;
        return Named(k);
    }

    static Kind EuroKind()
    {
        const string key = "jackpot";
        if (kinds.TryGetValue(key, out var k))
            return Named(k);
        k = new Kind { Key = key, Order = 100, Decimals = 2, Color = EURO, Glyph = "€", Naming = () => global::OpenOrbit.Lang.L("Jackpot", "Джекпот") };
        kinds[key] = k;
        return Named(k);
    }

    // an item by its loot id: the client's picture (ItemVo.GetLoot30X30, else "<last part>_30x30", the Items atlas: names only here, this
    // runs inside the client's gain handler; the picture is looked up when drawn) and its name in the client's language
    static Kind LootKind(string loot)
    {
        string key = "loot:" + loot;
        if (kinds.TryGetValue(key, out var k))
            return Named(k);
        ItemVo vo = null;
        try { vo = ItemDataProviderHelper.GetItem(loot); } catch (Exception) { }
        string iconName = null;
        try
        {
            string faction = null;
            try { faction = Hero.FactionName; } catch (Exception) { }
            if (vo != null)
                iconName = vo.GetLoot30X30(faction ?? "");
        }
        catch (Exception)
        {
        }
        int cut = loot.LastIndexOf('_');
        string fallback = cut >= 0 ? loot.Substring(cut + 1) : loot;
        k = new Kind
        {
            Key = key, Order = 100, IconNames = new[] { iconName, fallback + "_30x30" },
            Naming = () =>
            {
                try
                {
                    string n = vo != null ? vo.Fullname() : null;
                    return string.IsNullOrEmpty(n) ? fallback : n;
                }
                catch (Exception)
                {
                    return fallback;
                }
            },
        };
        kinds[key] = k;
        return Named(k);
    }

    // an ore of a cargo box by its type: the same kind as its loot line (resource_ore_<name>), the client's ore name
    static Kind OreKind(OreTypeModule.OreType type)
    {
        string name = type.ToString().ToLowerInvariant().Replace('_', '-');
        if (name == "proxim")
            name = "proxium";
        string key = "loot:resource_ore_" + name;
        if (kinds.TryGetValue(key, out var k))
            return Named(k);
        k = LootKind("resource_ore_" + name);
        string own = name + "_30x30";                        // the ore's own picture, tried last
        if (k.IconNames != null && Array.IndexOf(k.IconNames, own) < 0)
        {
            var names = new string[k.IconNames.Length + 1];
            k.IconNames.CopyTo(names, 0);
            names[^1] = own;
            k.IconNames = names;
        }
        var inner = k.Naming;
        k.Naming = () =>
        {
            try
            {
                var def = Game.Scene != null ? Game.Scene.GetComponent<GameDefine>() : null;
                string n = def != null ? GameDefineSystem.GetOreLoalizedNameByType(def, type) : null;
                if (!string.IsNullOrEmpty(n))
                    return n;
            }
            catch (Exception)
            {
            }
            return inner();
        };
        k.Lang = null;
        return Named(k);
    }

    // the kind's name in the client's language (again when the language changed)
    static Kind Named(Kind k)
    {
        string code = global::OpenOrbit.Lang.Code();
        if (k.Lang != code || k.Name == null)
        {
            k.Lang = code;
            try { k.Name = k.Naming != null ? k.Naming() : k.Key; } catch (Exception) { k.Name = k.Key; }
        }
        return k;
    }

    // ------------------------------------------------------------ entries
    static void Gain(Kind kind, long amount)
    {
        float now = HudKit.Now();
        // the history: gains within 0.4 s in one row
        var last = entries.Count > 0 ? entries[^1] : null;
        if (last != null && last.Parts != null && now - last.At <= GROUP_SEC)
        {
            Part p = null;
            foreach (var x in last.Parts)
                if (x.Kind == kind)
                {
                    p = x;
                    break;
                }
            if (p != null)
                p.Amount += amount;
            else
                last.Parts.Add(new Part { Kind = kind, Amount = amount });
            last.At = now;
            last.Changed = true;
            rowsDirty = true;
        }
        else
        {
            Add(new Entry { Stamp = Stamp(), At = now, Parts = new List<Part> { new Part { Kind = kind, Amount = amount } } });
            if (!open)
                Unread(false);
        }
        if (!open)
            StripAdd(kind, amount, now);
    }

    static void AddText(string text, bool high, bool logOnly)
    {
        float now = HudKit.Now();
        // the server's target line (world.target_info_tick: "<name>: HP <hp> / <max>  ·  Shield …", up to once a second while the target's
        // numbers change; live 2026-12-12: 20 rows and "Log  20" in 20 s of combat): the last row of the same target takes the new numbers,
        // without a new unread count or flash
        string head = TargetHead(text);
        var last = entries.Count > 0 ? entries[^1] : null;
        if (head != null && last != null && last.Parts == null && last.Head == head)
        {
            last.Text = text;
            last.Stamp = Stamp();
            last.At = now;
            last.Changed = true;
            rowsDirty = true;
            return;
        }
        Add(new Entry { Stamp = Stamp(), At = now, Text = text, Head = head });
        if (open)
            return;
        Unread(high);
        if (logOnly)
            Note(text, false);
    }

    // "<name>: HP <digit>… / …" (the server's target line) -> "<name>", else null
    static string TargetHead(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length > 240)
            return null;
        int i = s.IndexOf(": HP ", StringComparison.Ordinal);
        if (i <= 0 || i > 80)
            return null;
        int j = i + 5;
        if (j >= s.Length || s[j] < '0' || s[j] > '9' || s.IndexOf(" / ", j, StringComparison.Ordinal) < 0)
            return null;
        return s.Substring(0, i);
    }

    static void Add(Entry e)
    {
        entries.Add(e);
        while (entries.Count > MAX_ENTRIES)
        {
            var old = entries[0];
            entries.RemoveAt(0);
            Drop(old);
            if (loginIndex > 0)
                loginIndex--;
        }
        rowsDirty = true;
    }

    static string Stamp() => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    static void Unread(bool high)
    {
        unread++;
        alert |= high;
        pulseFrom = HudKit.Now();
    }

    static void Note(string text, bool isAlert)
    {
        note = Plain(text);
        noteAlert = isAlert;
        noteUntil = HudKit.Now() + (isAlert ? ALERT_HOLD : NOTE_HOLD);
        noteW = -1f;                                         // measured at the next layout
        layoutDirty = true;
    }

    // a text without rich text tags and line breaks (the note is one line)
    static string Plain(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        var b = new System.Text.StringBuilder(s.Length);
        bool tag = false;
        foreach (char c in s)
        {
            if (c == '<')
                tag = true;
            else if (c == '>' && tag)
                tag = false;
            else if (!tag)
                b.Append(c == '\n' || c == '\r' ? ' ' : c);
        }
        return b.ToString().Trim();
    }

    // the welcome line: the first row of a login
    static void Welcome()
    {
        welcomedAt = HudKit.Logins;
        string name = HudKit.ReadText("build_name.txt");
        if (string.IsNullOrEmpty(name) || name.Length > 80)
            name = BUILD_NAME;
        string text = global::OpenOrbit.Lang.F("Welcome to {0}", "Добро пожаловать в {0}", name);
        bool afterLogin = loginIndex >= 0 && loginIndex <= entries.Count;
        var e = new Entry { Stamp = afterLogin && loginStamp != null ? loginStamp : Stamp(), At = HudKit.Now(), Text = text };
        int at = afterLogin ? loginIndex : entries.Count;
        entries.Insert(at, e);
        while (entries.Count > MAX_ENTRIES)
        {
            var old = entries[0];
            entries.RemoveAt(0);
            Drop(old);
        }
        rowsDirty = true;
        if (!open)
        {
            Unread(false);
            Note(text, false);
        }
        Log?.LogInfo("log window: " + text);
    }

    // a login (HudKit counts them): the entries from here on come after the welcome line
    static int seenLogins;
    static string loginStamp;

    static void LoginCheck()
    {
        if (seenLogins != HudKit.Logins)
        {
            seenLogins = HudKit.Logins;
            loginIndex = entries.Count;
            loginStamp = Stamp();
        }
    }

    static void Warn(Exception e)
    {
        if (said++ < 8)
            Log?.LogWarning("log window: " + e.Message);
    }

    // ------------------------------------------------------------ the frame
    void Update()
    {
        float lines = 0f;                                           // where the client's message lines go this frame (0: their own place)
        try
        {
            float now = HudKit.Now();                               // (Time.unscaledTime / unscaledDeltaTime: il2cpp calls, boxed floats)
            float dt = Math.Min(0.1f, Math.Max(0f, now - lastNow));
            lastNow = now;
            if (now >= nextSetting)
            {
                nextSetting = now + 0.25f;                          // PanelSettings reads the file again once a second
                bool want = PanelSettings.Flag(SETTING, true);
                bool keep = PanelSettings.Flag(LINES_SETTING, false);
                if (keep != gainLines)
                {
                    gainLines = keep;
                    Log?.LogInfo("log window: the client's own gain lines " + (keep ? "shown on the screen too" : "left out while the tab shows")
                                 + " (panel setting)");
                }
                if (want != on)
                {
                    on = want;
                    Log?.LogInfo("log window: " + (on ? "on" : "off") + " (panel setting)");
                    if (!on)
                        Remove();
                    else
                        nextBuild = nextCheck = 0f;                 // switched on again: back at once
                }
            }
            if (!on)
                return;
            if (!paintedAhead)
            {
                paintedAhead = true;                                // (2026-12-13) the pictures painted on a worker, long before the build
                HudKit.PaintAhead(Art.All);
            }
            LoginCheck();
            HudKit.MapAge();                                        // (managed numbers) a map change is seen when it happens
            if (HudKit.MapEpoch != seenEpoch)
            {
                seenEpoch = HudKit.MapEpoch;
                Refit();
            }
            if (now >= nextCheck)
            {
                nextCheck = now + 0.2f;
                if ((object)root != null && root == null)
                    Forget();                                       // destroyed with WindowRoot (logout, a rebuilt HUD): built again
                inSpace = HudKit.HeroInSpace();
                // after a counted login only (the hero is in space before the login bundle ends; a map change is no login); once the tab
                // is built (2026-12-13: it waits for a settled map, its note would be over before it shows; the row keeps its login place)
                if (inSpace && (object)root != null && (HudKit.Logins > 0 || !HudKit.LoginHooked) && welcomedAt != HudKit.Logins)
                    Welcome();
                if (global::OpenOrbit.Lang.Code() != shownLang)
                {
                    titleDirty = true;                              // the client's language changed
                    layoutEpoch++;                                  // (2026-12-13) gain rows coming into view take its names
                }
            }
            if (!inSpace)
            {
                Show(false);
                return;
            }
            if ((object)root == null)                               // (managed checks on the frame; the destroyed check above)
            {
                if (now < nextBuild || !HudKit.Settled() || HudKit.Painting())
                    return;                                         // (2026-12-13) built on a settled map only, not while the worker paints
                nextBuild = now + 2f;
                if (!Build())
                    return;
            }
            Show(true);
            Mouse();
            Animate(now, dt);
            lines = LinesAt();
        }
        catch (Exception e)
        {
            lines = 0f;
            bool gone = false;
            try { gone = (object)root != null && root == null; } catch (Exception) { }
            if (gone)
            {
                Forget();                                           // destroyed between two looks: built again, nothing to report
                return;
            }
            if (said++ < 8)
                Log?.LogWarning("log window: " + e);
            nextBuild = HudKit.Now() + 2f;
        }
        finally
        {
            // (2026-12-13) every way out of the frame: the client's lines below the tab while it hangs over them, else at their own place
            // (nothing touched unless that place moved)
            ClientLines.Follow(lines);
        }
    }

    // a new map, login or return to space (HudKit.MapEpoch): the pictures the strip and the history rows show may have been released with
    // the last map: the next layout and the rows (when the drawer opens) take them anew. (2026-12-13) The rows in view only swap their
    // pictures (SwapIcons: no text set, no measuring; was: every gain row filled and measured again at the next opening); a row out of
    // view takes its pictures when it comes into view
    static void Refit()
    {
        layoutDirty = true;
        iconCheck = true;
        rowsDirty = true;
        layoutEpoch++;
    }

    // where the client's own message lines go (ClientLines.cs): below everything the tab shows or is about to show while it hangs over their
    // column near the top (its top within ClientLines.REACH units of the screen's top, its widest part over their 300 units); 0: their own
    // place. Growing (a strip, a note, the drawer opening) they go down at once to the final place; shrinking they wait until the tab has its
    // size (following the eased size would move them every frame); during a drag they stay where they are and take the new place on release.
    static float LinesAt()
    {
        if (!shown || (object)root == null)
            return 0f;
        if (pressed && moved)
            return ClientLines.At;
        float top = -rootPos.y;                                    // units from the screen's top to the root's (and the closed tab's) top
        float half = Math.Max(Math.Max(tabW, wantW), open || drawerP > 0f ? DRAWER_W : 0f) / 2f;
        if (top >= ClientLines.REACH || Math.Abs(rootPos.x) >= ClientLines.HALF_W + half)
            return 0f;
        // the open drawer pushes the tab down by DRAWER_H - LINE (Animate); the lip hangs LIP_DEPTH below the tab
        float want = MathF.Round(top + (open ? DRAWER_H - LINE : 0f) + wantH + LIP_DEPTH + LINES_GAP);
        bool settling = tabH != wantH || drawerP != (open ? 1f : 0f);
        return settling && want < ClientLines.At ? ClientLines.At : want;
    }

    static void Show(bool v)
    {
        if ((object)root == null)
        {
            shown = false;
            return;
        }
        if (shown == v)                                             // (only this file switches the root)
            return;
        shown = v;
        rootGo.SetActive(v);
        if (!v)
            pressed = moved = false;
    }

    // the setting went off: the objects and the history go
    static void Remove()
    {
        try
        {
            if (rootGo != null)
                UnityEngine.Object.Destroy(rootGo);
        }
        catch (Exception)
        {
        }
        Forget();
        entries.Clear();
        chips.Clear();
        unread = 0;
        alert = false;
        note = null;
        stripOn = false;
        open = false;
        drawerP = 0f;
        welcomedAt = HudKit.Logins;                          // turned on again later: no second welcome in this login
    }

    static void Forget()
    {
        root = parentRt = viewport = drawer = history = content = tab = strip = deltaRoot = lipRt = fillRt = arrowRt = topLineRt = null;
        rootGo = drawerGo = noteGo = null;
        tabFill = tabLine = lipFill = lipLine = flashFill = flashLip = arrow = topLine = drawerLine = null;
        title = noteText = null;
        stripGroup = deltaGroup = null;
        titleGroup = noteGroup = flashFillGroup = flashLipGroup = topLineGroup = null;
        measureText = measurePart = null;
        cam = null;
        shown = pressed = moved = false;
        chipPool.Clear();
        rowPool.Clear();
        flashing.Clear();
        deltas.Clear();
        foreach (var c in chips)
            c.View = null;
        foreach (var e in entries)
        {
            e.View = null;
            e.Refill = false;
        }
        shownUnread = -1;
        titleDirty = layoutDirty = rowsDirty = true;
        // the values a new build starts with (as its objects are made)
        titleA = topA = 1f;
        noteA = -1f;
        flashA = groupA = 0f;
        noteShown = flashAlert = false;
        noteHue = flashHue = -1;
        shownScroll = shownContentH = float.NaN;
        iconCheck = false;                                   // (new rows take their pictures when filled:
        layoutEpoch++;                                       //  a gain entry laid out anew when it comes into view)
    }

    // ------------------------------------------------------------ building
    static bool Build()
    {
        Forget();
        chipWidths.Clear();                                  // (measured again with this build's objects)
        partWidths.Clear();
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        double pics0 = HudKit.PicturesMs;
        bool saved = HudKit.LoadPlace(PLACE, out var pos);
        root = HudKit.Mount(ROOT, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(DRAWER_W, 40f), saved ? pos : DEFAULT_POS);
        if (root == null)
            return false;
        rootGo = root.gameObject;
        parentRt = root.parent != null ? root.parent.TryCast<RectTransform>() : null;
        rootPos = HudKit.Clamp(root, saved ? pos : DEFAULT_POS);
        root.anchoredPosition = rootPos;
        cam = HudKit.Cam(root);
        // the drawer, clipped at the root's top line: it slides out from under it
        viewport = Centered(root, "viewport", 0, DRAWER_W + 8f, DRAWER_H + 4f);
        viewport.gameObject.AddComponent<RectMask2D>();
        drawer = Centered(viewport, "drawer", -DRAWER_H, DRAWER_W, DRAWER_H);
        drawerGo = drawer.gameObject;
        var df = HudKit.Img(drawer, "fill", 0, 0, DRAWER_W, DRAWER_H, Art.DrawerFill(), BODY, true);
        df.type = Image.Type.Sliced;
        drawerLine = HudKit.Img(drawer, "line", 0, 0, DRAWER_W, DRAWER_H, Art.DrawerLine(), FRAME);
        drawerLine.type = Image.Type.Sliced;
        history = HudKit.Box(drawer, "history", DRAWER_PAD, DRAWER_PAD, HIST_W, HIST_H);
        history.gameObject.AddComponent<RectMask2D>();
        content = HudKit.Box(history, "content", 0, 0, HIST_W, 10);
        HudKit.SubCanvas(content.gameObject);                // (2026-12-13) the rows' changes and the scroll rebuild only their own canvas
        // (2026-12-13) the hidden measurers: a row's height and a part's width without a row (only the rows in view have objects); the
        // same settings as a row's text and a part's amount (TMPro measures with those); made while the drawer is active (awake), then off
        measureText = HudKit.Text(history, "measure_text", STAMP_W, 0, TEXT_W, LINE_H, 11f, TEXT, TextAlignmentOptions.TopLeft, false, true, true);
        measurePart = HudKit.Text(history, "measure_part", 0, 0, 80, LINE_H, 11f, TEXT, TextAlignmentOptions.TopLeft, false);
        measureText.gameObject.SetActive(false);
        measurePart.gameObject.SetActive(false);
        drawerGo.SetActive(false);
        // the tab
        tab = Centered(root, "tab", 0, TAB_W, TAB_H);
        tabFill = HudKit.Img(tab, "fill", 0, 0, TAB_W, TAB_H, Art.TabFill(), BODY, true);
        fillRt = tabFill.rectTransform;
        Stretch(fillRt);
        lipFill = HudKit.Img(tab, "lip", 0, 0, 48, 11, Art.LipFill(), BODY, true);
        lipRt = lipFill.rectTransform;
        AtBottom(lipRt, 48, 11, -LINE);
        // (2026-12-13) the flash in its colour at full alpha, faded by a group (was: the colour's alpha set every frame of the flash)
        flashFill = HudKit.Img(tab, "flash", 0, 0, TAB_W, TAB_H, Art.TabFill(), GLOW);
        Stretch(flashFill.rectTransform);
        flashFillGroup = Fader(flashFill.gameObject, 0f);
        flashLip = HudKit.Img(tab, "flash_lip", 0, 0, 48, 11, Art.LipFill(), GLOW);
        AtBottom(flashLip.rectTransform, 48, 11, -LINE);
        flashLipGroup = Fader(flashLip.gameObject, 0f);
        flashHue = 0;
        tabLine = HudKit.Img(tab, "line", 0, 0, TAB_W, TAB_H, Art.TabLine(), FRAME);
        Stretch(tabLine.rectTransform);
        lipLine = HudKit.Img(tab, "lip_line", 0, 0, 48, 11, Art.LipLine(), FRAME);
        AtBottom(lipLine.rectTransform, 48, 11, -LINE);
        topLine = HudKit.Img(tab, "top_line", 0, 0, TAB_W, LINE, null, FRAME);
        topLineGroup = Fader(topLine.gameObject, topA);
        topLineRt = topLine.rectTransform;
        topLineRt.anchorMin = new Vector2(0, 1);
        topLineRt.anchorMax = new Vector2(1, 1);
        topLineRt.pivot = new Vector2(0.5f, 1);
        topLineRt.offsetMin = new Vector2(0, -LINE);
        topLineRt.offsetMax = Vector2.zero;
        arrow = HudKit.Img(tab, "arrow", 0, 0, 8, 4, Art.Arrow(), GLOW);
        arrowRt = arrow.rectTransform;
        AtBottom(arrowRt, 8, 4, -1f);
        title = HudKit.Text(tab, "title", 0, 0, TAB_W, 16, 11f, DIM, TextAlignmentOptions.Center, false);
        titleGroup = Fader(title.gameObject, titleA);
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0, 1);
        trt.anchorMax = new Vector2(1, 1);
        trt.pivot = new Vector2(0.5f, 1);
        // 16 high round the old middle (10 below the tab's top): one line of 11 is 14.7 in the picked font, a box of 14 drew nothing
        trt.offsetMin = new Vector2(0, -2 - 16);
        trt.offsetMax = new Vector2(0, -2);
        // the strip and the note inside the tab's own rectangle (cut while the tab eases to its size, as the reference's content clip); the
        // strip 3 units below the tab's top: its rows (22 each) in the middle of the tab's rows x 22 + 6
        var clip = HudKit.Box(tab, "clip", 0, 0, TAB_W, TAB_H);
        Stretch(clip);
        clip.gameObject.AddComponent<RectMask2D>();
        strip = Centered(clip, "strip", 3, 10, ROW);
        stripGroup = strip.gameObject.AddComponent<CanvasGroup>();
        stripGroup.alpha = 0f;
        stripGroup.blocksRaycasts = false;
        stripGroup.interactable = false;
        // the falling "+N" under the chips leave the tab: not clipped, at the strip's place, fading with it
        deltaRoot = Centered(tab, "deltas", 3, 10, ROW);
        deltaGroup = deltaRoot.gameObject.AddComponent<CanvasGroup>();
        deltaGroup.alpha = 0f;
        deltaGroup.blocksRaycasts = false;
        deltaGroup.interactable = false;
        noteText = HudKit.Text(clip, "note", 0, 0, 10, NOTE_H, 12f, TEXT, TextAlignmentOptions.Center, false);
        noteText.overflowMode = TextOverflowModes.Ellipsis;
        noteGroup = Fader(noteText.gameObject, 1f);
        noteHue = 0;
        var nrt = noteText.rectTransform;
        nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1);
        nrt.pivot = new Vector2(0.5f, 1);
        noteGo = noteText.gameObject;
        noteGo.SetActive(false);
        tabW = wantW = TAB_W;
        tabH = wantH = TAB_H;
        lineColor = FRAME;
        drawerP = 0f;                                        // an open drawer slides out again
        if (open)
            drawerGo.SetActive(true);
        layoutDirty = rowsDirty = true;
        Title();
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Log?.LogInfo(FormattableString.Invariant($"log window: built under '{root.parent.name}' at {root.anchoredPosition}{(saved ? " (saved place)" : "")} in {ms:0.0} ms (pictures {HudKit.PicturesMs - pics0:0.0} ms)"));
        return true;
    }

    // (2026-12-13) a fade of its own for a text or an image: a CanvasGroup's alpha multiplies what it draws (also a text's fallback-font
    // parts, its own child objects) without rebuilding a mesh; it never takes clicks
    static CanvasGroup Fader(GameObject go, float a)
    {
        var g = go.AddComponent<CanvasGroup>();
        g.alpha = a;
        g.blocksRaycasts = false;
        g.interactable = false;
        return g;
    }

    // a child anchored at its parent's top centre, `y` units down (negative: up)
    static RectTransform Centered(Transform parent, string name, float y, float w, float h)
    {
        var rt = HudKit.Box(parent, name, 0, 0, w, h);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = new Vector2(0, -y);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // a child hanging from its parent's bottom centre: its top `top` units below the bottom edge (negative: above it)
    static void AtBottom(RectTransform rt, float w, float h, float top)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
        rt.pivot = new Vector2(0.5f, 1);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(0, -top);
    }

    // ------------------------------------------------------------ the mouse: a click on the tab opens / closes, a drag moves it
    static void Mouse()
    {
        if (!pressed && Input.GetMouseButtonDown(0) && (HudKit.Over(fillRt, cam) || HudKit.Over(lipRt, cam)) && HudKit.OnTop(root))
        {
            pressed = true;
            moved = false;
            pressAt = Input.mousePosition;
            HudKit.Local(parentRt, cam, out dragFrom);
            dragStart = rootPos;
        }
        if (pressed)
        {
            if (Input.GetMouseButton(0))
            {
                if (!moved && (Input.mousePosition - pressAt).sqrMagnitude > 25f)
                    moved = true;
                if (moved && HudKit.Local(parentRt, cam, out var p))
                {
                    rootPos = dragStart + (p - dragFrom);
                    root.anchoredPosition = rootPos;
                }
            }
            else
            {
                pressed = false;
                if (moved)
                {
                    rootPos = HudKit.Clamp(root, rootPos);
                    root.anchoredPosition = rootPos;
                    HudKit.SavePlace(PLACE, rootPos);
                }
                else
                    SetOpen(!open);
            }
        }
        if (open && drawerP > 0.5f)
        {
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && HudKit.Over(drawer, cam) && HudKit.OnTop(root))
            {
                scroll = Math.Clamp(scroll - wheel * SCROLL, 0f, Math.Max(0f, contentH - HIST_H));
                stick = scroll >= Math.Max(0f, contentH - HIST_H) - 0.5f;
                rowsDirty = true;                            // (2026-12-13) Rows, later in this frame: the content's place, the rows now in view
            }
        }
    }

    // opening clears the unread count, the alert and both timers; while open, entries go only to the history
    internal static void SetOpen(bool v)
    {
        if (open == v)
            return;
        open = v;
        if (open)
        {
            unread = 0;
            alert = false;
            holdUntil = 0f;
            noteUntil = 0f;
            stick = true;
            rowsDirty = true;
            if (drawerGo != null)
                drawerGo.SetActive(true);
        }
        layoutDirty = true;
    }

    // ------------------------------------------------------------ animation
    // every frame: only what moves touches Unity (the values written last are kept here, Unity is never asked for them)
    static void Animate(float now, float dt)
    {
        // the drawer
        float pTarget = open ? 1f : 0f;
        if (drawerP != pTarget)
        {
            float step = dt / DRAWER_SEC;
            drawerP = Math.Abs(pTarget - drawerP) <= step ? pTarget : drawerP + Math.Sign(pTarget - drawerP) * step;
            float e = 1f - (1f - drawerP) * (1f - drawerP) * (1f - drawerP);
            float tabY = Math.Max(0f, MathF.Round(e * DRAWER_H) - LINE);
            tab.anchoredPosition = HudKit.V2(0, -tabY);
            drawer.anchoredPosition = HudKit.V2(0, -(tabY + LINE - DRAWER_H));
            arrowRt.localScale = open ? FLIPPED : UPRIGHT;
            topA = 1f - e;
            topLineGroup.alpha = topA;                       // (2026-12-13) its group: the image is not rebuilt each frame of the slide
            if (drawerP <= 0f && drawerGo.activeSelf)
                drawerGo.SetActive(false);
        }
        if (open && rowsDirty)
            Rows(now);
        if (flashing.Count > 0)
            Flashes(now);
        // the strip and the note
        if (stripOn)
        {
            float want = now < holdUntil ? 1f : 0f;
            stripAlpha = Ease(stripAlpha, want, dt, 0.002f);
            if (Math.Abs(groupA - stripAlpha) > 0.001f || (stripAlpha != groupA && (stripAlpha == 0f || stripAlpha == 1f)))
                GroupAlpha(stripAlpha);
            Chips(now, dt);
            if (stripAlpha <= 0f && want <= 0f)
            {
                ClearChips();                                // fully gone: the totals start again
                layoutDirty = true;
            }
        }
        bool noteOn = note != null && now < noteUntil;
        if (note != null)
        {
            noteAlpha = Ease(noteAlpha, noteOn ? 1f : 0f, dt, 0.002f);
            if (!noteOn && noteAlpha <= 0f)
            {
                note = null;
                layoutDirty = true;
            }
        }
        if (deltas.Count > 0)
            Deltas(now);
        if (iconWait && now >= nextIconTry)
        {
            nextIconTry = now + 0.5f;                       // (2026-12-13) a picture refused while a map was built: once loads are allowed
            if (HudKit.LoadsAllowed())
            {
                iconWait = false;
                Refit();
            }
        }
        if (layoutDirty)
            Layout();
        // the tab's size eases to the wanted one
        if (tabW != wantW || tabH != wantH)
        {
            tabW = EaseSize(tabW, wantW, dt);
            tabH = EaseSize(tabH, wantH, dt);
            tab.sizeDelta = HudKit.V2(tabW, tabH);
        }
        // the unread count and the line colour (when they or the language changed); the title fades while content shows
        if (titleDirty || unread != shownUnread || alert != shownAlert)
            Title();
        // (2026-12-13) the fades through their groups: a TMP colour change rebuilt the text's whole mesh every frame of a fade
        float ta = 1f - Math.Max(stripOn ? stripAlpha : 0f, note != null ? noteAlpha : 0f);
        if (Changed(titleA, ta))
        {
            titleA = ta;
            titleGroup.alpha = ta;
        }
        if (noteShown && Changed(noteA, noteAlpha))
        {
            noteA = noteAlpha;
            NoteFade();
        }
        // the flash of a new entry: only while it lasts, then once more to put it out
        float fa = now - pulseFrom < PULSE ? 0.55f * (1f - (now - pulseFrom) / PULSE) : 0f;
        if (Changed(flashA, fa) || (fa > 0f && alert != flashAlert))
        {
            flashA = fa;
            flashAlert = alert;
            int hue = alert ? 1 : 0;
            if (hue != flashHue)
            {
                flashHue = hue;                              // the colour only when it changes, at full alpha
                var c = alert ? ALERT : GLOW;
                flashFill.color = c;
                flashLip.color = c;
            }
            flashFillGroup.alpha = fa;
            flashLipGroup.alpha = fa;
        }
    }

    // the note's colour (only when it changes) and its alpha noteA (its group)
    static void NoteFade()
    {
        int hue = noteAlert ? 1 : 0;
        if (hue != noteHue)
        {
            noteHue = hue;
            noteText.color = noteAlert ? ALERT : TEXT;
        }
        noteGroup.alpha = noteA;
    }

    static readonly Vector3 UPRIGHT = P3(1, 1, 1), FLIPPED = P3(1, -1, 1);

    static Vector3 P3(float x, float y, float z)
    {
        var v = default(Vector3);
        v.x = x;
        v.y = y;
        v.z = z;
        return v;
    }

    // a kept value against a new one: written when it moved by more than a step, or when it reached its end (0 or 1) exactly
    static bool Changed(float was, float now) => was != now && (Math.Abs(was - now) > 0.004f || now == 0f || now == 1f);

    // the strip and its falling numbers fade together
    static void GroupAlpha(float a)
    {
        groupA = a;
        if ((object)stripGroup != null)
            stripGroup.alpha = a;
        if ((object)deltaGroup != null)
            deltaGroup.alpha = a;
    }

    static float Ease(float v, float want, float dt, float rest)
    {
        v += (want - v) * (1f - (float)Math.Exp(-EASE * dt));
        if (Math.Abs(want - v) < rest)
            v = want;
        return v;
    }

    static float EaseSize(float v, float want, float dt)
    {
        v += (want - v) * (1f - (float)Math.Exp(-EASE * dt));
        return Math.Abs(want - v) < 0.25f ? want : v;
    }

    // "Log", "Log  12" (99+) in the glow or alert colour; the tab's line in the same colour (only when one of them or the language changed:
    // the language is looked at five times a second in Update)
    static void Title()
    {
        if ((object)title == null)
            return;
        titleDirty = false;
        shownUnread = unread;
        shownAlert = alert;
        shownLang = global::OpenOrbit.Lang.Code();
        string word = global::OpenOrbit.Lang.L("Log", "Журнал");
        title.text = unread > 0 ? word + "  " + (unread > UNREAD_CAP ? UNREAD_CAP + "+" : unread.ToString(CultureInfo.InvariantCulture)) : word;
        titleRgb = unread > 0 ? (alert ? ALERT : GLOW) : DIM;
        title.color = titleRgb;                              // (2026-12-13) at full alpha: titleA is its group's (Animate)
        titleGroup.alpha = titleA;
        lineColor = unread > 0 ? (alert ? ALERT : GLOW) : FRAME;
        tabLine.color = lineColor;
        lipLine.color = lineColor;
        topLine.color = lineColor;                           // topA: its group's
        topLineGroup.alpha = topA;
    }

    // ------------------------------------------------------------ the strip
    static void StripAdd(Kind kind, long amount, float now)
    {
        if (stripOn && stripAlpha <= 0f && now >= holdUntil)
            ClearChips();                                    // the old strip was fully gone: its totals start again
        stripOn = true;
        holdUntil = now + GAIN_HOLD;
        Chip c = null;
        foreach (var x in chips)
            if (x.Kind == kind)
            {
                c = x;
                break;
            }
        if (c == null)
        {
            c = new Chip { Kind = kind, Seq = chipSeq++, Total = amount, Shown = 0 };
            chips.Add(c);
            chips.Sort((a, b) => a.Kind.Order != b.Kind.Order ? a.Kind.Order.CompareTo(b.Kind.Order) : a.Seq.CompareTo(b.Seq));
        }
        else
        {
            c.Total += amount;
            if (c.Pending == 0)
                c.PendingAt = now;
            c.Pending += amount;
            c.PopAt = now;
        }
        layoutDirty = true;
    }

    static void ClearChips()
    {
        foreach (var c in chips)
            if (c.View != null)
            {
                c.View.Go.SetActive(false);
                c.View.On = false;
                chipPool.Add(c.View);
                c.View = null;
            }
        chips.Clear();
        foreach (var d in deltas)
            if (d.Live)
            {
                d.Live = false;
                d.Go.SetActive(false);
            }
        stripOn = false;
        stripAlpha = 0f;
        GroupAlpha(0f);
    }

    static void Chips(float now, float dt)
    {
        foreach (var c in chips)
        {
            if (c.View == null || !c.Visible)
                continue;
            // the shown number counts up to the total
            if (c.Shown != c.Total)
            {
                c.Shown += (c.Total - c.Shown) * Math.Min(1.0, COUNT_RATE * dt);
                if (Math.Abs(c.Total - c.Shown) < 0.5)
                    c.Shown = c.Total;
            }
            long v = (long)Math.Round(c.Shown);
            if (v != c.ShownInt && (now - c.TextAt >= TEXT_EVERY || v == c.Total))
            {
                c.ShownInt = v;
                c.TextAt = now;
                c.View.Amount.text = "+" + Amount(c.Kind, v);
            }
            // a later gain: the chip lifts a little, its "+N" falls from under it
            float lift = now - c.PopAt < POP_SEC ? POP_LIFT * (1f - Sq((now - c.PopAt) / POP_SEC)) : 0f;
            if (lift != c.Lift)
            {
                c.Lift = lift;
                c.View.Rt.anchoredPosition = HudKit.V2(c.X, -(c.RowIndex * ROW) + lift);
            }
            if (c.Pending > 0 && now - c.PendingAt >= DELTA_BATCH)
            {
                SpawnDelta(c, c.Pending, now);
                c.Pending = 0;
            }
        }
    }

    static float Sq(float x) => x * x;

    static string Amount(Kind k, long v)
    {
        if (k.Decimals == 2)                                 // the euro as the User window prints it (JackpotRow: 3.38)
            return (v / 100.0).ToString("N2", CultureInfo.InvariantCulture);
        return HudKit.NumCached(v);
    }

    static void SpawnDelta(Chip c, long amount, float now)
    {
        Delta d = null;
        foreach (var x in deltas)
            if (!x.Live)
            {
                d = x;
                break;
            }
        if (d == null)
        {
            if (deltas.Count >= 16)
                return;
            d = new Delta();
            d.Text = HudKit.Text(deltaRoot, "delta", 0, 0, 160, 15, 10f, TEXT, TextAlignmentOptions.MidlineLeft, true);
            var mat = HudKit.GlowMaterial();
            if (mat != null)
                d.Text.fontSharedMaterial = mat;
            d.Rt = d.Text.rectTransform;
            d.Rt.anchorMin = d.Rt.anchorMax = new Vector2(0.5f, 1);
            d.Rt.pivot = new Vector2(0, 0.5f);
            d.Go = d.Text.gameObject;
            d.Group = Fader(d.Go, 1f);                       // (2026-12-13) its fade (inside the strip's group: the alphas multiply)
            d.TextColor = TEXT;
            deltas.Add(d);
        }
        d.Live = true;
        d.Start = now;
        d.Color = c.Kind.Color;
        d.X = c.X + c.IconW + ICON_GAP;
        d.Y = c.RowIndex * ROW + ROW / 2f + DELTA_Y;
        d.Text.text = "+" + Amount(c.Kind, amount);
        if (!Same(d.TextColor, d.Color))
        {
            d.TextColor = d.Color;                           // (the colour only when another kind's: its alpha is the group's)
            d.Text.color = d.Color;
        }
        d.Group.alpha = 1f;
        d.Rt.anchoredPosition = HudKit.V2(d.X, -d.Y);
        d.Go.SetActive(true);
    }

    static bool Same(Color a, Color b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

    static void Deltas(float now)
    {
        foreach (var d in deltas)
        {
            if (!d.Live)
                continue;
            float t = (now - d.Start) / DELTA_LIFE;
            if (t >= 1f)
            {
                d.Live = false;
                d.Go.SetActive(false);
                continue;
            }
            d.Rt.anchoredPosition = HudKit.V2(d.X, -(d.Y + DELTA_DROP * t));
            d.Group.alpha = 1f - t;                          // (2026-12-13) was the text's colour: a whole text mesh a frame per "+N"
        }
    }

    // the chips in rows (currencies first), the note under them, the tab's wanted size
    static void Layout()
    {
        layoutDirty = false;
        float screenW = parentRt != null ? parentRt.rect.width : 1920f;
        float cap = Math.Min(MAX_TAB, screenW - 2 * MARGIN) - SIDE;
        int rows = 0;
        float widest = 0f;
        if (stripOn && chips.Count > 0)
        {
            // widths: the total's text decides (the counting number is never wider)
            var rowW = new float[MAX_ROWS];
            int row = 0;
            float x = 0f;
            foreach (var c in chips)
            {
                Bind(c);
                var icon = c.Kind.IconNow(out bool waiting);     // once per chip and layout (a lookup and a Unity check)
                iconWait |= waiting;
                if (!ReferenceEquals(icon, c.View.Shown))
                {
                    c.View.Shown = icon;                         // (2026-12-13) a picture that came later (refused while a map was built) or anew
                    c.View.Icon.sprite = icon ?? HudKit.White();
                }
                c.IconH = c.Kind.Currency ? CUR_ICON : ITEM_ICON;
                c.IconW = icon != null ? c.IconH * Aspect(icon) : c.Kind.Glyph != null ? 12f : 0f;
                float tw = ChipWidth(c.View.Amount, "+" + Amount(c.Kind, c.Total)) + 2f;
                c.W = c.IconW + ICON_GAP + tw;
                if (x > 0f && x + CHIP_GAP + c.W > cap)
                {
                    row++;
                    x = 0f;
                }
                c.Visible = row < MAX_ROWS;
                c.RowIndex = row;
                var v = c.View;
                if (!c.Visible)
                {
                    if (v.On)
                    {
                        v.On = false;
                        v.Go.SetActive(false);
                    }
                    continue;
                }
                c.X = x > 0f ? x + CHIP_GAP : 0f;
                x = c.X + c.W;
                rowW[row] = x;
                // the chip's parts ((2026-12-13) what did not change is not written again: no activeSelf read, no colour set per layout)
                v.IconRt.sizeDelta = HudKit.V2(c.IconW, c.IconH);
                v.IconRt.anchoredPosition = HudKit.V2(0, -(ROW - c.IconH) / 2f + (c.Kind.Currency ? -1f : 1f));
                bool iconOn = icon != null, glyphOn = icon == null && c.Kind.Glyph != null;
                if (v.IconOn != iconOn)
                {
                    v.IconOn = iconOn;
                    v.Icon.enabled = iconOn;
                }
                if (v.GlyphOn != glyphOn)
                {
                    v.GlyphOn = glyphOn;
                    v.Glyph.gameObject.SetActive(glyphOn);
                }
                v.AmountRt.anchoredPosition = HudKit.V2(c.IconW + ICON_GAP, 0);
                v.AmountRt.sizeDelta = HudKit.V2(tw + 4f, ROW);
                if (v.ColorOf != c.Kind)
                {
                    v.ColorOf = c.Kind;
                    v.Amount.color = c.Kind.Color;
                }
                if (!v.On)
                {
                    v.On = true;
                    v.Go.SetActive(true);
                }
            }
            rows = Math.Min(MAX_ROWS, row + 1);
            // each row centred in the strip
            float stripW = 0f;
            for (int r = 0; r < rows; r++)
                stripW = Math.Max(stripW, rowW[r]);
            foreach (var c in chips)
                if (c.Visible)
                {
                    c.X += -rowW[c.RowIndex] / 2f;
                    c.View.Rt.anchoredPosition = HudKit.V2(c.X, -(c.RowIndex * ROW));
                }
            strip.sizeDelta = HudKit.V2(stripW, rows * ROW);
            widest = stripW;
        }
        float h = rows * ROW;
        if (note != null)
        {
            if (noteW < 0f)
            {
                noteText.text = note;
                noteW = HudKit.Width(noteText, note) + 4f;
            }
            noteA = noteAlpha;
            NoteFade();                                      // (2026-12-13) its colour when it changes, its alpha through its group
            float w = Math.Min(noteW, cap);
            var nrt = noteText.rectTransform;
            nrt.sizeDelta = HudKit.V2(w, NOTE_H);
            nrt.anchoredPosition = HudKit.V2(0, -(3f + h));     // under the strip's rows, 3 units down like the strip
            if (!noteShown)
            {
                noteShown = true;
                noteGo.SetActive(true);
            }
            widest = Math.Max(widest, w);
            h += NOTE_H;
        }
        else if (noteShown)
        {
            noteShown = false;
            noteGo.SetActive(false);
        }
        if (widest > 0f)
        {
            wantW = Math.Min(widest, cap) + SIDE;
            wantH = h + 6f;
        }
        else
        {
            wantW = TAB_W;
            wantH = TAB_H;
        }
    }

    static float Aspect(Sprite s)
    {
        var r = s.rect;
        return r.height > 0 ? Math.Clamp(r.width / r.height, 0.3f, 3f) : 1f;
    }

    // a chip's objects (from the pool when one is free)
    static void Bind(Chip c)
    {
        if (c.View != null)
            return;
        ChipView v;
        if (chipPool.Count > 0)
        {
            v = chipPool[^1];
            chipPool.RemoveAt(chipPool.Count - 1);
        }
        else
        {
            v = new ChipView();
            v.Rt = HudKit.Box(strip, "chip", 0, 0, 10, ROW);
            v.Rt.anchorMin = v.Rt.anchorMax = new Vector2(0.5f, 1);
            v.Rt.pivot = new Vector2(0, 1);
            v.Go = v.Rt.gameObject;
            v.Icon = HudKit.Img(v.Rt, "icon", 0, 0, 14, 14, null, Color.white);
            v.IconRt = v.Icon.rectTransform;
            v.Icon.preserveAspect = true;
            v.Glyph = HudKit.Text(v.Rt, "glyph", 0, 0, 12, ROW, 14f, EURO, TextAlignmentOptions.Center, true);
            v.Glyph.text = "€";
            v.Amount = HudKit.Text(v.Rt, "amount", 0, 0, 60, ROW, 13f, TEXT, TextAlignmentOptions.MidlineLeft, true);
            var mat = HudKit.GlowMaterial();
            if (mat != null)
                v.Amount.fontSharedMaterial = mat;
            v.AmountRt = v.Amount.rectTransform;
            v.On = v.GlyphOn = true;                         // (2026-12-13) as made: active, its glyph active; its amount in TEXT
            v.ColorOf = null;
        }
        v.Shown = null;                                      // the picture is given by the layout that follows (Layout)
        v.Icon.sprite = HudKit.White();
        v.Icon.enabled = false;
        v.IconOn = false;
        v.Glyph.color = c.Kind.Color;
        v.Amount.text = "+" + Amount(c.Kind, (long)Math.Round(c.Shown));
        c.ShownInt = long.MinValue;
        c.View = v;
    }

    // (2026-12-13) a chip total's width, measured once per text (the layout measured every chip on every gain: a TMP layout each); all
    // the chips' amounts have the same settings, so any one measures for all
    static float ChipWidth(TMP_Text t, string s)
    {
        if (chipWidths.TryGetValue(s, out float w))
            return w;
        w = HudKit.Width(t, s);
        if (chipWidths.Count > 256)
            chipWidths.Clear();
        chipWidths[s] = w;
        return w;
    }

    // a history part's text width ("+30 Prometium"), measured once per text on the hidden part measurer
    static float PartWidth(string s)
    {
        if (partWidths.TryGetValue(s, out float w))
            return w;
        measurings++;
        w = HudKit.Width(measurePart, s);
        if (partWidths.Count > 512)
            partWidths.Clear();
        partWidths[s] = w;
        return w;
    }

    // ------------------------------------------------------------ the history (2026-12-13: virtual, filled while the drawer is open)
    // Every entry is measured without a row (its height; a gain entry's parts laid out): the hidden measurers have a row's settings and a
    // part's width is kept by its text. Stack places all entries from the heights (an unmeasured one counts as one line until it is
    // measured: those in view first, then the newest, MEASURE_PER_FRAME a frame). Only the entries in the history's 184 units have rows
    // (from a pool; the others go back to it, inactive), at most ROWS_PER_FRAME filled a frame, the newest first; a row's place and the
    // content's size and place are written only when they moved. The look is the old one: the same heights, places, texts, pictures and
    // flashes (a row's flash starts when its entry first shows, from the entry's time, as when its row was made).
    static int layoutEpoch;                                  // a new map or language: a gain entry coming into view is laid out anew

    static void Rows(float now)
    {
        if (content == null)                                 // (Unity's check: destroyed with WindowRoot, Update builds again)
            return;
        bool more = false;
        // after a new map: the rows in view swap their pictures (no text set, no measuring)
        if (iconCheck)
        {
            iconCheck = false;
            foreach (var e in entries)
                if (e.View != null && e.Lay != null)
                    SwapIcons(e);
        }
        // heights: the entries in view first (their places must be right), then the newest ones, MEASURE_PER_FRAME TMP measurings a frame
        int lo, hi;
        measurings = 0;
        for (int pass = 0; ; pass++)
        {
            Stack();                                         // (always again after a measuring: the places below follow the heights)
            InView(out lo, out hi);
            if (pass == 3)
                break;                                       // (an entry still unmeasured in view waits for the next frame)
            bool measured = false;
            for (int i = lo; i <= hi; i++)
            {
                var e = entries[i];
                if (Stale(e))
                {
                    Measure(e);
                    measured = true;
                }
            }
            if (pass == 0)
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    var e = entries[i];
                    if (!Stale(e))
                        continue;
                    if (measurings >= MEASURE_PER_FRAME)
                    {
                        more = true;
                        break;
                    }
                    Measure(e);
                    measured = true;
                }
            if (!measured)
                break;
        }
        // rows: back to the pool when out of view; in view the newest first, ROWS_PER_FRAME filled a frame
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.View != null && (i < lo || i > hi))
            {
                Recycle(e.View);
                e.View = null;
            }
        }
        int fills = 0;
        for (int i = hi; i >= lo; i--)
        {
            var e = entries[i];
            bool fill = e.View == null || e.Refill;
            if (fill && (fills >= ROWS_PER_FRAME || e.H < 0f))
            {
                more = true;                                 // the next frame (an entry still unmeasured: after its measuring)
                fill = false;
            }
            if (fill)
            {
                fills++;
                if (e.View == null)
                {
                    e.View = TakeRow();
                    if (!e.Seen)
                    {
                        e.Seen = true;                       // its flash: decided when it first shows, from its own time
                        e.FlashFrom = now - e.At < FLASH_SEC ? e.At : -10f;
                    }
                    if (now - e.FlashFrom < FLASH_SEC)
                    {
                        if (!flashing.Contains(e))
                            flashing.Add(e);
                    }
                    else
                        SetFlash(e.View, 0f);
                }
                Fill(e);
                e.Refill = false;
            }
            if (e.View != null)
                Place(e);
        }
        Content();
        rowsDirty = more;
    }

    static float Height(Entry e) => e.H >= 0f ? e.H : LINE_H;

    // an entry to measure: never measured, changed, or a gain entry without a row laid out before a new map or language (its pictures and
    // names may differ now: laid out again with the widths kept, no TMP measuring; a row in view swaps its pictures instead, SwapIcons)
    static bool Stale(Entry e) => e.H < 0f || e.Changed || (e.View == null && e.Parts != null && e.Epoch != layoutEpoch);

    static int measurings;                                   // TMP measurings this frame (a text's height, a part's width not kept yet)

    // the entries one under the other (oldest on top) in managed numbers, the scroll kept at the bottom while it was there
    static void Stack()
    {
        float y = 0f;
        foreach (var e in entries)
        {
            e.Y = y;
            y += Height(e) + ROW_GAP;
        }
        contentH = Math.Max(0f, y - ROW_GAP);
        float max = Math.Max(0f, contentH - HIST_H);
        scroll = stick ? max : Math.Clamp(scroll, 0f, max);
    }

    // the entries in the history's 184 units at this scroll, and VIEW_PAD round them (a row's flash reaches 1 unit above and below it)
    static void InView(out int lo, out int hi)
    {
        float top = scroll - VIEW_PAD, bottom = scroll + HIST_H + VIEW_PAD;
        int n = entries.Count, i = 0;
        while (i < n && entries[i].Y + Height(entries[i]) <= top)
            i++;
        lo = i;
        while (i < n && entries[i].Y < bottom)
            i++;
        hi = i - 1;
    }

    // a row at its entry's place (written only when it moved)
    static void Place(Entry e)
    {
        var r = e.View;
        if (r.SetY != e.Y)
        {
            r.SetY = e.Y;
            r.Rt.anchoredPosition = HudKit.V2(0, -e.Y);
        }
    }

    // the content's size and its scroll (written only when they changed)
    static void Content()
    {
        if (contentH != shownContentH)
        {
            shownContentH = contentH;
            content.sizeDelta = HudKit.V2(HIST_W, contentH);
        }
        if (scroll != shownScroll)
        {
            shownScroll = scroll;
            content.anchoredPosition = HudKit.V2(0, scroll);
        }
    }

    // an entry's height without a row: a text entry as its row would wrap it (the text measurer, 322 units), a gain entry's parts laid out
    // as its row flows them (the names in the client's language and the pictures as they are now, the widths kept by their text)
    static void Measure(Entry e)
    {
        if (e.Parts == null)
        {
            e.Lay = null;
            measurings++;
            e.H = Math.Max(LINE_H, (float)Math.Ceiling(HudKit.Height(measureText, e.Text ?? "", TEXT_W)));
        }
        else
        {
            var lay = e.Lay != null && e.Lay.Length == e.Parts.Count ? e.Lay : new PartLay[e.Parts.Count];
            float x = STAMP_W, y = 0f;
            for (int k = 0; k < e.Parts.Count; k++)
            {
                var part = e.Parts[k];
                var kind = Named(part.Kind);
                string text = "+" + Amount(kind, part.Amount) + " " + kind.Name;
                var icon = kind.IconNow(out bool waiting);           // once per part (a lookup and a Unity check)
                iconWait |= waiting;
                float ih = kind.Currency ? H_CUR_ICON : H_ITEM_ICON;
                float iw = icon != null ? ih * Aspect(icon) : kind.Glyph != null ? 8f : 0f;
                float tw = PartWidth(text) + 2f;
                float w = iw + (iw > 0 ? H_ICON_GAP : 0f) + tw;
                if (x > STAMP_W && x + w > STAMP_W + TEXT_W)
                {
                    x = STAMP_W;
                    y += LINE_H;
                }
                var l = lay[k] ??= new PartLay();
                l.Kind = kind;
                l.Text = text;
                l.Icon = icon;
                l.X = x;
                l.Y = y;
                l.Iw = iw;
                l.Ih = ih;
                l.Tw = tw;
                x += w + FLOW_GAP;
            }
            e.Lay = lay;
            e.H = y + LINE_H;
        }
        e.Epoch = layoutEpoch;
        e.Changed = false;
        e.Refill = true;                                     // its row (in view now or later) shows it anew
    }

    // a new map: a gain row in view takes its pictures anew; a picture that keeps its place is only swapped (no text set, no measuring);
    // one that came, went or changed its shape lays the row out again (measured and filled, as before for every gain row)
    static void SwapIcons(Entry e)
    {
        var r = e.View;
        for (int k = 0; k < e.Lay.Length && k < r.Parts.Count; k++)
        {
            var l = e.Lay[k];
            var icon = l.Kind.IconNow(out bool waiting);
            iconWait |= waiting;
            if (ReferenceEquals(icon, l.Icon))
                continue;
            bool had = (object)l.Icon != null, has = (object)icon != null;
            if (had != has || (has && l.Ih * Aspect(icon) != l.Iw))
            {
                e.Changed = true;
                return;
            }
            l.Icon = icon;
            r.Parts[k].Icon.sprite = icon;
        }
        e.Epoch = layoutEpoch;
    }

    static Row TakeRow()
    {
        Row r;
        if (rowPool.Count > 0)
        {
            r = rowPool[^1];
            rowPool.RemoveAt(rowPool.Count - 1);
            r.Go.SetActive(true);
            return r;
        }
        r = new Row();
        r.Rt = HudKit.Box(content, "row", 0, 0, HIST_W, LINE_H);
        r.Go = r.Rt.gameObject;
        r.Flash = HudKit.Img(r.Rt, "flash", -4, -1, HIST_W + 8, LINE_H + 2, null, GLOW);
        r.FlashRt = r.Flash.rectTransform;
        r.FlashGroup = Fader(r.Flash.gameObject, 0f);        // in its colour at full alpha, faded by its group, off until it flashes
        r.Flash.enabled = false;
        r.Stamp = HudKit.Text(r.Rt, "stamp", 0, 0, STAMP_W, LINE_H, 11f, DIM, TextAlignmentOptions.TopLeft, false);
        r.Text = HudKit.Text(r.Rt, "text", STAMP_W, 0, TEXT_W, LINE_H, 11f, TEXT, TextAlignmentOptions.TopLeft, false, true, true);
        r.TextRt = r.Text.rectTransform;
        return r;
    }

    static void Recycle(Row r)
    {
        if (r == null || r.Go == null)
            return;
        r.Go.SetActive(false);
        rowPool.Add(r);
    }

    // an entry leaves the history (the 200 cap): its row back to the pool, its flash forgotten
    static void Drop(Entry e)
    {
        if (e.View != null)
        {
            Recycle(e.View);
            e.View = null;
        }
        flashing.Remove(e);
    }

    // a row's texts and pictures from its entry's measured layout (nothing measured here): a text entry wraps in 322 units; a gain entry's
    // parts flow (icon, "+8 Christmas Token"), 14 units apart
    static void Fill(Entry e)
    {
        var r = e.View;
        r.Stamp.text = e.Stamp;
        if (e.Parts == null)
        {
            foreach (var p in r.Parts)
                PartOn(p, false);
            if (!r.TextOn)
            {
                r.TextOn = true;
                r.Text.gameObject.SetActive(true);
            }
            r.Text.text = e.Text ?? "";
            r.TextRt.sizeDelta = HudKit.V2(TEXT_W, e.H);
        }
        else
        {
            if (r.TextOn)
            {
                r.TextOn = false;
                r.Text.gameObject.SetActive(false);
            }
            // one line high at least (TMP drops a line taller than its box; top-aligned, the text stays where it is)
            float boxH = Math.Max(LINE_H, HudKit.LineHeight(HudKit.Font(), 11f) + 0.5f);
            int k = 0;
            foreach (var l in e.Lay)
            {
                var v = k < r.Parts.Count ? r.Parts[k] : NewPart(r);
                k++;
                v.Rt.anchoredPosition = HudKit.V2(l.X, -l.Y);
                v.IconRt.sizeDelta = HudKit.V2(l.Iw, l.Ih);
                v.IconRt.anchoredPosition = HudKit.V2(0, -(LINE_H - l.Ih) / 2f);
                v.Icon.sprite = l.Icon ?? HudKit.White();
                v.Icon.enabled = l.Icon != null;
                v.Glyph.gameObject.SetActive(l.Icon == null && l.Kind.Glyph != null);
                v.Glyph.color = l.Kind.Color;
                v.AmountRt.anchoredPosition = HudKit.V2(l.Iw + (l.Iw > 0 ? H_ICON_GAP : 0f), 0);
                v.AmountRt.sizeDelta = HudKit.V2(l.Tw + 2f, boxH);
                v.Amount.text = l.Text;
                PartOn(v, true);
            }
            for (; k < r.Parts.Count; k++)
                PartOn(r.Parts[k], false);
        }
        r.Rt.sizeDelta = HudKit.V2(HIST_W, e.H);
        r.FlashRt.sizeDelta = HudKit.V2(HIST_W + 8, e.H + 2);
    }

    static void PartOn(PartView v, bool on)
    {
        if (v.On == on)
            return;
        v.On = on;
        v.Go.SetActive(on);
    }

    static PartView NewPart(Row r)
    {
        var v = new PartView();
        v.Rt = HudKit.Box(r.Rt, "part", 0, 0, 100, LINE_H);
        v.Go = v.Rt.gameObject;
        v.Icon = HudKit.Img(v.Rt, "icon", 0, 0, 11, 11, null, Color.white);
        v.Icon.preserveAspect = true;
        v.IconRt = v.Icon.rectTransform;
        v.Glyph = HudKit.Text(v.Rt, "glyph", 0, 0, 8, LINE_H, 11f, EURO, TextAlignmentOptions.TopLeft, true);
        v.Glyph.text = "€";
        v.Amount = HudKit.Text(v.Rt, "amount", 0, 0, 80, LINE_H, 11f, TEXT, TextAlignmentOptions.TopLeft, false);
        v.AmountRt = v.Amount.rectTransform;
        r.Parts.Add(v);
        return v;
    }

    // the flashes of new entries, on the rows that show them (an entry out of view keeps its time: back in view within 1.4 s it still
    // flashes, as its row did before)
    static void Flashes(float now)
    {
        for (int i = flashing.Count - 1; i >= 0; i--)
        {
            var e = flashing[i];
            float t = (now - e.FlashFrom) / FLASH_SEC;
            if (t >= 1f)
            {
                if (e.View != null)
                    SetFlash(e.View, 0f);
                flashing.RemoveAt(i);
                continue;
            }
            if (e.View != null)
                SetFlash(e.View, FLASH_A * (1f - t));
        }
    }

    // a row's flash at alpha a (its group's: the image is not rebuilt each frame), off at 0
    static void SetFlash(Row r, float a)
    {
        if (a > 0f)
        {
            if (!r.FlashOn)
            {
                r.FlashOn = true;
                r.Flash.enabled = true;
            }
            r.FlashGroup.alpha = a;
        }
        else if (r.FlashOn)
        {
            r.FlashOn = false;
            r.Flash.enabled = false;
        }
    }

    // ------------------------------------------------------------ LiveCheck
    internal static string Report()
    {
        var b = new System.Text.StringBuilder();
        b.Append($"setting {(on ? "on" : "off")}, shown {shown}, open {open} ({drawerP:0.##}), unread {unread}{(alert ? " alert" : "")}, ");
        b.Append($"client gain lines {(gainLines ? "shown (gain_lines on)" : "left out while the tab shows")}: {linesLeftOut} left out in the gain's call, "
                 + $"{linesLeftLate} a moment after, ");
        b.Append($"tab {tabW:0}x{tabH:0} (wanted {wantW:0}x{wantH:0}), title '{(title != null ? title.text : "-")}'");
        if (root != null)
            b.Append($", at {root.anchoredPosition} (kept {rootPos.x:0},{rootPos.y:0}; place file {PLACE}.txt)");
        b.Append(", " + ClientLines.Report() + (iconWait ? ", a picture waits for loads" : ""));
        b.Append(stripOn ? $", strip {stripAlpha:0.##}:" : ", no strip");
        foreach (var c in chips)
            b.Append($" [{c.Kind.Key} +{c.Total} shown {(c.View != null ? c.View.Amount.text : "-")}{(c.Visible ? "" : " (no room)")}]");
        if (note != null)
            b.Append($", note '{note}' {noteAlpha:0.##}");
        // (2026-12-13) the virtual history: rows with objects (in view) and in the pool, entries measured; the cargo box errors swallowed
        int rowsShown = 0, measured = 0;
        foreach (var e in entries)
        {
            if (e.View != null)
                rowsShown++;
            if (e.H >= 0f)
                measured++;
        }
        b.Append($", history rows {rowsShown} in view + {rowPool.Count} pooled, {measured}/{entries.Count} measured, content {contentH:0} at {scroll:0}");
        if (oreErrors > 0)
            b.Append($", cargo box handler errors swallowed {oreErrors}x");
        b.Append($", {entries.Count} entries; last:");
        for (int i = Math.Max(0, entries.Count - 6); i < entries.Count; i++)
            b.Append(" | " + Describe(entries[i]));
        return b.ToString();
    }

    static string Describe(Entry e)
    {
        if (e.Parts == null)
            return e.Stamp + " " + (e.Text != null && e.Text.Length > 80 ? e.Text.Substring(0, 80) + "…" : e.Text);
        var parts = new List<string>();
        foreach (var p in e.Parts)
            parts.Add("+" + Amount(p.Kind, p.Amount) + " " + p.Kind.Name + (p.Kind.Icon != null ? " (" + p.Kind.Icon.name + ")" : p.Kind.Glyph != null ? " (" + p.Kind.Glyph + ")" : " (no icon)"));
        return e.Stamp + " " + string.Join("  ", parts);
    }

    // a fake gain burst through the hook's own path (the client itself does not see these lines: its credits stay as they are)
    internal static void TestGains(int round)
    {
        string[][] lines = round == 0
            ? new[]
            {
                new[] { "0", "LM", "ST", "CRE", "1600", "0" }, new[] { "0", "LM", "ST", "URI", "4", "0" },
                new[] { "0", "LM", "ST", "EP", "1660", "0", "1" }, new[] { "0", "LM", "ST", "HON", "16", "0" },
                new[] { "0", "LM", "ST", "LOT", "resource_ore_prometium", "30" }, new[] { "0", "LM", "ST", "LOT", "resource_ore_terbium", "30" },
                new[] { "0", "LM", "ST", "LOT", "resource_ore_endurium", "20" },
            }
            : new[]
            {
                new[] { "0", "LM", "ST", "CRE", "8000", "0" }, new[] { "0", "LM", "ST", "URI", "20", "0" },
                new[] { "0", "LM", "ST", "EP", "8302", "0", "1" }, new[] { "0", "LM", "ST", "HON", "30", "0" },
                new[] { "0", "LM", "ST", "JPE", "0.05", "3.43" },
            };
        foreach (var l in lines)
        {
            var arr = GcSafe.NewStrings(l);       // (2026-12-13) filled through the GC's write barrier (GcSafe.cs)
            GainLine(arr);
            GainDone();
        }
    }

    internal static RectTransform Tab() => tab != null && shown ? tab : null;

    // ------------------------------------------------------------ the pictures, drawn once (white: tinted by the images)
    // (freeze audit 2026-12-13) no Unity call inside a painter (HudKit.Rgba, points by HudKit.V2): the same bytes as before
    static class Art
    {
        // every picture of the tab (HudKit.PaintAhead runs this in its ahead mode: the painters go to the worker)
        internal static void All()
        {
            TabFill();
            TabLine();
            LipFill();
            LipLine();
            DrawerFill();
            DrawerLine();
            Arrow();
            HudKit.White();
        }

        // the tab: square top (its line is a separate image), 8-unit chamfers at the bottom; 9-sliced
        static readonly Vector2[] TAB = { HudKit.V2(0, -10), HudKit.V2(0, 16), HudKit.V2(8, 24), HudKit.V2(24, 24), HudKit.V2(32, 16), HudKit.V2(32, -10) };
        // the lip under the tab's middle (48 wide, 7 deep below the tab's bottom; 2 units of it above the bottom cover the tab's line)
        static readonly Vector2[] LIP = { HudKit.V2(0, -10), HudKit.V2(0, 2), HudKit.V2(7, 9), HudKit.V2(41, 9), HudKit.V2(48, 2), HudKit.V2(48, -10) };
        // the drawer: 14-unit chamfers at the bottom; 9-sliced to 400 x 204
        static readonly Vector2[] DRAWER = { HudKit.V2(0, 0), HudKit.V2(0, 34), HudKit.V2(14, 48), HudKit.V2(34, 48), HudKit.V2(48, 34), HudKit.V2(48, 0) };

        internal static Sprite TabFill() => HudKit.PolySprite("log_tab", 32, 24, TAB, false, LINE, new Vector4(10, 10, 10, 1));
        internal static Sprite TabLine() => HudKit.PolySprite("log_tab", 32, 24, TAB, true, LINE, new Vector4(10, 10, 10, 1));
        internal static Sprite LipFill() => HudKit.PolySprite("log_lip", 48, 11, LIP, false, LINE, default);
        internal static Sprite LipLine() => HudKit.PolySprite("log_lip", 48, 11, LIP, true, LINE, default);
        internal static Sprite DrawerFill() => HudKit.PolySprite("log_drawer", 48, 48, DRAWER, false, LINE, new Vector4(16, 16, 16, 4));
        internal static Sprite DrawerLine() => HudKit.PolySprite("log_drawer", 48, 48, DRAWER, true, LINE, new Vector4(16, 16, 16, 4));

        // the arrow in the lip, pointing down (flipped when the drawer is open)
        internal static Sprite Arrow()
        {
            var tri = new[] { HudKit.V2(0, 0), HudKit.V2(8, 0), HudKit.V2(4, 4) };
            const int S = 4;
            return HudKit.Make("log_arrow", 8, 4, S, (x, y) =>
                HudKit.Rgba(255, 255, 255, (byte)(255 * HudKit.FillCover(HudKit.Dist(tri, x, y), 1f / S))), default);
        }
    }
}
