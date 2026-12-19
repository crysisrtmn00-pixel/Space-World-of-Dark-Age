// The pilot dossier's PROFILE page with labels that fit in every language (2026-12-19; the 18 December round's in-game check 4.10 and the
// user's screenshot of 2026-12-17: in Russian "Название" broke into "Названи" / "е" under the avatar, "Статистика клана" wrapped onto the
// "Клан:" row, "Место жит-ва:", "Время в игре:" and "Инфо об игроке" took two lines). Read from client 1.1.120 (tools/uatree UIPilotSheet,
// the labels' widths measured with the client's own fonts in its languages):
//  - Every label is a TMP text of 12 pt, left aligned, word wrap on, in a box made for English: the name title 55 wide (the name's box
//    under it 171), the player stats titles 66 (rows of a HorizontalLayoutGroup, padding 21, the value 104 wide after the title), the
//    section titles 85 ("Clan stats", "Player info"; the client's "Player stats" title has a key of another table and stays empty), the
//    clan titles 37 / 66 in rows 15 high with the values from x 3.5, the player info titles 64 with the values from x 64 to the scroll
//    view's edge, the no-clan sentence 138 (its height follows its lines around a fixed centre, just under "Clan stats"). The section
//    titles and the name title are drawn with the language's Verdana, the rest with Arial Unicode.
//  - Texts of the other languages are up to 1.6 times wider: "Informação do jogador" 139, "Üyelik başlangıcı:" 94, "Zainteresowania:" 91,
//    "Ты не состоишь ни в одном клане!" 193; the English "Player activity:" (77) wraps too. A wrapped clan title (es / fr / pt
//    "Clasificación:") ran over the row above it.
// Here each label gets the width its text needs (never less than the client's box) inside its column: the titles of a group share one
// title column and the values after it move right, their right edges kept (the clan name and the player info values get narrower; the
// flag of the country row moves with them and, while it is shown, the country starts after it). A text wider than its column gets
// smaller, down to 85 % of its size, on one line, else it wraps as before (the no-clan sentence then grows downward, not into its title).
// Worked out from the window's own geometry, read once per window, after the client's ShowWindow, SwitchPage("Profile") and InitPlayerInfo
// (the profile data's arrival: EventInternalPilotBioUserProfile.Run calls the Init*Info methods itself, InitProfileInfo is inlined there
// and never called) and in the next 1.5 s, because the labels get their texts (LocalizedText) and fonts (DarkOrbitFontStyle) in Start.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public class DossierLayout : MonoBehaviour
{
    public DossierLayout(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const float PASS_SEC = 1.5f;                         // passes after the client's calls: texts and fonts come in the labels' Start
    const float EDGE = 4f;                               // kept free at a column's right edge
    const float GAP = 8f;                                // between the widest title of a group and its values
    const float SLACK = 2f;                              // over TMP's preferred width: no wrap from rounding
    const float MIN_SCALE = 0.85f;                       // the smallest size for a text wider than its column (else it wraps as before)
    const float CLAN_MAX = 100f, INFO_MAX = 150f;        // the widest title columns of the clan rows and of the player info rows

    // a box as the client made it (read once per window) and the font size / wrapping as the client has them
    sealed class Orig
    {
        internal Vector2 pos, size, pivot;
        internal float font = -1f, setFont = -1f;        // the client's size; the size set here (-1: none)
        internal bool wrap = true;
    }

    // the page's labels, taken once per window
    sealed class Page
    {
        internal RectTransform panel;
        internal TMP_Text nameTitle, name, playStats, clanStats, noClan, playerInfo;
        internal TMP_Text[] statsTitles, statsValues, clanTitles, clanValues, infoTitles, infoValues;
        internal Image flag;
    }

    static readonly Dictionary<IntPtr, Orig> orig = new();
    static UIPilotSheet sheet;
    static Page page;
    static IntPtr panelSeen;
    static float until = -1f;
    static int warned, logged;
    static string last = "";

    internal static void Apply(Harmony h)
    {
        var show = AccessTools.Method(typeof(UIPilotSheetSystem), nameof(UIPilotSheetSystem.ShowWindow));
        var init = AccessTools.Method(typeof(UIPilotSheetSystem), nameof(UIPilotSheetSystem.InitPlayerInfo));
        var swap = AccessTools.Method(typeof(UIPilotSheetSystem), nameof(UIPilotSheetSystem.SwitchPage));
        Plugin.Find(show, init, swap);
        h.Patch(show, postfix: new HarmonyMethod(typeof(DossierLayout), nameof(Shown)));
        h.Patch(init, postfix: new HarmonyMethod(typeof(DossierLayout), nameof(Shown)));
        h.Patch(swap, postfix: new HarmonyMethod(typeof(DossierLayout), nameof(Switched)));
    }

    static void Shown(UIPilotSheet __0) => Arm(__0);

    static void Switched(UIPilotSheet __0, string __1)
    {
        if (__1 == "Profile")
            Arm(__0);
    }

    static void Arm(UIPilotSheet s)
    {
        if (s == null)
            return;
        sheet = s;
        page = null;                                     // the labels taken again on every show (a window made anew)
        until = Time.unscaledTime + PASS_SEC;
        Pass();
    }

    // LiveCheck: the page laid out again now (after it put other texts into the labels)
    internal static void Relayout()
    {
        until = Time.unscaledTime + PASS_SEC;
        Pass();
    }

    void LateUpdate()
    {
        if (sheet != null && Time.unscaledTime <= until)
            Pass();
    }

    static void Warn(string what, Exception e)
    {
        if (warned++ < 4)
            Log?.LogWarning($"pilot dossier labels ({what}): {e.Message.Split('\n')[0]}");
    }

    static bool On(TMP_Text t) => t != null && t.gameObject.activeInHierarchy;

    // the page of the open dossier, or null when it is not shown (another tab, closed)
    static Page Current()
    {
        var s = sheet;
        if (s == null)
            return null;
        if (s.IsDisposed)
        {
            sheet = null;
            return null;
        }
        var v = s.View;
        var img = v != null ? v.ProfilePanelImage : null;
        var panel = img != null ? img.rectTransform : null;
        if (panel == null || !panel.gameObject.activeInHierarchy)
            return null;
        if (page == null || panel.Pointer != panelSeen)
        {
            if (panel.Pointer != panelSeen)
                orig.Clear();                            // another window: its own geometry
            panelSeen = panel.Pointer;
            page = new Page
            {
                panel = panel,
                nameTitle = v.NameTitleTextMeshProUGUI,
                name = v.NameTextMeshProUGUI,
                playStats = v.PlayStatsTitleTextMeshProUGUI,
                clanStats = v.ClanStatsTitleTextMeshProUGUI,
                noClan = v.NoClanHintTextMeshProUGUI,
                playerInfo = v.PlayerInfoTitleTextMeshProUGUI,
                statsTitles = new TMP_Text[] { v.ProfilePlayStatsTitleTextMeshProUGUI, v.ProfilePlayActivityTitleTextMeshProUGUI,
                                               v.ProfileRankTitleTextMeshProUGUI, v.ProfileRankingTitleTextMeshProUGUI },
                statsValues = new TMP_Text[] { v.ProfilePlayStatsContentTextMeshProUGUI, v.ProfilePlayActivityContentTextMeshProUGUI,
                                               v.ProfileRankContentTextMeshProUGUI, v.ProfileRankingContentTextMeshProUGUI },
                clanTitles = new TMP_Text[] { v.ClanNameTitleTextMeshProUGUI, v.ClanMembersTitleTextMeshProUGUI, v.ClanRankingTitleTextMeshProUGUI },
                clanValues = new TMP_Text[] { v.ClanNameTextMeshProUGUI, v.ClanMembersTextMeshProUGUI, v.ClanRankingTextMeshProUGUI },
                infoTitles = new TMP_Text[] { v.CountryTitleTextMeshProUGUI, v.CityTitleTextMeshProUGUI, v.AgeTitleTextMeshProUGUI,
                                              v.GenderTitleTextMeshProUGUI, v.InterestsTitleTextMeshProUGUI, v.ContactTitleTextMeshProUGUI },
                infoValues = new TMP_Text[] { v.CountryDescTextMeshProUGUI, v.CityDescTextMeshProUGUI, v.AgeDescTextMeshProUGUI,
                                              v.GenderDescTextMeshProUGUI, v.InterestsDescTextMeshProUGUI, v.ContactDescTextMeshProUGUI },
                flag = v.FlagImageImage,
            };
        }
        return page;
    }

    static void Pass()
    {
        Page p;
        try
        {
            p = Current();
        }
        catch (Exception e)
        {
            Warn("window", e);
            return;
        }
        if (p == null)
            return;
        var said = new List<string>();
        Part("name", said, () => NameTitle(p));
        Part("stats", said, () => Stats(p));
        Part("titles", said, () => Title("clan stats", p.clanStats) + Title(" player stats", p.playStats) + Title(" player info", p.playerInfo));
        Part("no clan", said, () => NoClan(p));
        Part("clan", said, () => Clan(p));
        Part("info", said, () => Info(p));
        string line = string.Join(", ", said);
        if (line != last && logged < 12)
        {
            last = line;
            logged++;
            Log?.LogInfo($"pilot dossier labels ({Lang.Code()}): {line}");
        }
    }

    static void Part(string what, List<string> said, Func<string> f)
    {
        try
        {
            string s = f();
            if (!string.IsNullOrEmpty(s))
                said.Add(s.Trim());
        }
        catch (Exception e)
        {
            Warn(what, e);
        }
    }

    // ------------------------------------------------------------------ geometry (labels with one anchor point, in their parent's rect)
    static Orig O(RectTransform rt)
    {
        if (!orig.TryGetValue(rt.Pointer, out var o))
            orig[rt.Pointer] = o = new Orig { pos = rt.anchoredPosition, size = rt.sizeDelta, pivot = rt.pivot };
        return o;
    }

    static bool OneAnchor(RectTransform rt) => rt != null && Mathf.Abs(rt.anchorMin.x - rt.anchorMax.x) < 0.0001f;

    static RectTransform Parent(RectTransform rt) => rt.parent != null ? rt.parent.TryCast<RectTransform>() : null;

    static float Ref(RectTransform rt)
    {
        var p = Parent(rt);
        if (p == null)
            return 0f;
        var r = p.rect;
        return r.xMin + rt.anchorMin.x * r.width;
    }

    static float Left(RectTransform rt, Orig o) => Ref(rt) + o.pos.x - o.size.x * o.pivot.x;

    static float ParentRight(RectTransform rt)
    {
        var p = Parent(rt);
        return p != null ? p.rect.xMax : 0f;
    }

    // the box from x `left`, `w` wide (its y and height stay)
    static void Box(RectTransform rt, float left, float w)
    {
        float x = left + w * rt.pivot.x - Ref(rt);
        var p = rt.anchoredPosition;
        if (Mathf.Abs(p.x - x) > 0.01f)
            rt.anchoredPosition = new Vector2(x, p.y);
        Width(rt, w);
    }

    static void Width(RectTransform rt, float w)
    {
        var s = rt.sizeDelta;
        if (Mathf.Abs(s.x - w) > 0.01f)
            rt.sizeDelta = new Vector2(w, s.y);
    }

    // ------------------------------------------------------------------ texts
    // the label's size and wrapping as the client has them (not the ones set here)
    static void Track(TMP_Text t, Orig o)
    {
        float f = t.fontSize;
        if (o.font < 0f)
        {
            o.font = f;
            o.wrap = t.enableWordWrapping;
        }
        else if (Mathf.Abs(f - (o.setFont >= 0f ? o.setFont : o.font)) > 0.01f)
        {
            o.font = f;                                  // the client set another size (its font style): that is the label's own now
            o.setFont = -1f;
        }
    }

    // the width the text needs on one line at the client's size
    static float Need(TMP_Text t, Orig o)
    {
        if (string.IsNullOrEmpty(t.text))
            return 0f;
        float cur = t.fontSize, w = t.preferredWidth;
        return (cur > 0.01f && o.font > 0.01f ? w * o.font / cur : w) + SLACK;
    }

    static void Size(TMP_Text t, Orig o, float size, bool wrap)
    {
        if (Mathf.Abs(t.fontSize - size) > 0.01f)
            t.fontSize = size;
        o.setFont = Mathf.Abs(size - o.font) > 0.01f ? size : -1f;
        if (t.enableWordWrapping != wrap)
            t.enableWordWrapping = wrap;
    }

    // a label from x `left`: as wide as its text, never narrower than the client's box, at most `max` ("exact": just `max`); a text wider
    // than that is smaller on one line, down to MIN_SCALE, else wraps as the client's did; "move": its left edge placed (else the
    // label's layout group places it and only its width is set). Returns "<client's width>><width>" (and "@<size>" / " wraps").
    static string Fit(TMP_Text t, float left, float max, bool move, bool exact = false)
    {
        var rt = t.rectTransform;
        var o = O(rt);
        Track(t, o);
        float need = Need(t, o), size = o.font, w;
        bool wrap = o.wrap;
        if (exact)
            w = max;
        else
            w = need <= max ? Math.Max(o.size.x, need) : Math.Max(o.size.x, max);
        string note = "";
        if (need > w + 0.01f && o.font > 0.01f)
        {
            float s = Mathf.Floor(o.font * w / need * 10f) / 10f;
            if (s >= o.font * MIN_SCALE)
            {
                size = s;
                wrap = false;
                note = "@" + s.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            }
            else
                note = " wraps";
        }
        if (move)
            Box(rt, left, w);
        else
            Width(rt, w);
        Size(t, o, size, wrap);
        return Math.Abs(w - o.size.x) < 0.05f ? $"{w:0}{note}" : $"{o.size.x:0}>{w:0}{note}";
    }

    // ------------------------------------------------------------------ the parts of the page
    // the name title: up to the name's own box under it
    static string NameTitle(Page p)
    {
        var t = p.nameTitle;
        if (!On(t) || p.name == null || !OneAnchor(t.rectTransform) || !OneAnchor(p.name.rectTransform))
            return null;
        var rt = t.rectTransform;
        float left = Left(rt, O(rt));
        var nr = p.name.rectTransform;
        var on = O(nr);
        return "name " + Fit(t, left, Left(nr, on) + on.size.x - left, true);
    }

    // the player stats rows (the client's layout group places title and value): one title column for the four rows, the values after it
    // as wide as what is left (at least their widest text)
    static string Stats(Page p)
    {
        float needT = 0f, needV = 0f, w0 = 0f, v0 = 0f, inner = float.MaxValue;
        int n = 0;
        for (int i = 0; i < p.statsTitles.Length; i++)
        {
            var t = p.statsTitles[i];
            var c = p.statsValues[i];
            if (!On(t) || c == null)
                continue;
            var row = Parent(t.rectTransform);
            var hl = row != null ? row.GetComponent<HorizontalLayoutGroup>() : null;
            if (hl == null)
                continue;
            var ot = O(t.rectTransform);
            var oc = O(c.rectTransform);
            Track(t, ot);
            Track(c, oc);
            needT = Math.Max(needT, Need(t, ot));
            needV = Math.Max(needV, Need(c, oc) + SLACK);
            w0 = Math.Max(w0, ot.size.x);
            v0 = Math.Max(v0, oc.size.x);
            var pad = hl.padding;
            inner = Math.Min(inner, row.rect.width - (pad != null ? pad.left + pad.right : 0) - hl.spacing);
            n++;
        }
        if (n == 0)
            return null;
        float w = Math.Max(w0, needT), cw = Math.Min(v0, inner - w);
        if (cw < needV)
        {
            cw = Math.Min(v0, needV);
            w = Math.Max(w0, inner - cw);
        }
        string notes = "";
        for (int i = 0; i < p.statsTitles.Length; i++)
        {
            var t = p.statsTitles[i];
            var c = p.statsValues[i];
            if (!On(t) || c == null || Parent(t.rectTransform)?.GetComponent<HorizontalLayoutGroup>() == null)
                continue;
            string r = Fit(t, 0f, w, false, true);
            int at = r.IndexOfAny(new[] { '@', ' ' });
            if (at >= 0)
                notes += r.Substring(at);
            Width(c.rectTransform, cw);
        }
        return $"stats {w0:0}>{w:0} values {v0:0}>{cw:0}{notes}";
    }

    // a section title: to the right as far as its text needs, up to its column's edge
    static string Title(string name, TMP_Text t)
    {
        if (!On(t) || string.IsNullOrEmpty(t.text) || !OneAnchor(t.rectTransform))
            return "";
        var rt = t.rectTransform;
        float left = Left(rt, O(rt));
        return name + " " + Fit(t, left, ParentRight(rt) - EDGE - left, true);
    }

    // the no-clan sentence (pilots without a clan): as the section titles; when it still wraps its first line stays where its one line
    // was and the rest goes below (the client keeps its centre, so two lines reached into "Clan stats" above it)
    static string NoClan(Page p)
    {
        var t = p.noClan;
        if (!On(t) || !OneAnchor(t.rectTransform))
            return null;
        var rt = t.rectTransform;
        var o = O(rt);
        float left = Left(rt, o);
        string r = Fit(t, left, ParentRight(rt) - EDGE - left, true);
        bool wraps = r.EndsWith(" wraps");
        var pivot = wraps ? new Vector2(o.pivot.x, 1f) : o.pivot;
        float y = o.pos.y;
        if (wraps)
            y += t.GetPreferredValues("Ag").y * (1f - o.pivot.y);
        if ((rt.pivot - pivot).sqrMagnitude > 0.000001f)
            rt.pivot = pivot;
        var pos = rt.anchoredPosition;
        if (Mathf.Abs(pos.y - y) > 0.01f)
            rt.anchoredPosition = new Vector2(pos.x, y);
        return "no clan " + r;
    }

    // the clan rows: each title as wide as its text (at most CLAN_MAX), the three values from GAP after the widest; the clan name keeps
    // its right edge
    static string Clan(Page p)
    {
        float need = 0f, tLeft = float.MaxValue, vLeft = float.MaxValue;
        int n = 0;
        for (int i = 0; i < p.clanTitles.Length; i++)
        {
            var t = p.clanTitles[i];
            var c = p.clanValues[i];
            if (!On(t) || c == null || !OneAnchor(t.rectTransform) || !OneAnchor(c.rectTransform))
                continue;
            var ot = O(t.rectTransform);
            Track(t, ot);
            need = Math.Max(need, Need(t, ot));
            tLeft = Math.Min(tLeft, Left(t.rectTransform, ot));
            vLeft = Math.Min(vLeft, Left(c.rectTransform, O(c.rectTransform)));
            n++;
        }
        if (n == 0)
            return null;
        float w = Math.Min(need, CLAN_MAX), shift = Math.Max(0f, tLeft + w + GAP - vLeft);
        string notes = "";
        for (int i = 0; i < p.clanTitles.Length; i++)
        {
            var t = p.clanTitles[i];
            var c = p.clanValues[i];
            if (!On(t) || c == null || !OneAnchor(t.rectTransform) || !OneAnchor(c.rectTransform))
                continue;
            var trt = t.rectTransform;
            var ot = O(trt);
            string r = Fit(t, Left(trt, ot), Math.Max(ot.size.x, w), true);
            int at = r.IndexOfAny(new[] { '@', ' ' });
            if (at >= 0)
                notes += r.Substring(at);
            var crt = c.rectTransform;
            var oc = O(crt);
            bool keepRight = c.Pointer == p.clanValues[0]?.Pointer;
            Box(crt, Left(crt, oc) + shift, keepRight ? Math.Max(10f, oc.size.x - shift) : oc.size.x);
        }
        return $"clan titles {w:0} values +{shift:0.#}{notes}";
    }

    // the player info rows: one title column (at most INFO_MAX), the six values from GAP after the widest title with their right edges
    // kept; the flag moves with them and, while it is shown, the country starts after it
    static string Info(Page p)
    {
        float need = 0f, w0 = 0f, tLeft = float.MinValue, vLeft = float.MinValue;
        int n = 0;
        for (int i = 0; i < p.infoTitles.Length; i++)
        {
            var t = p.infoTitles[i];
            var c = p.infoValues[i];
            if (!On(t) || c == null || !OneAnchor(t.rectTransform) || !OneAnchor(c.rectTransform))
                continue;
            var ot = O(t.rectTransform);
            Track(t, ot);
            need = Math.Max(need, Need(t, ot));
            w0 = Math.Max(w0, ot.size.x);
            tLeft = Math.Max(tLeft, Left(t.rectTransform, ot));
            vLeft = Math.Max(vLeft, Left(c.rectTransform, O(c.rectTransform)));
            n++;
        }
        if (n == 0)
            return null;
        float cap = Math.Min(need, INFO_MAX), w = Math.Max(w0, cap), shift = Math.Max(0f, tLeft + cap + GAP - vLeft);
        string notes = "";
        for (int i = 0; i < p.infoTitles.Length; i++)
        {
            var t = p.infoTitles[i];
            var c = p.infoValues[i];
            if (!On(t) || c == null || !OneAnchor(t.rectTransform) || !OneAnchor(c.rectTransform))
                continue;
            var trt = t.rectTransform;
            string r = Fit(t, Left(trt, O(trt)), w, true, true);
            int at = r.IndexOfAny(new[] { '@', ' ' });
            if (at >= 0)
                notes += r.Substring(at);
            var crt = c.rectTransform;
            var oc = O(crt);
            float l = Left(crt, oc), right = l + oc.size.x, from = l + shift;
            if (i == 0 && p.flag != null && OneAnchor(p.flag.rectTransform))
            {
                var frt = p.flag.rectTransform;
                var of = O(frt);
                float fl = Left(frt, of) + shift;
                Box(frt, fl, of.size.x);
                // the space after a shown flag is PilotProfile.ShowFlag's text margin (flag and text move by the same shift, so it stays right)
            }
            Box(crt, from, Math.Max(10f, right - from));
        }
        return $"info titles {w0:0}>{w:0} values +{shift:0.#}{notes}";
    }

    // ------------------------------------------------------------------ LiveCheck: the page as drawn
    // every label (text, size, box, the width its text needs, lines) and the texts that overlap on the screen (rendered bounds inside the
    // masks above them; a text a mask hides is left out)
    internal static string Report()
    {
        Page p;
        try
        {
            p = Current();
        }
        catch (Exception e)
        {
            return "no page: " + e.Message.Split('\n')[0];
        }
        if (p == null)
            return "no profile page shown";
        var all = new List<(string, TMP_Text)>
        {
            ("name title", p.nameTitle), ("name", p.name), ("player stats", p.playStats), ("clan stats", p.clanStats), ("no clan", p.noClan),
            ("player info", p.playerInfo),
        };
        string[] st = { "since", "activity", "rank", "ranking" }, cl = { "clan", "members", "clan ranking" },
                 inf = { "country", "city", "age", "gender", "interests", "contact" };
        for (int i = 0; i < st.Length; i++)
        {
            all.Add((st[i], p.statsTitles[i]));
            all.Add((st[i] + " value", p.statsValues[i]));
        }
        for (int i = 0; i < cl.Length; i++)
        {
            all.Add((cl[i] + " title", p.clanTitles[i]));
            all.Add((cl[i] + " value", p.clanValues[i]));
        }
        for (int i = 0; i < inf.Length; i++)
        {
            all.Add((inf[i], p.infoTitles[i]));
            all.Add((inf[i] + " value", p.infoValues[i]));
        }
        var rows = new List<string>();
        var seen = new List<(string name, Rect r)>();
        int wrapped = 0;
        float unit = 1f;
        foreach (var (name, t) in all)
        {
            try
            {
                if (!On(t) || string.IsNullOrEmpty(t.text))
                    continue;
                t.ForceMeshUpdate(false, false);
                int lines = t.textInfo != null ? t.textInfo.lineCount : -1;
                var rt = t.rectTransform;
                unit = Math.Max(0.000001f, rt.lossyScale.x);
                string tx = t.text.Replace("\n", " ");
                if (tx.Length > 40)
                    tx = tx.Substring(0, 40) + "…";
                rows.Add($"{name} '{tx}' {t.fontSize:0.#}pt box {rt.rect.width:0.#} text {t.preferredWidth:0.#} lines {lines}");
                if (lines > 1)
                    wrapped++;
                var b = t.textBounds;
                Vector3 a = rt.TransformPoint(b.min), z = rt.TransformPoint(b.max);
                var r = Rect.MinMaxRect(Math.Min(a.x, z.x), Math.Min(a.y, z.y), Math.Max(a.x, z.x), Math.Max(a.y, z.y));
                if (Clip(rt, ref r))
                    seen.Add((name, r));
            }
            catch (Exception e)
            {
                rows.Add($"{name}: {e.Message.Split('\n')[0]}");
            }
        }
        var hits = new List<string>();
        float eps = 0.5f * unit;                         // half a canvas unit
        for (int i = 0; i < seen.Count; i++)
            for (int j = i + 1; j < seen.Count; j++)
            {
                Rect a = seen[i].r, b = seen[j].r;
                float ox = Math.Min(a.xMax, b.xMax) - Math.Max(a.xMin, b.xMin), oy = Math.Min(a.yMax, b.yMax) - Math.Max(a.yMin, b.yMin);
                if (ox > eps && oy > eps)
                    hits.Add($"{seen[i].name} / {seen[j].name} ({ox / unit:0.#} x {oy / unit:0.#})");
            }
        return $"{rows.Count} labels, {wrapped} on more than one line, overlaps {hits.Count}" + (hits.Count > 0 ? " [" + string.Join("; ", hits) + "]" : "") +
               "; last layout: " + last + "; " + string.Join(" | ", rows);
    }

    // the rect cut by the masks above the label (Mask, RectMask2D); false when nothing of it is visible
    static bool Clip(RectTransform rt, ref Rect r)
    {
        for (var q = Parent(rt); q != null; q = Parent(q))
        {
            var m = q.GetComponent<Mask>();
            bool masks = m != null && m.enabled;
            if (!masks)
            {
                var m2 = q.GetComponent<RectMask2D>();
                masks = m2 != null && m2.enabled;
            }
            if (!masks)
                continue;
            var qr = q.rect;
            Vector3 a = q.TransformPoint(new Vector3(qr.xMin, qr.yMin, 0f)), z = q.TransformPoint(new Vector3(qr.xMax, qr.yMax, 0f));
            float x0 = Math.Max(r.xMin, Math.Min(a.x, z.x)), x1 = Math.Min(r.xMax, Math.Max(a.x, z.x));
            float y0 = Math.Max(r.yMin, Math.Min(a.y, z.y)), y1 = Math.Min(r.yMax, Math.Max(a.y, z.y));
            if (x1 <= x0 || y1 <= y0)
                return false;
            r = Rect.MinMaxRect(x0, y0, x1, y1);
        }
        return true;
    }

    // LiveCheck: the page's labels by name, to put other texts into them
    internal static Dictionary<string, TMP_Text> Labels()
    {
        var d = new Dictionary<string, TMP_Text>();
        Page p;
        try
        {
            p = Current();
        }
        catch (Exception)
        {
            return d;
        }
        if (p == null)
            return d;
        d["name"] = p.nameTitle;
        d["since"] = p.statsTitles[0];
        d["activity"] = p.statsTitles[1];
        d["rank"] = p.statsTitles[2];
        d["ranking"] = p.statsTitles[3];
        d["clanstats"] = p.clanStats;
        d["noclan"] = p.noClan;
        d["clan"] = p.clanTitles[0];
        d["members"] = p.clanTitles[1];
        d["clanranking"] = p.clanTitles[2];
        d["info"] = p.playerInfo;
        d["country"] = p.infoTitles[0];
        d["city"] = p.infoTitles[1];
        d["age"] = p.infoTitles[2];
        d["gender"] = p.infoTitles[3];
        d["interests"] = p.infoTitles[4];
        d["contact"] = p.infoTitles[5];
        return d;
    }
}
