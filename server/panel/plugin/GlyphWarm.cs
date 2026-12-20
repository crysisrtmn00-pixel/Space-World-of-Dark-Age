// New letters of TMP texts put into the font atlases in one batch per text instead of one at a time, and the letters of new ship names ahead
// of time, a few a frame (2026-12-20, second freeze round for "микрофризы, когда подлетают боты и дерутся между собой" / "добей").
// What the remaining freezes were (live f_fps, client 1.1.121, bot waves on 4-4, after LabelDefer.cs and the server's announce budget):
// every client frame over 100 ms (103-409 ms) had the main thread waiting ~80 % of the frame in UnityPlayer's render-thread wait
// (MsgWaitForMultipleObjects under the frame's rendering) while one other thread of the client ran at 100 % for that time. In the 80 ms
// before such a wait the main thread was 45x more often than elsewhere in TMP_FontAsset.TryAddCharacterInternal ->
// FontEngine.TryAddGlyphToTexture, called from the canvas layout (Canvas.SendWillRenderCanvases -> ContentSizeFitter -> TMP_Text
// .GetPreferredWidth -> ParseInputText) of the labels of ships just made. The bots' nicknames (and titles) bring letters the client's
// dynamic TMP fonts ('ARIALUNI SDF' and the fonts falling back to it) do not hold yet; TMP adds each missing letter on its own
// (FontEngine.TryAddGlyphToTexture), and every addition is work for the render thread / GPU that the next frame waits for: a name with a
// dozen new letters was a 100-400 ms frame. Measured later (next runs, sampler): an atlas update costs ~35-40 ms plus ~12 ms a letter,
// whether the letters come one by one or in one batch (TMP_FontAsset.TryAddCharacters -> FontEngine.TryAddGlyphsToTexture).
// Now:
//   - TMP_Text.ParseInputText (every time a text is measured or built anew) is preceded by a look at its letters: the ones no font of its
//     chain (the font, its fallbacks, TMP's general fallbacks and default font, in TMP's own order) holds yet are added right there, in one
//     TryAddCharacters per dynamic font of the chain, so TMP finds them all and adds none one by one. Letters seen before are a managed set
//     lookup (no il2cpp call); a new letter costs a HasCharacter per font of the chain up to the first dynamic one.
//   - the live check after that showed the cost is per letter, not per update (the GPU draws each new letter's distance field; the render
//     thread waits for it): a batch of 9 letters still made a 140 ms frame. So a new ship's label (UnitDataComponentSystem.UpdateName:
//     name, clan, title) needing more than NOW_MAX new letters is switched off (its TMP texts disabled: not measured, not drawn) and its
//     letters are added BATCH at a time every GAP frames (BATCH adapts: halved when the next frames were > SLOW_MS longer than usual,
//     doubled when < CHEAP_MS); once they are all in (or after HOLD_MAX_S, or a new name) the texts are switched on and the label laid out
//     (UnitDataComponentSystem.UpdateLayout, through LabelDefer.cs). The ship, its bars and drones show at once; only a name with many new
//     letters appears a little later - never with boxes. Letters queued without a held label are added the same way, a few a frame.
//   - round 3 (user "Да, убирай"): every letter of the bot pack's names and clan tags (name_letters.json, the panel writes it at PLAY,
//     the most used first; 835 letters for pack 3) is put into the name labels' font chain before ships bring them (Prewarm): on the launch
//     screen into the fonts named as the label font of the last session (glyph_warm_font.txt), and - live check: the labels' 'ARIALUNI SDF'
//     is another object than the launch screen's ones of that name - into the labels' own font right after the login (WARM_LOGIN letters
//     a frame, ~90 frames once a session), later in quiet moments only. With it the bot-wave scene had no frame over 100 ms.
// Letters no font of the chain has are remembered too (TMP draws its missing-letter box for them, as before). Nothing else changes: same
// fonts, same atlases, same fallbacks, each letter ends up in the font TMP would have put it in. On any error the letters are left to TMP.
// LiveCheck: Report() in the perfab windows ("glyph warm: ...") and a "glyph warm: ..." log line a minute while it works.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using TMPro;

namespace OpenOrbit;

static class GlyphWarm
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal static bool Paused;                    // true: nothing is checked or added (TMP adds letters itself, as before)
    const int GAP = 2;                              // frames between two spread batches
    const int BATCH_MIN = 1, BATCH_MAX = 4, BATCH_START = 2;
    const int NOW_MAX = 2;                          // a new ship's label needing more new letters than this is drawn once they are in
    const double HOLD_MAX_S = 2.0;                  // ... at the latest after this (TMP adds what is left, in one batch at its measuring)
    const double SLOW_MS = 30.0, CHEAP_MS = 12.0;   // a batch's cost (the next frames over the usual frame) that halves / doubles BATCH
    const double CHAIN_TTL_S = 5.0;                 // a font's chain read again after this (FontFallback adds fallbacks while running)

    sealed class Chain
    {
        public TMP_FontAsset primary;
        public readonly List<TMP_FontAsset> fonts = new();
        public long readAt;
        public readonly HashSet<char> known = new();        // in a font of the chain (or in none: TMP draws its box, as before)
        public readonly List<char> pending = new();         // not in any font of the chain yet, in the order seen
        public readonly HashSet<char> pendingSet = new();
    }

    static readonly Dictionary<IntPtr, Chain> chains = new();

    // a ship's label whose texts wait for their new letters (switched off meanwhile: TMP neither measures nor draws them)
    sealed class Hold
    {
        public UnitDataComponent comp;
        public readonly List<TMP_Text> labels = new();
        public readonly List<(Chain ch, string letters)> need = new();
        public long since;
    }

    // ---- pre-warm (round 3): every letter of the bot pack's names and clan tags (name_letters.json, written by the panel at PLAY, the
    // most used first) into the name labels' font chain before ships bring them: WARM_LAUNCH letters a frame on the launch screen (the
    // name font found by the name remembered from the last session, glyph_warm_font.txt), WARM_LOGIN a frame in the first WARM_LOGIN_S s
    // after the first name label of the session (the map is just being built), then WARM_IDLE letters every WARM_IDLE_GAP frames while no
    // ship label was made for WARM_QUIET_S s and nothing is held.
    const int WARM_LAUNCH = 48, WARM_LOGIN = 8, WARM_IDLE = 2, WARM_IDLE_GAP = 45, WARM_SCAN = 120;
    const double WARM_LOGIN_S = 25.0, WARM_QUIET_S = 2.0;
    static string warmLetters;                     // null: not read yet; "": none
    static int warmPos, warmIdle, warmFindTries;
    static long warmLoginAt, lastName, warmFindAt;
    static TMP_FontAsset nameFont;                 // the last name label font seen in the game
    static readonly List<TMP_FontAsset> warmTargets = new();   // fonts (chains) to warm, the first one now
    static readonly HashSet<IntPtr> warmDone = new();          // fonts warmed (or being warmed) already
    static int warmFonts, playLogged;
    static bool inWarm;
    static string savedFontName;
    static long warmAdded, warmSteps, warmKnown, warmLaunchSteps, warmLoginSteps, warmIdleSteps;
    static bool warmDoneSaid;
    static double warmMs;

    static readonly Dictionary<IntPtr, Hold> holds = new();
    static readonly List<IntPtr> holdOrder = new();
    static long held, released, timedOut;
    static double heldMsMax;
    static bool started, busy;
    static int batch = BATCH_START, sinceFlush = 1000, watch, logged;
    static double ema = 12.0, watchMax;
    static long lastTs, parseTicks, nextLog, singles;
    static int singleLogged;
    static string lastText;
    static readonly StringBuilder sb = new();
    // counted for the Report
    static long namesSeen, parses, lettersQueued, spreadBatches, spreadLetters, nowBatches, nowLetters, inNoFont, errors;
    static double flushMsMax, flushMsSum, costMax;

    internal static void Apply(Harmony h)
    {
        var p = AccessTools.Method(typeof(TMP_Text), "ParseInputText");
        if (p == null)
            throw new MissingMethodException("TMP_Text.ParseInputText");
        h.Patch(p, prefix: new HarmonyMethod(typeof(GlyphWarm), nameof(ParseBefore)));
        // TMP's own one-letter additions counted (and the first ones logged with the text being parsed): what is still left to TMP
        var one = AccessTools.Method(typeof(TMP_FontAsset), "TryAddCharacterInternal");
        if (one != null)
            h.Patch(one, prefix: new HarmonyMethod(typeof(GlyphWarm), nameof(OneBefore)));
        var m = AccessTools.Method(typeof(UnitDataComponentSystem), nameof(UnitDataComponentSystem.UpdateName));
        if (m != null)      // after FontFallback's postfix (it may rewrite the name): the text as it will be drawn
            h.Patch(m, postfix: new HarmonyMethod(typeof(GlyphWarm), nameof(NameAfter)) { priority = Priority.Last });
        else
            Log?.LogWarning("glyph warm: UnitDataComponentSystem.UpdateName not found (names are not warmed ahead)");
        started = true;
    }

    // ---- TMP_Text.ParseInputText prefix: the text's new letters in one batch before TMP adds them one by one
    static void ParseBefore(TMP_Text __instance)
    {
        if (Paused || busy || __instance is null)
            return;
        long t0 = Stopwatch.GetTimestamp();
        try
        {
            parses++;
            var f = __instance.font;
            if (!Alive(f))
                return;
            string s = __instance.text;
            lastText = s;
            if (string.IsNullOrEmpty(s))
                return;
            var ch = ChainOf(f);
            // TMP draws upper-case letters for these styles (UpperCase / SmallCaps; tags <uppercase> <allcaps> <smallcaps>), lower-case for
            // LowerCase / <lowercase>: those are the letters it looks up
            var st = __instance.fontStyle;
            int cases = ((st & (FontStyles.UpperCase | FontStyles.SmallCaps)) != 0 ? 1 : 0) | ((st & FontStyles.LowerCase) != 0 ? 2 : 0);
            if (s.IndexOf('<') >= 0)
            {
                if (s.IndexOf("<uppercase>", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("<allcaps>", StringComparison.OrdinalIgnoreCase) >= 0
                    || s.IndexOf("<smallcaps>", StringComparison.OrdinalIgnoreCase) >= 0)
                    cases |= 4;
                if (s.IndexOf("<lowercase>", StringComparison.OrdinalIgnoreCase) >= 0)
                    cases |= 8;
            }
            Scan(ch, f, s, cases);
            if (ch.pending.Count > 0)
            {
                string need = PendingOf(ch, s, cases);
                if (need.Length > 0)
                {
                    FlushLetters(ch, need);
                    nowBatches++;
                    nowLetters += need.Length;
                }
            }
        }
        catch (Exception e)
        {
            Err(e);
        }
        finally
        {
            parseTicks += Stopwatch.GetTimestamp() - t0;
        }
    }

    // ---- UpdateName postfix: the label's letters queued (added a few a frame until the label is drawn)
    static void NameAfter(UnitDataComponent __0)
    {
        if (Paused || busy || __0 is null)
            return;
        try
        {
            namesSeen++;
            lastName = Stopwatch.GetTimestamp();
            var nl = __0.NameLable;
            if (Alive(nl) && Alive(nl.font) && (nameFont is null || nl.font.Pointer != nameFont.Pointer))
            {
                // the font name labels really use (round 3, live check: a font found by its name on the launch screen can be another
                // object with the same name, so the labels' own one is warmed too when it was not)
                nameFont = nl.font;
                IntPtr fp = nameFont.Pointer;
                bool warmed = warmDone.Contains(fp);
                Log?.LogInfo($"glyph warm: name labels use font '{nameFont.name}' ({(warmed ? "warmed already" : "not warmed yet: warmed now")})");
                if (!warmed)
                {
                    warmDone.Add(fp);
                    warmTargets.Insert(0, nameFont);
                    warmPos = 0;
                    warmDoneSaid = false;
                    warmLoginAt = lastName;
                }
                SaveFontName(nameFont.name);
            }
            IntPtr cp = __0.Pointer;
            if (holds.ContainsKey(cp))
                Release(cp, false);                 // a new name for a held label: looked at again below
            var h = new Hold { comp = __0 };
            int total = 0;
            foreach (var l in new[] { __0.NameLable, __0.ClanLable, __0.TitleLable })
            {
                var (ch, need) = Queue(l);
                if (need.Length == 0)
                    continue;
                h.labels.Add(l);
                h.need.Add((ch, need));
                total += need.Length;
            }
            if (total > NOW_MAX)
            {
                foreach (var l in h.labels)
                    l.enabled = false;              // not measured or drawn until its letters are in (Pump)
                h.since = Stopwatch.GetTimestamp();
                holds[cp] = h;
                holdOrder.Add(cp);
                held++;
            }
        }
        catch (Exception e)
        {
            Err(e);
        }
    }

    static void Err(Exception e)
    {
        errors++;
        if (logged++ < 3)
            Log?.LogWarning("glyph warm: " + e.Message);
    }

    static bool Alive(UnityEngine.Object o) => o is not null && o.m_CachedPtr != IntPtr.Zero;

    // a label's new letters queued; its chain and the letters of its text still to be added
    static (Chain, string) Queue(TMP_Text l)
    {
        if (!Alive(l) || !l.enabled)
            return (null, "");
        var f = l.font;
        if (!Alive(f))
            return (null, "");
        string s = l.text;
        if (string.IsNullOrEmpty(s))
            return (null, "");
        var ch = ChainOf(f);
        var st = l.fontStyle;
        int cases = ((st & (FontStyles.UpperCase | FontStyles.SmallCaps)) != 0 ? 1 : 0) | ((st & FontStyles.LowerCase) != 0 ? 2 : 0);
        Scan(ch, f, s, cases);
        return (ch, ch.pending.Count > 0 ? PendingOf(ch, s, cases) : "");
    }

    // the letters of s (and their case variants for `cases`) that wait in the chain's queue, each once
    static string PendingOf(Chain ch, string s, int cases)
    {
        sb.Clear();
        foreach (char c in s)
        {
            Add(ch, c);
            if (cases != 0)
            {
                Add(ch, char.ToUpper(c));
                Add(ch, char.ToUpperInvariant(c));
                Add(ch, char.ToLower(c));
                Add(ch, char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }

    static void Add(Chain ch, char c)
    {
        if (ch.pendingSet.Contains(c))
        {
            for (int i = 0; i < sb.Length; i++)
                if (sb[i] == c)
                    return;
            sb.Append(c);
        }
    }

    // a held label switched on again (its letters are in, it waited HOLD_MAX_S, or a new name came) and laid out (LabelDefer may hold that)
    static void Release(IntPtr cp, bool layout)
    {
        if (!holds.TryGetValue(cp, out var h))
            return;
        holds.Remove(cp);
        holdOrder.Remove(cp);
        released++;
        double ms = (Stopwatch.GetTimestamp() - h.since) * 1000.0 / Stopwatch.Frequency;
        if (ms > heldMsMax)
            heldMsMax = ms;
        bool any = false;
        foreach (var l in h.labels)
            if (Alive(l))
            {
                l.enabled = true;
                any = true;
            }
        if (layout && any && Alive(h.comp?.Obj))
            UnitDataComponentSystem.UpdateLayout(h.comp);
    }

    static bool Ready(Hold h)
    {
        foreach (var (ch, letters) in h.need)
            foreach (char c in letters)
                if (ch.pendingSet.Contains(c))
                    return false;
        return true;
    }

    // TMP_FontAsset.TryAddCharacterInternal prefix (no change): TMP adding one letter itself (not inside our batch)
    static void OneBefore(TMP_FontAsset __instance, uint __0)
    {
        if (busy || Paused)
            return;
        singles++;
        if (singleLogged < 25)
            try
            {
                singleLogged++;
                string t = lastText ?? "";
                Log?.LogInfo(FormattableString.Invariant($"glyph warm: TMP adds U+{__0:X4} '{(__0 < 0x10000 ? ((char)__0).ToString() : "?")}' to '{__instance.name}' alone; last text parsed '{(t.Length > 60 ? t.Substring(0, 60) : t)}'"));
            }
            catch (Exception)
            {
            }
    }

    // the letters of s no font of the chain holds yet go to its queue; true when there was a new one. cases: 1 upper-case style, 2 lower-case
    // style, 4 / 8 upper / lower-case tags in the text (the letter as written and its case variant both)
    static bool Scan(Chain ch, TMP_FontAsset f, string s, int cases)
    {
        bool added = false, tag = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (tag)
            {
                if (c == '>')
                    tag = false;
                continue;
            }
            if (c == '<' && s.IndexOf('>', i + 1) > i)
            {
                tag = true;                         // rich-text tags (<sup>, <color=...>) are not drawn
                continue;
            }
            if (c < 0x21 || char.IsSurrogate(c))
                continue;
            if (cases == 0)
            {
                added |= One(ch, f, c);
                continue;
            }
            if ((cases & 3) == 0 || (cases & 12) != 0)
                added |= One(ch, f, c);
            if ((cases & 5) != 0)
            {
                added |= One(ch, f, char.ToUpper(c));
                added |= One(ch, f, char.ToUpperInvariant(c));
            }
            if ((cases & 10) != 0)
            {
                added |= One(ch, f, char.ToLower(c));
                added |= One(ch, f, char.ToLowerInvariant(c));
            }
        }
        return added;
    }

    // TMP's order (TMP_FontAssetUtilities.GetCharacterFromFontAsset_Internal): a font's table first, then - for a dynamic font - an
    // addition to that font if its face has the letter, only then the next font. So a letter is settled only when it is in the table of a
    // font before the first dynamic font that lacks it in its table; else the batch (Flush) walks the chain the same way.
    static bool One(Chain ch, TMP_FontAsset f, char c)
    {
        if (ch.known.Contains(c) || ch.pendingSet.Contains(c))
            return false;
        if (ch.fonts.Count == 0)
            ChainOf(f);
        foreach (var g in ch.fonts)
        {
            if (!Alive(g))
                continue;
            if (g.HasCharacter(c, false, false))    // found here without an addition: known (no il2cpp call for it again)
            {
                ch.known.Add(c);
                return false;
            }
            if (g.atlasPopulationMode == AtlasPopulationMode.Dynamic)
                break;                              // TMP would try to add it to this font: the batch does that
        }
        ch.pending.Add(c);
        ch.pendingSet.Add(c);
        lettersQueued++;
        return true;
    }

    static Chain ChainOf(TMP_FontAsset f)
    {
        IntPtr k = f.Pointer;
        if (!chains.TryGetValue(k, out var ch))
            chains[k] = ch = new Chain { primary = f };
        long now = Stopwatch.GetTimestamp();
        if (ch.fonts.Count == 0 || (now - ch.readAt) > CHAIN_TTL_S * Stopwatch.Frequency)
        {
            ch.readAt = now;
            ch.fonts.Clear();
            var seen = new HashSet<IntPtr>();
            Visit(f, ch.fonts, seen, 0);
            try
            {
                var g = TMP_Settings.fallbackFontAssets;
                if (g != null)
                    for (int i = 0; i < g.Count; i++)
                        Visit(g[i], ch.fonts, seen, 0);
                Visit(TMP_Settings.defaultFontAsset, ch.fonts, seen, 0);
            }
            catch (Exception)
            {
            }
        }
        return ch;
    }

    // TMP's own order: the font, then its fallbacks (each with its own fallbacks), depth first
    static void Visit(TMP_FontAsset f, List<TMP_FontAsset> outl, HashSet<IntPtr> seen, int depth)
    {
        if (!Alive(f) || depth > 8 || !seen.Add(f.Pointer))
            return;
        outl.Add(f);
        var t = f.fallbackFontAssetTable;
        if (t == null)
            return;
        for (int i = 0; i < t.Count; i++)
            Visit(t[i], outl, seen, depth + 1);
    }

    // the first n queued letters of a chain into its fonts
    static void Flush(Chain ch, int n)
    {
        n = Math.Min(n, ch.pending.Count);
        if (n <= 0)
            return;
        sb.Clear();
        for (int i = 0; i < n; i++)
            sb.Append(ch.pending[i]);
        FlushLetters(ch, sb.ToString());
    }

    // these queued letters of a chain into its fonts (one TryAddCharacters per dynamic font: one atlas update per font)
    static void FlushLetters(Chain ch, string s)
    {
        if (s.Length == 0)
            return;
        if (!inWarm && warmDoneSaid && playLogged < 20)
            try
            {
                playLogged++;               // letters still new after the pre-warm: which font and which letters (for the next round)
                Log?.LogInfo($"glyph warm: in play {s.Length} new letter(s) for '{ch.primary?.name}': '{s}'; last text parsed '{(lastText ?? "").Substring(0, Math.Min(50, (lastText ?? "").Length))}'");
            }
            catch (Exception)
            {
            }
        foreach (char c in s)
        {
            if (ch.pendingSet.Remove(c))
                ch.pending.Remove(c);
            ch.known.Add(c);                        // done whatever happens: never tried again by us (TMP still tries, as before)
        }
        long t0 = Stopwatch.GetTimestamp();
        busy = true;
        try
        {
            if (ch.fonts.Count == 0)
                ChainOf(ch.primary);
            foreach (var f in ch.fonts)
            {
                if (s.Length == 0)
                    break;
                if (!Alive(f))
                    continue;
                if (f.atlasPopulationMode == AtlasPopulationMode.Dynamic)
                {
                    f.TryAddCharacters(s, out string miss, false);
                    s = miss ?? "";
                }
                else
                {
                    sb.Clear();
                    foreach (char c in s)
                        if (!f.HasCharacter(c, false, false))
                            sb.Append(c);
                    s = sb.ToString();
                }
            }
            inNoFont += s.Length;
        }
        catch (Exception e)
        {
            Err(e);
        }
        finally
        {
            busy = false;
        }
        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        flushMsSum += ms;
        if (ms > flushMsMax)
            flushMsMax = ms;
    }

    // ---- every frame (CrowdCull.LateUpdate): a spread batch of queued letters every GAP frames, its size adapted to what the last one cost
    internal static void Pump()
    {
        if (!started)
            return;
        long now = Stopwatch.GetTimestamp();
        double dt = lastTs == 0 ? ema : (now - lastTs) * 1000.0 / Stopwatch.Frequency;
        lastTs = now;
        if (now >= nextLog)
        {
            if (nextLog != 0 && nowBatches + spreadBatches > 0)
                Log?.LogInfo("glyph warm: " + Report());
            nextLog = now + 60 * Stopwatch.Frequency;
        }
        if (Paused)
        {
            while (holdOrder.Count > 0)
                Release(holdOrder[0], true);        // switched off: held labels back at once
            return;
        }
        try
        {
            // held labels: ready (letters in), waited long enough, or gone
            for (int i = holdOrder.Count - 1; i >= 0; i--)
            {
                var cp = holdOrder[i];
                var h = holds[cp];
                if (Ready(h))
                    Release(cp, true);
                else if ((now - h.since) > HOLD_MAX_S * Stopwatch.Frequency || !Alive(h.comp?.Obj))
                {
                    timedOut++;
                    Release(cp, true);
                }
            }
            if (Prewarm(now))
                return;
            if (watch > 0)
            {
                watchMax = Math.Max(watchMax, dt);
                if (--watch == 0)
                {
                    double cost = watchMax - ema;
                    if (cost > costMax)
                        costMax = cost;
                    if (cost > SLOW_MS)
                        batch = Math.Max(BATCH_MIN, batch / 2);
                    else if (cost < CHEAP_MS)
                        batch = Math.Min(BATCH_MAX, batch * 2);
                }
            }
            else if (dt < 200)
                ema += (Math.Min(dt, ema * 3) - ema) * 0.05;  // the usual frame (not taught by the frames a batch may have slowed)
            if (++sinceFlush < GAP || watch > 0)
                return;
            // the oldest held label's letters first
            foreach (var cp in holdOrder)
            {
                foreach (var (ch, letters) in holds[cp].need)
                {
                    sb.Clear();
                    foreach (char c in letters)
                        if (ch.pendingSet.Contains(c) && sb.Length < batch)
                            sb.Append(c);
                    if (sb.Length == 0)
                        continue;
                    string s = sb.ToString();
                    FlushLetters(ch, s);
                    spreadBatches++;
                    spreadLetters += s.Length;
                    sinceFlush = 0;
                    watch = 2;
                    watchMax = 0;
                    return;
                }
            }
            foreach (var ch in chains.Values)
            {
                if (ch.pending.Count == 0)
                    continue;
                int n = Math.Min(batch, ch.pending.Count);
                Flush(ch, n);
                spreadBatches++;
                spreadLetters += n;
                sinceFlush = 0;
                watch = 2;                          // the atlas update shows in this frame's drawing or the next one's
                watchMax = 0;
                break;
            }
        }
        catch (Exception e)
        {
            Err(e);
        }
    }

    static string Dir => Path.Combine(Paths.BepInExRootPath, "openorbit");

    static void SaveFontName(string n)
    {
        try
        {
            if (!string.IsNullOrEmpty(n) && n != savedFontName)
                File.WriteAllText(Path.Combine(Dir, "glyph_warm_font.txt"), n);
        }
        catch (Exception)
        {
        }
    }

    static string ReadLetters()
    {
        try
        {
            string f = Path.Combine(Dir, "name_letters.json");
            if (!File.Exists(f))
                return "";
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f));
            return doc.RootElement.TryGetProperty("letters", out var l) ? l.GetString() ?? "" : "";
        }
        catch (Exception e)
        {
            Err(e);
            return "";
        }
    }

    // one pre-warm step a frame when due; true when it added letters this frame (no spread batch then)
    static bool Prewarm(long now)
    {
        if (warmLetters == null)
        {
            warmLetters = ReadLetters();
            try
            {
                string ff = Path.Combine(Dir, "glyph_warm_font.txt");
                savedFontName = File.Exists(ff) ? File.ReadAllText(ff).Trim() : null;
            }
            catch (Exception)
            {
                savedFontName = null;
            }
        }
        while (warmTargets.Count > 0 && (!Alive(warmTargets[0]) || warmPos >= warmLetters.Length))
        {
            if (Alive(warmTargets[0]) && warmLetters.Length > 0)
                warmFonts++;
            warmTargets.RemoveAt(0);
            warmPos = 0;
        }
        bool launch = MapLooks.CurrentMap <= 0;
        if (warmTargets.Count == 0)
        {
            if (!warmDoneSaid && warmLetters.Length > 0 && warmSteps > 0)
            {
                warmDoneSaid = true;
                Log?.LogInfo(FormattableString.Invariant($"glyph warm: pre-warm done: {warmLetters.Length} letters of the bots' names into {warmFonts} font(s), {warmAdded} added in {warmSteps} steps ({warmLaunchSteps} on the launch screen, {warmLoginSteps} after the login, {warmIdleSteps} in quiet moments; {warmMs:0} ms on the main thread), {warmKnown} were in already"));
            }
            if (!launch || nameFont is not null || string.IsNullOrEmpty(savedFontName) || warmLetters.Length == 0 || warmFindTries >= 30 || now < warmFindAt)
                return false;
            warmFindAt = now + 2 * Stopwatch.Frequency;     // the name font by its remembered name, every 2 s on the launch screen: every object of that name
            warmFindTries++;
            foreach (var o in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<TMP_FontAsset>()))
            {
                var fa = o.TryCast<TMP_FontAsset>();
                if (fa != null && fa.name == savedFontName && warmDone.Add(fa.Pointer))
                    warmTargets.Add(fa);
            }
            if (warmTargets.Count == 0)
                return false;
        }
        var font = warmTargets[0];
        int step;
        int phase;
        if (launch)
        {
            step = WARM_LAUNCH;
            phase = 0;
        }
        else if (warmLoginAt != 0 && (now - warmLoginAt) < WARM_LOGIN_S * Stopwatch.Frequency)
        {
            step = WARM_LOGIN;
            phase = 1;
        }
        else
        {
            phase = 2;
            if (holdOrder.Count > 0 || (now - lastName) < WARM_QUIET_S * Stopwatch.Frequency || ++warmIdle < WARM_IDLE_GAP)
                return false;
            warmIdle = 0;
            step = WARM_IDLE;
        }
        long t0 = Stopwatch.GetTimestamp();
        var ch = ChainOf(font);
        var sbw = new StringBuilder();
        int scanned = 0;
        while (warmPos < warmLetters.Length && sbw.Length < step && scanned < WARM_SCAN)
        {
            char c = warmLetters[warmPos++];
            scanned++;
            if (char.IsSurrogate(c) || c < 0x21)
                continue;
            if (ch.pendingSet.Contains(c) || One(ch, font, c))
                sbw.Append(c);                      // One queued it (not in the chain yet)
            else
                warmKnown++;
        }
        if (sbw.Length > 0)
        {
            inWarm = true;
            try
            {
                FlushLetters(ch, sbw.ToString());
            }
            finally
            {
                inWarm = false;
            }
            warmAdded += sbw.Length;
            warmSteps++;
            if (phase == 0)
                warmLaunchSteps++;
            else if (phase == 1)
                warmLoginSteps++;
            else
                warmIdleSteps++;
        }
        warmMs += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        return sbw.Length > 0;
    }

    internal static string Report()
    {
        if (!started)
            return "not applied";
        int q = 0;
        foreach (var ch in chains.Values)
            q += ch.pending.Count;
        long batches = spreadBatches + nowBatches;
        return FormattableString.Invariant($"{(Paused ? "PAUSED" : "on")}, {chains.Count} font chains, {q} letters queued now; since start {parses} texts parsed ")
            + FormattableString.Invariant($"(looked at in {parseTicks * 1000.0 / Stopwatch.Frequency:0} ms in all), {namesSeen} names, {lettersQueued} new letters: ")
            + FormattableString.Invariant($"{nowBatches} batches as a text was parsed ({nowLetters} letters), {singles} letters TMP still added alone, {spreadBatches} spread ahead ({spreadLetters} letters, batch now {batch}, ")
            + FormattableString.Invariant($"worst cost {costMax:0} ms over a {ema:0.0} ms frame), {inNoFont} in no font; ")
            + FormattableString.Invariant($"pre-warm at {warmPos}/{(warmLetters ?? "").Length} letters ({warmAdded} added in {warmSteps} steps, {warmMs:0} ms), {warmFonts} fonts done, {warmTargets.Count} to do, name font '{(nameFont is null ? "-" : nameFont.name)}'; ")
            + FormattableString.Invariant($"labels held until their letters were in {held} ({holds.Count} now, {timedOut} let go after {HOLD_MAX_S:0} s, longest {heldMsMax:0} ms); ")
            + FormattableString.Invariant($"main thread {(batches > 0 ? flushMsSum / batches : 0):0.00} ms a batch (max {flushMsMax:0.0}), {errors} errors");
    }
}
