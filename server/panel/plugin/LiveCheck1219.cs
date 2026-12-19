// LiveCheck parts of the 2026-12-19 dossier fixes (PilotProfile.cs D3, D4, E3; only when named; called from Profile1218 in LiveCheck.cs):
//   profrich   the dossier's Player info rows given texts with TextMeshPro tags ("<size=300%>BIG</size>", "<color=red>red</color>",
//              "<b>b</b> <3 & <i>", the server's tag guard "<\u2060u>x", a sprite tag) through the client's own
//              UIPilotSheetSystem.InitPlayerInfo: each row must draw every letter of its text (rich text off: TextMeshPro's characters =
//              the text's letters, one line); a screenshot, then the pilot's own values again (nothing is sent to the server)
//   profflag   the country row with each of "countries" (comma separated; default Афганистан, Германия, Российская Федерация, Россия,
//              Соединённые Штаты Америки, Polska, England, empty): the flag (on / off, its picture, rectangle), the text's left margin and
//              its first letter against the flag's right edge (no overlap), screenshots of the first three; every picture the table uses
//              asked from the client's "flag" atlas (33 expected), the atlas page written as flag_atlas.png with flag_atlas.txt (where
//              each of the 40 pictures is, which the dossier uses): to see each country got its own flag; then the pilot's own country
//   profhints  the Edit Profile window from the dossier's button; in each of the 8 languages (the plugin's texts, Lang.Override) every
//              text of the first avatar hint line (the hint and the status lines): its drawn width, font size and lines, and whether it
//              touches the "?" (its visible frame) or the resolution line ("overlaps 0" expected for all); one screenshot per language
using System;
using System.Collections.Generic;
using System.Globalization;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Profile1219(HashSet<string> only)
    {
        if (only.Contains("profrich"))
            ProfRich1219();
        if (only.Contains("profflag"))
            ProfFlag1219();
        if (only.Contains("profhints"))
            ProfHints1219();
    }

    static string F1(float x) => x.ToString("0.#", CultureInfo.InvariantCulture);

    // the profile data the dossier shows (ProfileData.UserProfileData): kept before a part writes test texts into it, put back after
    static string[] keptBio;

    static void KeepBio()
    {
        var d = ProfileData.UserProfileData;
        keptBio = d == null ? null : new[] { d.Country, d.City, d.Sex, d.Interest, d.Contact };
    }

    static void PutBioBack(string what)
    {
        var d = ProfileData.UserProfileData;
        var s = R18.Sheet();
        if (d != null && keptBio != null)
        {
            d.Country = keptBio[0];
            d.City = keptBio[1];
            d.Sex = keptBio[2];
            d.Interest = keptBio[3];
            d.Contact = keptBio[4];
            if (s != null)
                UIPilotSheetSystem.InitPlayerInfo(s);
        }
        keptBio = null;
        Log?.LogInfo($"live check: {what}: the pilot's own profile texts back: country '{d?.Country}'");
    }

    static bool OpenProfilePage()
    {
        bool opened = R18.OpenSheet();
        return opened;
    }

    static void ToProfilePage()
    {
        var s = R18.Sheet();
        if (s != null)
            UIPilotSheetSystem.SwitchPage(s, "Profile");
    }

    // ------------------------------------------------------------------ profrich
    [HideFromIl2Cpp]
    void ProfRich1219()
    {
        bool opened = false;
        steps.Add(() => { CloseOthers(); opened = OpenProfilePage(); return 5f; });
        steps.Add(() => { ToProfilePage(); return 3f; });       // (the page asks the server for the card again)
        steps.Add(() =>
        {
            var s = R18.Sheet();
            var d = ProfileData.UserProfileData;
            if (s == null || d == null)
            {
                Log?.LogWarning("live check: profrich: no dossier / profile data");
                return 0.5f;
            }
            KeepBio();
            d.Country = "<size=300%>BIG</size>";
            d.City = "<color=red>red</color> <3";
            d.Sex = "<b>b</b> & <i>";
            d.Interest = "<sprite=1> <\u2060u>x</u>";
            d.Contact = "<link=a>c</link> <noparse>";
            UIPilotSheetSystem.InitPlayerInfo(s);
            return 0.5f;
        });
        steps.Add(() =>
        {
            var v = R18.Sheet()?.View;
            if (v == null)
                return 0.5f;
            int bad = 0;
            var rows = new List<string>();
            foreach (var (name, t) in new (string, TMP_Text)[] { ("country", v.CountryDescTextMeshProUGUI), ("city", v.CityDescTextMeshProUGUI),
                                                                 ("gender", v.GenderDescTextMeshProUGUI), ("interests", v.InterestsDescTextMeshProUGUI),
                                                                 ("contact", v.ContactDescTextMeshProUGUI), ("age", v.AgeDescTextMeshProUGUI) })
            {
                if (t == null)
                {
                    rows.Add(name + " -");
                    continue;
                }
                t.ForceMeshUpdate(false, false);
                var ti = t.textInfo;
                int chars = ti != null ? ti.characterCount : -1, lines = ti != null ? ti.lineCount : -1;
                string text = t.text ?? "";
                // every letter drawn (the word joiner may or may not count as a character of its own: it has no width)
                bool literal = !t.richText && (chars == text.Length || chars == text.Replace("\u2060", "").Length) && lines <= 1;
                if (!literal)
                    bad++;
                rows.Add($"{name} '{Clip(text)}' rich {t.richText} letters {text.Length} drawn {chars} lines {lines} -> {(literal ? "as typed" : "NOT AS TYPED")}");
            }
            Log?.LogInfo($"live check: profrich: {bad} rows not drawn as typed: " + string.Join(" | ", rows));
            Shot("profrich_dossier");
            return 1f;
        });
        steps.Add(() => { PutBioBack("profrich"); return 1f; });
        steps.Add(() => { R18.CloseSheet(opened); return 2f; });
    }

    // ------------------------------------------------------------------ profflag
    [HideFromIl2Cpp]
    void ProfFlag1219()
    {
        var list = new List<string>();
        foreach (var c in (Arg("countries") ?? "Афганистан,Германия,Российская Федерация,Россия,Соединённые Штаты Америки,Polska,England,").Split(','))
            list.Add(c.Trim());
        bool opened = false;
        steps.Add(() => { CloseOthers(); opened = OpenProfilePage(); return 5f; });
        steps.Add(() => { ToProfilePage(); return 3f; });       // (the page asks the server for the card again)
        steps.Add(() => { KeepBio(); return 0.2f; });
        steps.Add(() =>
        {
            var have = new List<string>();
            var missing = new List<string>();
            foreach (var p in CountryFlags.Pictures())
                (HudKit.Icon(p, "flag") != null ? have : missing).Add(p);
            Log?.LogInfo($"live check: profflag: the table's pictures in the client's flag atlas: {have.Count} of {have.Count + missing.Count}" +
                         (missing.Count > 0 ? "; MISSING: " + string.Join(", ", missing) : ""));
            FlagPage();
            return 0.5f;
        });
        for (int i = 0; i < list.Count; i++)
        {
            string country = list[i];
            bool shoot = i < 3;
            steps.Add(() =>
            {
                var s = R18.Sheet();
                var d = ProfileData.UserProfileData;
                if (s == null || d == null)
                    return 0.5f;
                d.Country = country;
                UIPilotSheetSystem.InitPlayerInfo(s);
                return 0.5f;
            });
            steps.Add(() =>
            {
                var v = R18.Sheet()?.View;
                var img = v?.FlagImageImage;
                var desc = v?.CountryDescTextMeshProUGUI;
                if (img == null || desc == null)
                    return 0.5f;
                desc.ForceMeshUpdate(false, false);
                var f = img.rectTransform;
                var dr = desc.rectTransform;
                float flagRight = f.localPosition.x + f.rect.xMax, flagLeft = f.localPosition.x + f.rect.xMin;
                var ti = desc.textInfo;
                float first = ti != null && ti.characterCount > 0 ? dr.localPosition.x + ti.characterInfo[0].bottomLeft.x : float.NaN;
                bool on = img.gameObject.activeInHierarchy;
                string want = CountryFlags.Of(country);
                string verdict = on ? (first >= flagRight ? "flag, text after it" : "FLAG OVER THE TEXT")
                                    : want != null ? "NO FLAG (the table has " + want + ")" : "no flag, no frame";
                Log?.LogInfo($"live check: profflag '{country}': table {want ?? "none"}; flag {(on ? "on" : "off")} picture " +
                             $"{(img.sprite != null ? img.sprite.name : "none")} x {F1(flagLeft)}..{F1(flagRight)} {F1(f.rect.width)}x{F1(f.rect.height)}; " +
                             $"text '{Clip(desc.text)}' margin {F1(desc.margin.x)} first letter at {F1(first)} -> {verdict}");
                if (shoot)
                    Shot("profflag_" + (string.IsNullOrEmpty(country) ? "empty" : CountryFlags.Of(country) ?? "none"));
                return 0.5f;
            });
        }
        steps.Add(() => { PutBioBack("profflag"); return 1f; });
        steps.Add(() =>
        {
            var v = R18.Sheet()?.View;
            Log?.LogInfo($"live check: profflag: own country again '{v?.CountryDescTextMeshProUGUI?.text}', flag {(v?.FlagImageImage != null && v.FlagImageImage.gameObject.activeInHierarchy ? "on" : "off")}");
            Shot("profflag_own");
            R18.CloseSheet(opened);
            return 2f;
        });
    }

    // the flag atlas's page as a picture (flag_atlas.png in the run's folder) and where each of its 40 pictures is (flag_atlas.txt: name, x, y from
    // the top, size, and the countries the table gives it): to see that each country got its own flag (the atlas is not readable offline)
    static readonly string[] FLAG_SPRITES = ("bg br cs cz da de dev el en en_US es es_AR es_CL es_CO es_MX es_PE es_VE fi fr gb hu id int it ja kr mx " +
                                             "nl no pl pt pt_BR ro ru sk sv tc tr us zh").Split(' ');

    [HideFromIl2Cpp]
    void FlagPage()
    {
        try
        {
            var used = new Dictionary<string, string>();
            foreach (var p in CountryFlags.Pictures())
                used[p] = p;
            var lines = new List<string>();
            Texture2D page = null;
            foreach (var n in FLAG_SPRITES)
            {
                var s = HudKit.Icon(n, "flag");
                if (s == null)
                {
                    lines.Add($"{n}\tnone");
                    continue;
                }
                var t = s.texture;
                page ??= t;
                var r = s.textureRect;
                lines.Add($"{n}\tx {F1(r.x)} y {F1((t != null ? t.height : 0) - r.y - r.height)} {F1(r.width)}x{F1(r.height)}\t" +
                          (used.ContainsKey(n) ? "dossier flag" : "not used"));
            }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "flag_atlas.txt"), lines);
            if (page == null)
            {
                Log?.LogWarning("live check: profflag: no flag picture to write the atlas page from");
                return;
            }
            var rt = RenderTexture.GetTemporary(page.width, page.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(page, rt);
            RenderTexture.active = rt;
            var output = new Texture2D(page.width, page.height, TextureFormat.RGBA32, false);
            output.ReadPixels(new Rect(0, 0, page.width, page.height), 0, 0);
            output.Apply(false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            string path = System.IO.Path.Combine(dir, "flag_atlas.png");
            System.IO.File.WriteAllBytes(path, ImageConversion.EncodeToPNG(output));
            UnityEngine.Object.Destroy(output);
            Log?.LogInfo($"live check: profflag: the flag atlas page {page.name} {page.width}x{page.height} -> {path} (+ flag_atlas.txt)");
        }
        catch (Exception e)
        {
            Log?.LogWarning("live check: profflag: atlas page: " + e.Message.Split('\n')[0]);
        }
    }

    // ------------------------------------------------------------------ profhints
    static readonly string[] HINT_LANGS = { "en", "ru", "tr", "de", "es", "fr", "pl", "pt" };

    [HideFromIl2Cpp]
    void ProfHints1219()
    {
        bool opened = false;
        int overlaps = 0;
        steps.Add(() => { CloseOthers(); opened = OpenProfilePage(); return 5f; });
        steps.Add(() => { ToProfilePage(); return 3f; });       // (the page asks the server for the card again)
        steps.Add(() =>
        {
            R18.Sheet()?.View?.EditProfileBtnButton?.onClick.Invoke();
            return 4f;
        });
        foreach (var lang in HINT_LANGS)
        {
            steps.Add(() =>
            {
                var v = R18.Edit()?.View;
                if (v == null || v.KbHintTextMeshProUGUI == null || v.PixelHintTextMeshProUGUI == null || v.AvatarTipImage == null)
                {
                    Log?.LogWarning("live check: profhints: no Edit Profile window");
                    return 0.5f;
                }
                Lang.Override = lang;
                var kb = v.KbHintTextMeshProUGUI;
                var px = v.PixelHintTextMeshProUGUI;
                px.text = Lang.L("Resolution: up to 4096 x 4096 pixels", "Разрешение: до 4096 x 4096 пикс.");
                px.ForceMeshUpdate(false, false);
                var (pxL, pxR, pxB, pxT) = Drawn(px);
                var t = v.AvatarTipImage.rectTransform;
                float half = t.rect.width * 0.34f, halfH = t.rect.height * 0.34f;       // info_field: its frame is 17 of the 25 pixels
                float tipL = t.localPosition.x + t.rect.center.x - half, tipR = t.localPosition.x + t.rect.center.x + half;
                float tipB = t.localPosition.y + t.rect.center.y - halfH, tipT = t.localPosition.y + t.rect.center.y + halfH;
                var row = kb.rectTransform.parent != null ? kb.rectTransform.parent.TryCast<RectTransform>() : null;
                float rowR = row != null ? row.rect.xMax : float.NaN;
                var lines = PilotProfile.HintLines();
                var res = new List<string>();
                int bad = 0;
                foreach (var text in lines)
                {
                    kb.text = text;
                    kb.ForceMeshUpdate(false, false);
                    var (l, r, b, top) = Drawn(kb);
                    bool tip = l < tipR && r > tipL && b < tipT && top > tipB;
                    bool pxHit = l < pxR && r > pxL && b < pxT && top > pxB;
                    int n = kb.textInfo != null ? kb.textInfo.lineCount : -1;
                    if (tip || pxHit || n > 1)
                        bad++;
                    res.Add($"'{Clip(text)}' x {F1(l)}..{F1(r)} y {F1(b)}..{F1(top)} font {F1(kb.fontSize)} lines {n}" +
                            (tip ? " OVER THE ?" : "") + (pxHit ? " OVER THE RESOLUTION LINE" : "") + (r > rowR + 0.5f ? " past the row's edge" : ""));
                }
                overlaps += bad;
                Log?.LogInfo($"live check: profhints {lang}: ? frame x {F1(tipL)}..{F1(tipR)} y {F1(tipB)}..{F1(tipT)}; resolution line '{Clip(px.text)}' " +
                             $"x {F1(pxL)}..{F1(pxR)} y {F1(pxB)}..{F1(pxT)}; row edge {F1(rowR)}; overlaps {bad}: " + string.Join(" | ", res));
                kb.text = lines[0];
                return 0.3f;
            });
            steps.Add(() => { Shot("profhints_" + lang); return 0.5f; });
        }
        steps.Add(() =>
        {
            Lang.Override = Arg("lang");
            PilotProfile.TextsAgain();
            Log?.LogInfo($"live check: profhints: overlaps in all languages {overlaps}");
            R18.CloseEdit();
            return 2f;
        });
        steps.Add(() => { R18.CloseSheet(opened); return 2f; });
    }

    // a text's drawn letters in its parent's space (TextMeshPro's text bounds are in the text's own space): left, right, bottom, top
    static (float, float, float, float) Drawn(TMP_Text t)
    {
        var b = t.textBounds;
        var p = t.rectTransform.localPosition;
        return (p.x + b.min.x, p.x + b.max.x, p.y + b.min.y, p.y + b.max.y);
    }
}
