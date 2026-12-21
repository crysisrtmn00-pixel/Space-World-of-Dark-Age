// Everything in the client's Galaxy Gates window fits and reads cleanly (user request 2026-12-19, "Исправь чтоб все влезало и было
// читабельным все", with a photo of Alpha's "Бонусные награды" box). The window is the prefab UIGalaxyGates (ui_assets_all.bundle, read
// with tools/uatree; numbers below are the prefab's, in the parent's units). What overflowed, and the rule used for each:
//   * the bonus rewards box '_bonusReward' (329 x 175, children anchored at its centre): the description '_bonusLabel1' (181 x 85 at 13)
//     is 6-7 lines in Russian and ran out of its rect over the timer '_bonusLabel3' ("Осталось времени: 6:39:06" lay over «Hammerclaw»);
//     the reward's name '_bonusLabel4' (109 x 17 above the picture) wrapped to three lines over the picture '_bonusIcon' (100 x 100), and
//     the client writes it as count + name with no space ("1Дизайн P.E.T. ..."). Now: the description fills the space from under the title
//     to over the timer, top-aligned, auto-sized 13 -> 9; the timer one line under it, 13 -> 9; the picture a bit smaller and lower
//     (84 x 84), the name over it in up to four lines, 13 -> 9, a «name» not broken at its hyphen; "1Дизайн" -> "1 Дизайн",
//     "Осталось времени:6:24:26" -> "Осталось времени: 6:24:26".
//   * the gate list (_groupGate): every 'lblText' had a ContentSizeFitter (as wide as its text) and 15 pt, so long names ran past the
//     button ("ТЕЛЕПОРТ «ЛЯМБДА»") and under the gift chest '_reward' (41 x 46, "ТЕЛЕПОРТ «АЛЬФ"). Now: the fitter off, each label as wide
//     as its button leaves (before the chest where there is one), the chest 62 % at the button's right end, and one font size for the
//     whole list - the largest at which every name fits (never under 10; a name that still does not fit ends in "…").
//   * the bottom bar: "Купить жизни" and "Подготовиться к телепортации" (118 x 52, texts 98 x 29 / 114 x 30 at 11) and the plugin's
//     "Закрыть немедленно" between them (GateTokens: as wide as the gap, 84, its text no-wrap shrunk to 6 pt): the two client buttons are
//     108 wide (the outer edges stay), so the three are about equal; every button text fills its button, wraps, 12 -> 9.
//   * the multiplier hint 'desText' ("Применить при следующей материализации", 162 x 12.5 at 10, two lines over the x2..x6 row): the
//     space between the multiplier box and the toggle, two lines, 10 -> 8.5.
//   * the title '_title' (fitter, 14): at most the plate between its left end and the i / % / ? buttons, 14 -> 10.
// All of it works by size, not by text, so it holds in all 8 languages. Values are set only when the client has changed them (the
// client may write a label's font size or a button's place again); the gate list is looked at 5 times a second and laid out again
// only when a name, a chest or a size the client set has changed. Called from GateTokens.LateUpdate (after the window's animators),
// before GateTokens places its button between the other two.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DarkOrbit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

internal static class GateFit
{
    internal static BepInEx.Logging.ManualLogSource Log => GateTokens.Log;

    const float MIN = 9f;                        // the smallest size any text of the window is shrunk to
    const float LIST_MIN = 10f, LIST_MAX = 15f;  // the gate list (prefab 15)
    const float CHEST = 0.62f;                   // the gift chest's scale in the list
    const float BUTTON_W = 108f, BUTTON_W0 = 118f;

    static bool warned;
    static string listKey;
    static float nextList, listSize;
    static int countFixed;
    static readonly Dictionary<int, Vector2> kept = new();
    static readonly Regex Count = new(@"^(\d[\d.,]*)(?=[\p{L}«""“])", RegexOptions.Compiled);

    internal static void Apply(UIGalaxyGatesViewComponent v)
    {
        try
        {
            var box = v.BonusRewardTransform;
            var body = box != null ? box.parent : null;
            if (box != null && box.gameObject.activeInHierarchy)
                Bonus(box);
            Buttons(v);
            Mid(v);
            if (body != null)
                Title(body);
            if (Time.unscaledTime >= nextList)
            {
                nextList = Time.unscaledTime + 0.2f;
                List(v);
            }
        }
        catch (Exception e)
        {
            if (!warned)
                Log?.LogWarning("GG fit: " + e);
            warned = true;
        }
    }

    // LiveCheck / log
    internal static string Report() => $"gate list font {listSize:0.#}, counts given a space {countFixed}x, warning {warned}";

    // LiveCheck: every text this file sizes, with its font size and whether it still overflows (TMP's own flag)
    internal static string Detail(UIGalaxyGatesViewComponent v)
    {
        var sb = new StringBuilder(Report());
        void One(string what, TMP_Text t)
        {
            if (t == null || !t.gameObject.activeInHierarchy)
                return;
            var r = t.rectTransform.rect.size;
            sb.Append(" | ").Append(what).Append(' ').Append(t.fontSize.ToString("0.##")).Append("pt ").Append(r.x.ToString("0")).Append('x')
              .Append(r.y.ToString("0")).Append(t.isTextOverflowing ? " OVERFLOW" : "").Append(" '")
              .Append((t.text ?? "").Replace("\n", "/").Length > 40 ? (t.text ?? "").Replace("\n", "/").Substring(0, 40) + "…" : (t.text ?? "").Replace("\n", "/"))
              .Append('\'');
        }
        var box = v.BonusRewardTransform;
        if (box != null)
            foreach (var n in new[] { "_bonusTop", "_bonusLabel1", "_bonusLabel3", "_bonusLabel4", "_bonusLabel2" })
                One(n, T(box, n));
        One("lives", T(R(v.LivesBtnButton), "_buyLivesText"));
        One("jump", T(R(v.JumpBtnButton), "_jumpText"));
        var body = box != null ? box.parent : null;
        var c = body != null ? body.Find("openorbit_gg_complete") : null;
        One("complete", T(c, "_buyLivesText"));
        One("mult hint", T(v.MidImage != null ? v.MidImage.transform : null, "desText"));
        One("title", T(body != null ? body.Find("frame") : null, "_title"));
        var root = v.GroupGateToggleGroup != null ? v.GroupGateToggleGroup.transform : null;
        if (root != null)
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                if (t != null && t.name == "lblText")
                    One(t.transform.parent != null ? t.transform.parent.name : "?", t);
        return sb.ToString();
    }

    // ------------------------------------------------------------ helpers
    static TMP_Text T(Transform root, string name)
    {
        var t = root != null ? root.Find(name) : null;
        return t != null ? t.GetComponent<TMP_Text>() : null;
    }

    static RectTransform R(Component c) => c != null ? c.transform.TryCast<RectTransform>() : null;

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        if (rt == null)
            return;
        if ((rt.anchoredPosition - pos).sqrMagnitude > 1e-4f)
            rt.anchoredPosition = pos;
        if ((rt.sizeDelta - size).sqrMagnitude > 1e-4f)
            rt.sizeDelta = size;
    }

    static void Auto(TMP_Text t, float min, float max, bool wrap)
    {
        if (t == null)
            return;
        if (!t.enableAutoSizing)
            t.enableAutoSizing = true;
        if (Math.Abs(t.fontSizeMin - min) > 0.01f)
            t.fontSizeMin = min;
        if (Math.Abs(t.fontSizeMax - max) > 0.01f)
            t.fontSizeMax = max;
        if (t.enableWordWrapping != wrap)
            t.enableWordWrapping = wrap;
        if (t.overflowMode != TextOverflowModes.Ellipsis)
            t.overflowMode = TextOverflowModes.Ellipsis;
    }

    static void Align(TMP_Text t, TextAlignmentOptions a)
    {
        if (t != null && t.alignment != a)
            t.alignment = a;
    }

    static void NoFitter(TMP_Text t)
    {
        var f = t != null ? t.GetComponent<ContentSizeFitter>() : null;
        if (f != null && f.enabled)
            f.enabled = false;
    }

    // ------------------------------------------------------------ the bonus rewards box (children anchored at the box's centre)
    static void Bonus(Transform box)
    {
        var top = T(box, "_bonusTop");                                 // "Бонусные награды", 141.55 x 21.33 at (-42.13, 59.56)
        Auto(top, 10f, 16f, false);
        var des = T(box, "_bonusLabel1");                              // the description: from under the title (48) to over the timer (-64)
        Place(R(des), new Vector2(-63.4f, -8.5f), new Vector2(181f, 111f));
        Auto(des, MIN, 13f, true);
        Align(des, TextAlignmentOptions.TopLeft);
        var timer = T(box, "_bonusLabel3");                            // "Осталось времени: 6:39:06", one line at the bottom
        Place(R(timer), new Vector2(-63.4f, -74.5f), new Vector2(181f, 18f));
        Auto(timer, MIN, 13f, false);
        Align(timer, TextAlignmentOptions.Left);
        Colon(timer);
        // the right side: the item frame 130 x 170 at (92.1, 0); the picture lower and smaller, the name in the space over it
        var icon = box.Find("_bonusIcon");
        Place(R(icon), new Vector2(92.1f, -21f), new Vector2(84f, 84f));
        var img = icon != null ? icon.GetComponent<Image>() : null;
        if (img != null && !img.preserveAspect)
            img.preserveAspect = true;
        var name = T(box, "_bonusLabel4");
        Place(R(name), new Vector2(92.1f, 51f), new Vector2(116f, 56f));
        Auto(name, MIN, 13f, true);
        Align(name, TextAlignmentOptions.Center);
        Spaced(name);
        Whole(name);
        var over = T(box, "_bonusLabel2");                             // the text over the picture (taken / not available)
        Place(R(over), new Vector2(92.1f, -0.24f), new Vector2(116f, 44f));
        Auto(over, MIN, 13f, true);
    }

    // "1Дизайн P.E.T. «Lava G-Champion»" -> "1 Дизайн P.E.T. «Lava G-Champion»" (the client writes the count and the name together)
    static void Spaced(TMP_Text t)
    {
        if (t == null)
            return;
        var s = t.text;
        if (string.IsNullOrEmpty(s) || s[0] < '0' || s[0] > '9')
            return;
        var m = Count.Match(s);
        if (!m.Success)
            return;
        t.text = s.Substring(0, m.Length) + " " + s.Substring(m.Length);
        if (countFixed++ == 0)
            Log?.LogInfo($"GG fit: reward name '{s}' -> '{t.text}'");
    }

    // "Осталось времени:6:24:26" -> "Осталось времени: 6:24:26" (the client's text has no space after the colon)
    static readonly Regex NoSpace = new(@"(?<=\p{L}):(?=\d)", RegexOptions.Compiled);

    static void Colon(TMP_Text t)
    {
        var s = t != null ? t.text : null;
        if (string.IsNullOrEmpty(s) || s.IndexOf(':') < 0)
            return;
        var f = NoSpace.Replace(s, ": ", 1);
        if (f != s)
            t.text = f;
    }

    // a name in « » is not broken at its hyphen ("«Lava G-" / "Champion»"): TMP's <nobr> around it (the size still shrinks to fit)
    static void Whole(TMP_Text t)
    {
        var s = t != null ? t.text : null;
        if (string.IsNullOrEmpty(s) || s.IndexOf('«') < 0 || s.IndexOf('-') < 0 || s.Contains("<nobr>"))
            return;
        int a = s.IndexOf('«'), b = s.IndexOf('»', a + 1);
        if (b < 0 || s.IndexOf('-', a, b - a) < 0)
            return;
        if (!t.richText)
            t.richText = true;
        t.text = s.Substring(0, a) + "<nobr>" + s.Substring(a, b - a + 1) + "</nobr>" + s.Substring(b + 1);
    }

    // ------------------------------------------------------------ the bottom bar
    static void Buttons(UIGalaxyGatesViewComponent v)
    {
        var lives = R(v.LivesBtnButton);
        var jump = R(v.JumpBtnButton);
        float d = (BUTTON_W0 - BUTTON_W) / 2;
        Narrow(lives, -d);                                             // its left edge stays
        Narrow(jump, d);                                               // its right edge stays
        Label(lives, "_buyLivesText");
        Label(jump, "_jumpText");
    }

    // 108 wide, moved by dx from wherever the client (or an animation) puts it
    static void Narrow(RectTransform rt, float dx)
    {
        if (rt == null)
            return;
        int id = rt.GetInstanceID();
        var cur = rt.anchoredPosition;
        if (!kept.TryGetValue(id, out var last) || (cur - last).sqrMagnitude > 1e-4f)
        {
            rt.anchoredPosition = cur + new Vector2(dx, 0);
            kept[id] = rt.anchoredPosition;
        }
        if (Math.Abs(rt.sizeDelta.x - BUTTON_W) > 0.01f)
            rt.sizeDelta = new Vector2(BUTTON_W, rt.sizeDelta.y);
    }

    // a button's text: the button's size less its bevel (the 52-high sprite shows about 40 of button), wrapped, 12 -> 9; tight (the plugin's
    // "Закрыть немедленно" + a reason, 4 lines in Russian: live 2026-12-19 its top and bottom lines lay on the bevel) = lines 12 % closer, 8.5
    internal static void Label(RectTransform button, string name, bool tight = false)
    {
        if (button == null)
            return;
        var t = T(button, name);
        if (t == null)
            return;
        var size = button.rect.size;
        var rt = R(t);
        if (rt != null)
        {
            var want = new Vector2(Math.Max(20f, size.x - 16f), Math.Max(16f, size.y - 12f));
            if ((rt.sizeDelta - want).sqrMagnitude > 1e-4f)
                rt.sizeDelta = want;
        }
        Auto(t, tight ? 8.5f : MIN, 12f, true);
        float ls = tight ? -12f : t.lineSpacing;
        if (Math.Abs(t.lineSpacing - ls) > 0.01f)
            t.lineSpacing = ls;
    }

    // ------------------------------------------------------------ the multiplier hint
    static void Mid(UIGalaxyGatesViewComponent v)
    {
        var mid = v.MidImage != null ? v.MidImage.transform : null;
        var des = T(mid, "desText");                                   // between the multiplier box (right end -81.8) and the toggle (93.8)
        Place(R(des), new Vector2(6.5f, -3.5f), new Vector2(170f, 26f));
        Auto(des, 8.5f, 10f, true);
    }

    // ------------------------------------------------------------ the title over the door
    static void Title(Transform body)
    {
        var t = T(body.Find("frame"), "_title");
        if (t == null)
            return;
        NoFitter(t);
        Place(R(t), new Vector2(-35.6f, 175.55f), new Vector2(196f, 23.11f));
        Auto(t, 10f, 14f, false);
        Align(t, TextAlignmentOptions.Center);
    }

    // ------------------------------------------------------------ the gate list
    // the gate buttons under the list, found in one walk (2026-12-20, the Galaxy Gates window lag report: the list was looked at 5 times a
    // second with 16 separate searches of the whole subtree, each name read crossing into the game's code); a button's own children are
    // not walked
    static void Buttons(Transform t, Dictionary<string, Transform> into)
    {
        for (int i = 0, n = t.childCount; i < n; i++)
        {
            var c = t.GetChild(i);
            if (c == null)
                continue;
            var name = c.name;
            if (name.StartsWith("gateBtn", StringComparison.Ordinal))
                into[name] = c;
            else
                Buttons(c, into);
        }
    }

    static readonly Dictionary<string, Transform> buttons = new();

    static void List(UIGalaxyGatesViewComponent v)
    {
        var root = v.GroupGateToggleGroup != null ? v.GroupGateToggleGroup.transform : null;
        if (root == null)
            return;
        var rows = new List<(RectTransform btn, bool top, RectTransform chest, List<TMP_Text> labels)>();
        var key = new StringBuilder();
        bool topChest = false;
        buttons.Clear();
        Buttons(root, buttons);
        for (int i = 0; i < 16; i++)
        {
            if (!buttons.TryGetValue("gateBtn" + i, out var b) || b == null)
                continue;
            var btn = b.TryCast<RectTransform>();
            if (btn == null)
                continue;
            var c = b.Find("_reward");
            var chest = c != null ? c.TryCast<RectTransform>() : null;
            bool top = b.parent != null && b.parent.name == "_topThree";
            bool on = chest != null && chest.gameObject.activeSelf;
            if (top && on)
                topChest = true;
            var labels = new List<TMP_Text>();
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
                if (t != null && t.name == "lblText")
                    labels.Add(t);
            rows.Add((btn, top, chest, labels));
            key.Append(b.name).Append(on ? '+' : '-').Append(btn.rect.width.ToString("0.#"));
            if (chest != null)
                key.Append('@').Append(chest.localScale.x.ToString("0.##")).Append(',').Append(chest.anchoredPosition.x.ToString("0.#"));
            foreach (var t in labels)
                key.Append('|').Append(t.text).Append('#').Append(t.fontSize.ToString("0.##")).Append(t.enableAutoSizing ? 'a' : 'f')
                   .Append(t.rectTransform.sizeDelta.x.ToString("0.#"));
            key.Append(';');
        }
        string k = key.ToString();
        if (rows.Count == 0 || k == listKey)
            return;

        // the chests: 70 % at the button's right end; the room each label has
        float size = LIST_MAX;
        var room = new Dictionary<int, float>();
        foreach (var (btn, top, chest, labels) in rows)
        {
            float w = btn.rect.width;
            float right = w - 8f;
            bool on = chest != null && chest.gameObject.activeSelf;
            if (chest != null)
            {
                float cw = chest.rect.width * CHEST;
                var s = new Vector3(CHEST, CHEST, 1f);
                if ((chest.localScale - s).sqrMagnitude > 1e-6f)
                    chest.localScale = s;
                float cx = w - cw / 2 - 2f;
                if (Math.Abs(chest.anchoredPosition.x - cx) > 0.01f)
                    chest.anchoredPosition = new Vector2(cx, chest.anchoredPosition.y);
                if (on || (top && topChest))                           // a chest in the top three reaches into its neighbours' rows
                    right = cx - cw / 2 - 2f;
            }
            foreach (var t in labels)
            {
                NoFitter(t);
                float x = t.rectTransform.anchoredPosition.x;
                float r = Math.Max(30f, right - x);
                room[t.GetInstanceID()] = r;
                if (t.enableAutoSizing)
                    t.enableAutoSizing = false;
                t.fontSize = LIST_MAX;
                var s = t.text;
                if (string.IsNullOrEmpty(s))
                    continue;
                float pref = t.GetPreferredValues(s, 10000, 1000).x;
                if (pref > r)
                    size = Math.Min(size, LIST_MAX * r / pref * 0.98f);
            }
        }
        size = Math.Max(LIST_MIN, (float)Math.Floor(size * 4) / 4);
        foreach (var (_, _, _, labels) in rows)
            foreach (var t in labels)
            {
                var rt = t.rectTransform;
                float r = room.TryGetValue(t.GetInstanceID(), out var rr) ? rr : rt.sizeDelta.x;
                if (Math.Abs(rt.sizeDelta.x - r) > 0.01f)
                    rt.sizeDelta = new Vector2(r, rt.sizeDelta.y);
                t.fontSize = size;
                if (t.enableWordWrapping)
                    t.enableWordWrapping = false;
                if (t.overflowMode != TextOverflowModes.Ellipsis)
                    t.overflowMode = TextOverflowModes.Ellipsis;
            }
        if (Math.Abs(size - listSize) > 0.01f)
            Log?.LogInfo($"GG fit: gate list {rows.Count} buttons, font {size:0.##} (was {LIST_MAX} with each label as wide as its text), chest in the top three {topChest}");
        listSize = size;

        // the key again, with the values set here (laid out again only when the client changes something)
        key.Clear();
        foreach (var (btn, _, chest, labels) in rows)
        {
            key.Append(btn.name).Append(chest != null && chest.gameObject.activeSelf ? '+' : '-').Append(btn.rect.width.ToString("0.#"));
            if (chest != null)
                key.Append('@').Append(chest.localScale.x.ToString("0.##")).Append(',').Append(chest.anchoredPosition.x.ToString("0.#"));
            foreach (var t in labels)
                key.Append('|').Append(t.text).Append('#').Append(t.fontSize.ToString("0.##")).Append(t.enableAutoSizing ? 'a' : 'f')
                   .Append(t.rectTransform.sizeDelta.x.ToString("0.#"));
            key.Append(';');
        }
        listKey = key.ToString();
    }
}
