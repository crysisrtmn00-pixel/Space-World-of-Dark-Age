// The pilot dossier and its avatar (user report 2026-12-17, screenshots: every "Player info" line of "Open pilot dossier" said "No info
// provided" and could not be edited, the "contact:" label was English, the "Edit profile" window allowed "Max. upload size: 15KB" at
// "115 x 125"; user: "возможность редактирования", "до 4к"). Read from client 1.1.120 on 2026-12-18 (tools/uatree UIEditProfile and
// UIPilotSheet, tools/il2cpp disassembly):
//  - The "Edit profile" window (UIEditProfile) still has the rows date of birth, gender, country, city, interests and contact, but they are
//    inactive in its prefab (its header was shrunk to 161.7 px around the name and avatar rows). UIEditProfileSystem.ShowWindow still
//    fills them from ProfileData.EditInternalPilotData and its Save (OnClickEditProfile) sends every one of them with
//    InternalPilotBioUpdateRequest; the server keeps them (server/pilot_bio.py). E1 (ShowWindow postfix) switches the rows on and lays the
//    header out again (the one-line rows 24 high instead of 30), the window grows by the rows' height (kept in LateUpdate: the window's
//    animator plays while it opens) and is moved up if its bottom would leave the screen; the avatar hints and the "?" tooltip tell the
//    new limits.
//  - E2: the client's dropdown helper (UIDropdownData.InitDropDown, run on every show and for the days when the month changes) picks the
//    row whose text is the stored value and lands on the LAST row when there is none (an empty record: country "Japan" / "Япония", gender
//    female, year 1900), setting it while the previous show's listener is still attached, which wrote that row into the profile: the
//    hidden rows saved Japan / female / 1900 into the user's record. For the edit window's five dropdowns the old listener goes first, a
//    stored text the list lacks (typed in the panel, another language) is added to the list (the client's click handlers read the same
//    list), and the shown row follows the profile: country / gender on the client's own "---" / "----" row when empty, an unset day /
//    month / year as "--" (TMP's placeholder, value -1).
//  - The dossier (UIPilotSheetSystem.InitPlayerInfo) shows the strings it gets; only its "contact:" title has no localization: D1.
//    (2026-12-19 review, in-game check) D3: its rows show what pilots typed as it is (TextMeshPro rich text was on in the country, age and
//    gender rows: another pilot's "<size=500%>" became markup). D4: the country's flag, which the client never sets (CountryFlags.cs).
//    E3: the avatar hints' "?" moved before the hint line (it covered "МБ" of "Макс. размер файла: 10 МБ").
//  - Avatars: the client asks for <Settings.DownloadImageHost>/uploads/avatar/<InstanceID>/<id[-2:]>/<id>.png (UploadHelper.DownLoadPic:
//    the dossier; ChatUserVisualHelper.ResolveAvatarUrl: chat; UIMailSystem.ReturnPath: mail), the host being the real server's CDN
//    written in its code. H1 points it at the local web server (server/web.py serves the save's picture; 404 leaves the client's default).
//    D2 (SwitchPage "Profile" prefix) drops the hero's picture from the client's caches, so a picture changed meanwhile (the panel) shows.
//  - Upload: UploadHelper.UploadImage("avatar") opened a blocking file dialog, refused files over 256 KB and posted a PNG to
//    https://<host>/unityApi/upload.php, which the local server cannot answer (payment.py). U1 (prefix) does it instead: Windows' own
//    dialog on a thread of its own (PNG / JPG up to 10 MB), the picture decoded (up to 4096 x 4096), its middle cut to the dossier's
//    115 : 125 frame and halved on the graphics card down to 230 x 250, the file and that copy sent to the game server (panel_channel
//    POST /avatar), then the client's own refresh after an upload (UploadHelper.DownloadImage("avatar", null, null, true), as
//    UpLoadImageEvent does). The result is written in the hint line under the avatar field for a few seconds.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

public class PilotProfile : MonoBehaviour
{
    public PilotProfile(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const string HOST = "http://127.0.0.1";              // web.py's port 80: the client adds "/uploads/avatar/..."
    const long FILE_MAX = 10L * 1024 * 1024;             // server/pilot_bio.py MAX_FILE
    const int SIDE_MAX = 4096, DISPLAY_W = 230, DISPLAY_H = 250, FILE_CHARS = 4096;
    const float PAD_TOP = 8f, PAD_BOTTOM = 6f, GAP = 2f, LINE_H = 24f, EDGE = 4f, FIT_SEC = 1.5f;
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };

    static UIEditProfile window;
    static RectTransform header, middle, footer, content, body;
    static RectTransform[] rows;
    static float[] rowY;
    static float[] rowH;
    static float headerH, headerY, middleY, footerY, bodyH, contentH;
    static IntPtr laidOut;                               // the header the layout was worked out for
    static bool warned, loggedLayout, warnedDd, loggedFit;
    static float fitUntil;                               // the first moments of a show: the window is moved up if it leaves the screen

    static volatile bool picking, sending;
    static volatile byte[] picked;
    static volatile string pickedName, pickError, replied;
    static string status;
    static bool statusOk;
    static float statusUntil = -1f;

    internal static void Apply(Harmony h)
    {
        var host = AccessTools.PropertyGetter(typeof(Settings), nameof(Settings.DownloadImageHost));
        var upload = AccessTools.Method(typeof(UploadHelper), nameof(UploadHelper.UploadImage), new[] { typeof(string) });
        var editShown = AccessTools.Method(typeof(UIEditProfileSystem), nameof(UIEditProfileSystem.ShowWindow));
        var info = AccessTools.Method(typeof(UIPilotSheetSystem), nameof(UIPilotSheetSystem.InitPlayerInfo));
        var page = AccessTools.Method(typeof(UIPilotSheetSystem), nameof(UIPilotSheetSystem.SwitchPage));
        var dropInit = AccessTools.Method(typeof(UIDropdownData), nameof(UIDropdownData.InitDropDown));
        Plugin.Find(host, upload, editShown, info, page, dropInit);
        h.Patch(host, postfix: new HarmonyMethod(typeof(PilotProfile), nameof(Host)));
        h.Patch(upload, prefix: new HarmonyMethod(typeof(PilotProfile), nameof(Browse)));
        h.Patch(editShown, prefix: new HarmonyMethod(typeof(PilotProfile), nameof(EditShowing)),
                postfix: new HarmonyMethod(typeof(PilotProfile), nameof(EditShown)));
        h.Patch(dropInit, prefix: new HarmonyMethod(typeof(PilotProfile), nameof(DropdownInit)),
                postfix: new HarmonyMethod(typeof(PilotProfile), nameof(DropdownShown)));
        h.Patch(info, postfix: new HarmonyMethod(typeof(PilotProfile), nameof(InfoShown)));
        h.Patch(page, prefix: new HarmonyMethod(typeof(PilotProfile), nameof(PageSwitch)));
    }

    // ------------------------------------------------------------ H1: the avatar host
    static void Host(ref string __result) => __result = HOST;

    static string HeroUrl()
    {
        string id = Hero.UserId.ToString();
        return HOST + "/uploads/avatar/" + Settings.InstanceID + "/" + (id.Length >= 2 ? id.Substring(id.Length - 2, 2) : id) + "/" + id + ".png";
    }

    // the hero's picture out of the client's caches (the dossier's texture cache, the chat's sprites and failed addresses)
    static void ForgetHero()
    {
        try
        {
            string url = HeroUrl();
            UploadHelper.TextureDic?.Remove(url);
            ChatUserVisualHelper.AvatarSprites?.Remove(url);
            // a HashSet of Il2CppSystem.Core, which the plugin does not reference: through reflection
            var failed = AccessTools.Property(typeof(ChatUserVisualHelper), "FailedAvatarUrls")?.GetValue(null);
            failed?.GetType().GetMethod("Remove", new[] { typeof(string) })?.Invoke(failed, new object[] { url });
        }
        catch (Exception e)
        {
            Log?.LogWarning("pilot profile (avatar cache): " + e.Message.Split('\n')[0]);
        }
    }

    // ------------------------------------------------------------ D2: the dossier's profile page asks for the picture anew
    static void PageSwitch(string __1)
    {
        if (__1 == "Profile")
            ForgetHero();
    }

    // ------------------------------------------------------------ D1: the dossier's "contact:" title; D3: the rows as typed; D4: the flag
    static void InfoShown(UIPilotSheet __0)
    {
        try
        {
            var t = __0?.View?.ContactTitleTextMeshProUGUI;
            if (t != null)
                t.text = Lang.L("Contact:", "Контакт:");
        }
        catch (Exception e)
        {
            Log?.LogWarning("pilot profile (contact label): " + e.Message.Split('\n')[0]);
        }
        Literal(__0?.View);
        Flag(__0);
    }

    static bool warnedRows, warnedFlag;

    // D3: TextMeshPro reads "<...>" as a tag where rich text is on, and the prefab has it on in the country, age and gender rows: another
    // pilot's "<size=500%>" or "<color=red>" (a friend-server guest's fields, a save from someone else) changed the host's dossier (2026-12-19
    // review). The rows draw their text as it is; the client writes no tags into them (its "No info provided" has none in its 23 languages).
    // The server also puts a word joiner after "<" in another pilot's fields (pilot_bio.shown), for clients without this plugin.
    static void Literal(UIPilotSheetViewComponent v)
    {
        if (v == null)
            return;
        try
        {
            foreach (var t in new TMP_Text[] { v.CountryDescTextMeshProUGUI, v.CityDescTextMeshProUGUI, v.AgeDescTextMeshProUGUI,
                                               v.GenderDescTextMeshProUGUI, v.InterestsDescTextMeshProUGUI, v.ContactDescTextMeshProUGUI })
                if (t != null && t.richText)
                    t.richText = false;
        }
        catch (Exception e)
        {
            if (!warnedRows)
            {
                warnedRows = true;
                Log?.LogWarning("pilot profile (dossier rows): " + e.Message.Split('\n')[0]);
            }
        }
    }

    // D4: the flag before the country (in-game check 2026-12-19: none for "Афганистан"). The dossier's flag picture (_flagImage, 23 x 14, at the
    // start of the country's text) is inactive in the prefab and never set by the client; CountryFlags gives the client's own picture of the
    // country ("flag" atlas, 33 countries of the 250 in its list), the text then starts after the flag. A country without a picture (or no
    // country) leaves no empty frame: the picture stays off and the text where it was.
    const float FLAG_GAP = 4f, FLAG_RETRY = 10f;
    static UIPilotSheet flagSheet;                       // a flag the atlas could not give yet (a load refused while a map is built): asked again
    static string flagWant;
    static float flagUntil, flagNext;

    static void Flag(UIPilotSheet sheet)
    {
        flagWant = null;
        try
        {
            var v = sheet?.View;
            if (v == null || v.FlagImageImage == null || v.CountryDescTextMeshProUGUI == null)
                return;
            string code = CountryFlags.Of(ProfileData.UserProfileData?.Country);
            Sprite s = code != null ? HudKit.Icon(code, "flag") : null;
            if (code != null && s == null && !HudKit.IconMissing(code, "flag"))
            {
                flagSheet = sheet;
                flagWant = code;
                flagUntil = Time.unscaledTime + FLAG_RETRY;
            }
            ShowFlag(v, s);
        }
        catch (Exception e)
        {
            WarnFlag(e);
        }
    }

    static void WarnFlag(Exception e)
    {
        if (warnedFlag)
            return;
        warnedFlag = true;
        Log?.LogWarning("pilot profile (flag): " + e.Message.Split('\n')[0]);
    }

    // the picture on or off, the country's text after it (TMP's left margin from the two rectangles: both are children of the row)
    static void ShowFlag(UIPilotSheetViewComponent v, Sprite s)
    {
        var img = v.FlagImageImage;
        var desc = v.CountryDescTextMeshProUGUI;
        bool on = s != null;
        if (on && (img.sprite == null || img.sprite.Pointer != s.Pointer))
            img.sprite = s;
        if (img.gameObject.activeSelf != on)
            img.gameObject.SetActive(on);
        float left = 0f;
        if (on)
        {
            var f = img.rectTransform;
            var d = desc.rectTransform;
            left = Mathf.Max(0f, f.localPosition.x + f.rect.xMax - (d.localPosition.x + d.rect.xMin) + FLAG_GAP);
        }
        var m = desc.margin;
        if (Mathf.Abs(m.x - left) > 0.01f)
            desc.margin = new Vector4(left, m.y, m.z, m.w);
    }

    // Update: the flag asked again every half second for FLAG_RETRY s while the same card shows
    static void FlagRetry()
    {
        flagNext = Time.unscaledTime + 0.5f;
        try
        {
            var sheet = flagSheet;
            var v = sheet != null && !sheet.IsDisposed ? sheet.View : null;
            if (v == null || Time.unscaledTime > flagUntil || CountryFlags.Of(ProfileData.UserProfileData?.Country) != flagWant)
            {
                flagWant = null;                         // closed, given up, or another pilot's card (its own InitPlayerInfo ran)
                return;
            }
            var s = HudKit.Icon(flagWant, "flag");
            if (s == null && !HudKit.IconMissing(flagWant, "flag"))
                return;                                  // still not now
            flagWant = null;
            ShowFlag(v, s);
        }
        catch (Exception e)
        {
            flagWant = null;
            WarnFlag(e);
        }
    }

    // ------------------------------------------------------------ E1: the edit window's hidden rows
    // (prefix) the window is known before the client builds its dropdowns in ShowWindow (E2 needs it)
    static void EditShowing(UIEditProfile __0)
    {
        window = __0;
        fitUntil = Time.unscaledTime + FIT_SEC;
    }

    static void EditShown(UIEditProfile __0)
    {
        window = __0;
        try
        {
            var v = __0?.View;
            if (v == null)
                return;
            Layout(v);
            Texts(v);
            Hints(v);
            if (v.CityInputTMPInputField != null)
                v.CityInputTMPInputField.characterLimit = 60;
            if (v.InterestsInputTMPInputField != null)
                v.InterestsInputTMPInputField.characterLimit = 200;
            if (v.ContactInputTMPInputField != null)
                v.ContactInputTMPInputField.characterLimit = 200;
            // the fields as typed, like the dossier's rows (D3): no TextMeshPro tags in the inputs and in the country / gender lists
            foreach (var f in new[] { v.CityInputTMPInputField, v.InterestsInputTMPInputField, v.ContactInputTMPInputField })
                if (f != null && f.richText)
                    f.richText = false;
            foreach (var d in new[] { v.GenderDpTMPDropdown, v.CountryDpTMPDropdown })
            {
                if (d?.captionText != null && d.captionText.richText)
                    d.captionText.richText = false;
                if (d?.itemText != null && d.itemText.richText)
                    d.itemText.richText = false;
            }
        }
        catch (Exception e)
        {
            if (!warned)
            {
                warned = true;
                Log?.LogWarning("pilot profile (edit window): " + e);
            }
        }
    }

    static RectTransform Row(Component c) => c != null ? c.transform.parent?.TryCast<RectTransform>() : null;

    // the rows top to bottom in the header; the header grows by what they need, the parts under it move down and the window's body grows
    static void Layout(UIEditProfileViewComponent v)
    {
        var name = Row(v.PilotNameInputTMPInputField);
        var list = new[] { name, Row(v.DayDpTMPDropdown), Row(v.GenderDpTMPDropdown), Row(v.CountryDpTMPDropdown), Row(v.CityInputTMPInputField),
                           Row(v.InterestsInputTMPInputField), Row(v.ContactInputTMPInputField), Row(v.AvatarInputTMPInputField) };
        if (Array.IndexOf(list, null) >= 0)
            return;
        var hdr = name.parent?.TryCast<RectTransform>();
        var cnt = hdr != null ? hdr.parent?.TryCast<RectTransform>() : null;
        var bdy = cnt != null ? cnt.parent?.TryCast<RectTransform>() : null;
        var mid = cnt != null ? cnt.Find("middle")?.TryCast<RectTransform>() : null;
        var foot = cnt != null ? cnt.Find("footer")?.TryCast<RectTransform>() : null;
        if (hdr == null || bdy == null || mid == null || foot == null)
            return;
        if (laidOut != hdr.Pointer)
        {
            // the prefab's own geometry, read once per window: everything below is placed from it (no adding up over shows)
            float need = PAD_TOP + PAD_BOTTOM + GAP * (list.Length - 1);
            rowH = new float[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                rowH[i] = list[i].sizeDelta.y;
                if (i >= 2 && i <= 6)                         // gender, country, city, interests, contact: one 17 px field each
                    rowH[i] = Mathf.Min(rowH[i], LINE_H);
                need += rowH[i];
            }
            float old = hdr.sizeDelta.y, delta = Mathf.Max(0f, need - old);
            float top = hdr.anchoredPosition.y + old * (1f - hdr.pivot.y);           // the header's top edge stays where it is
            headerH = old + delta;
            headerY = top - headerH * (1f - hdr.pivot.y);
            middleY = mid.anchoredPosition.y - delta;
            footerY = foot.anchoredPosition.y - delta;
            bodyH = bdy.sizeDelta.y + delta;
            contentH = cnt.sizeDelta.y + delta;
            rowY = new float[list.Length];
            float y = headerH * (1f - hdr.pivot.y) - PAD_TOP;                          // in the header's own units, from its pivot
            for (int i = 0; i < list.Length; i++)
            {
                float hgt = rowH[i];
                rowY[i] = y - hgt * (1f - list[i].pivot.y) - (list[i].anchorMin.y - hdr.pivot.y) * headerH;
                y -= hgt + GAP;
            }
            header = hdr; content = cnt; body = bdy; middle = mid; footer = foot; rows = list;
            laidOut = hdr.Pointer;
            if (!loggedLayout)
            {
                loggedLayout = true;
                Log?.LogInfo($"pilot profile: edit window rows shown, header {old:0.#} -> {headerH:0.#}, body {bdy.sizeDelta.y:0.#} -> {bodyH:0.#}");
            }
        }
        Keep();
    }

    static void Set(RectTransform r, float y)
    {
        var p = r.anchoredPosition;
        if (Mathf.Abs(p.y - y) > 0.01f)
            r.anchoredPosition = new Vector2(p.x, y);
    }

    static void Height(RectTransform r, float h)
    {
        var s = r.sizeDelta;
        if (Mathf.Abs(s.y - h) > 0.01f)
            r.sizeDelta = new Vector2(s.x, h);
    }

    // the layout applied (again): absolute values, so the animator's or the client's own writes are put right without drifting
    static void Keep()
    {
        if (rows == null || header == null)
            return;
        for (int i = 0; i < rows.Length; i++)
        {
            if (!rows[i].gameObject.activeSelf)
                rows[i].gameObject.SetActive(true);
            Height(rows[i], rowH[i]);
            Set(rows[i], rowY[i]);
        }
        Height(header, headerH);
        Set(header, headerY);
        Set(middle, middleY);
        Set(footer, footerY);
        Height(content, contentH);
        Height(body, bodyH);
        Fit();
    }

    // the window is taller by the rows: in the first moments of a show it is moved up while its bottom would be under the screen's edge
    // (later the player's own dragging is left alone); windowUI is what the window's header drags, at the canvas' top left in the prefab
    static void Fit()
    {
        if (Time.unscaledTime > fitUntil || body == null)
            return;
        var ani = body.parent?.TryCast<RectTransform>();
        var ui = ani != null ? ani.parent?.TryCast<RectTransform>() : null;
        var root = ui != null ? ui.parent?.TryCast<RectTransform>() : null;
        if (root == null || ui.anchorMin.y < 0.99f || ui.anchorMax.y < 0.99f || ui.pivot.y < 0.99f || ani.anchorMin.y < 0.99f ||
            ani.pivot.y < 0.99f || body.anchorMin.y < 0.99f || body.pivot.y < 0.99f)
            return;
        float screen = root.rect.height;
        if (screen < 100f)
            return;
        float top = -ui.anchoredPosition.y;                                           // below the canvas' top edge, canvas units
        float bottom = top - ani.anchoredPosition.y - body.anchoredPosition.y + body.sizeDelta.y;
        float up = Mathf.Min(bottom - (screen - EDGE), top - EDGE);                  // never past the top: the header stays to drag
        if (up <= 0.5f)
            return;
        ui.anchoredPosition = new Vector2(ui.anchoredPosition.x, ui.anchoredPosition.y + up);
        if (!loggedFit)
        {
            loggedFit = true;
            Log?.LogInfo($"pilot profile: edit window moved up {up:0.#} to stay on the screen (canvas {screen:0.#} high, window bottom {bottom:0.#})");
        }
    }

    // ------------------------------------------------------------ E2: the dropdowns' rows (module notes)
    enum Dd { None, Day, Month, Year, Gender, Country }

    static bool Is(TMP_Dropdown d, IntPtr p) => d != null && d.Pointer == p;

    static Dd Which(UIDropdownData data)
    {
        var w = window;
        var dd = data?._dropdownExtend;
        if (w == null || dd == null || w.IsDisposed)
            return Dd.None;
        var v = w.View;
        if (v == null)
            return Dd.None;
        IntPtr p = dd.Pointer;
        return Is(v.DayDpTMPDropdown, p) ? Dd.Day : Is(v.MonthDpTMPDropdown, p) ? Dd.Month : Is(v.YearDpTMPDropdown, p) ? Dd.Year
            : Is(v.GenderDpTMPDropdown, p) ? Dd.Gender : Is(v.CountryDpTMPDropdown, p) ? Dd.Country : Dd.None;
    }

    static void WarnDd(Exception e)
    {
        if (warnedDd)
            return;
        warnedDd = true;
        Log?.LogWarning("pilot profile (dropdowns): " + e);
    }

    // (prefix) before the client's own row: the previous show's listener off, a stored text the list lacks into the list
    static void DropdownInit(UIDropdownData __instance)
    {
        try
        {
            var k = Which(__instance);
            if (k == Dd.None)
                return;
            __instance._dropdownExtend.onValueChanged?.RemoveAllListeners();
            if (k != Dd.Gender && k != Dd.Country)
                return;
            var list = __instance._optionData;
            string cur = __instance._currentValue;
            if (list != null && list.Count > 0 && !string.IsNullOrWhiteSpace(cur) && cur.Trim('-').Length > 0 && !Listed(list, cur))
                list.Add(cur);
        }
        catch (Exception e)
        {
            WarnDd(e);
        }
    }

    // a list's row and a stored text are the same with the spaces at their ends aside: the client's lists end some names in spaces (Polish
    // "Albania  ", 181 of its 250 countries) and the server keeps them trimmed (pilot_bio.clean_text), so the stored name was added to the
    // list a second time (2026-12-19)
    static bool Same(string a, string b) => a != null && b != null && a.Trim() == b.Trim();

    static bool Listed(Il2CppSystem.Collections.Generic.List<string> list, string s)
    {
        for (int i = 0; i < list.Count; i++)
            if (Same(list[i], s))
                return true;
        return false;
    }

    static int RowOf(TMP_Dropdown dd, string text)
    {
        var o = dd.options;
        for (int i = 0; o != null && i < o.Count; i++)
            if (o[i] != null && Same(o[i].text, text))
                return i;
        return -1;
    }

    // (postfix) the shown row follows the profile (ProfileData.EditInternalPilotData, what the Save sends)
    static void DropdownShown(UIDropdownData __instance)
    {
        try
        {
            var k = Which(__instance);
            var data = ProfileData.EditInternalPilotData;
            if (k == Dd.None || data == null)
                return;
            TMP_Dropdown dd = __instance._dropdownExtend;
            int n = dd.options?.Count ?? 0;
            if (n == 0)
                return;
            int row;
            if (k == Dd.Gender || k == Dd.Country)
            {
                string want = k == Dd.Gender ? data.Sex : data.Country;
                row = string.IsNullOrWhiteSpace(want) ? 0 : RowOf(dd, want);             // row 0: the client's own "----" / "---"
            }
            else
            {
                int want = k == Dd.Day ? data.Day : k == Dd.Month ? data.Month : data.Year;
                if (want <= 0)
                {
                    Unset(__instance._dropdownExtend, k == Dd.Year ? "----" : "--");
                    return;
                }
                row = RowOf(dd, want.ToString());
                if (row < 0 && k == Dd.Day && int.TryParse(dd.options[n - 1].text, out int last))
                {
                    row = n - 1;                                   // 31 after the month became April: its last day, as the client did
                    data.Day = last;
                }
            }
            if (row >= 0 && dd.value != row)
                dd.SetValueWithoutNotify(row);
        }
        catch (Exception e)
        {
            WarnDd(e);
        }
    }

    // nothing chosen: TMP's placeholder (a dimmed copy of the caption) and value -1; the client's DropdownExtend indexes its rows by the
    // value when it differs from its last index, so that is -1 too
    static void Unset(DropdownExtend dd, string mark)
    {
        if (dd.placeholder == null)
        {
            var cap = dd.captionText;
            if (cap == null)
                return;
            var go = UnityEngine.Object.Instantiate(cap.gameObject, cap.transform.parent);
            go.name = "oo_unset";
            var t = go.GetComponent<TextMeshProUGUI>();
            if (t == null)
            {
                UnityEngine.Object.Destroy(go);
                return;
            }
            t.text = mark;
            var c = cap.color;
            t.color = new Color(c.r, c.g, c.b, c.a * 0.55f);
            dd.placeholder = t;
        }
        dd.SetValueWithoutNotify(-1);
        if (dd.value == -1)
            dd._lastIndex = -1;
    }

    // E3: the avatar's hint lines (in-game check 2026-12-19: the client's "?" covered "МБ" of "Макс. размер файла: 10 МБ"). In the prefab the
    // "?" (AvatarTipImage, the upload rules' tooltip; the tooltip opens at its own place in the window) sits in the middle of the first hint
    // line, room for "Max. upload size: 15KB"; the hint is up to 30 letters in the 8 languages, and the status lines in that line (up to 75)
    // wrapped down over the resolution line in its 175 wide box. The "?" goes before the line (its picture's shadow edge at the text's left
    // edge), both lines reach the row's right edge, and the first line stays one line: a longer status takes a smaller font (12 down to 8).
    const float HINT_MIN = 8f;

    static void Hints(UIEditProfileViewComponent v)
    {
        var kb = v.KbHintTextMeshProUGUI;
        var px = v.PixelHintTextMeshProUGUI;
        var tip = v.AvatarTipImage;
        var row = kb != null ? kb.rectTransform.parent?.TryCast<RectTransform>() : null;
        if (row == null || px == null || tip == null || px.rectTransform.parent?.Pointer != row.Pointer || tip.rectTransform.parent?.Pointer != row.Pointer)
            return;
        // absolute values from the prefab's own rectangles: the same every show (the text's left edge never moves)
        var k = kb.rectTransform;
        float left = k.localPosition.x + k.rect.xMin, right = row.rect.xMax - 2f;
        var t = tip.rectTransform;
        float dx = left - (t.localPosition.x + t.rect.xMax);
        if (Mathf.Abs(dx) > 0.01f)
            t.anchoredPosition = new Vector2(t.anchoredPosition.x + dx, t.anchoredPosition.y);
        foreach (var r in new[] { k, px.rectTransform })
        {
            float w = right - (r.localPosition.x + r.rect.xMin), grow = w - r.rect.width;
            if (grow > 0.01f && Mathf.Abs(r.anchorMin.x - r.anchorMax.x) < 0.001f)
            {
                r.sizeDelta = new Vector2(r.sizeDelta.x + grow, r.sizeDelta.y);
                if (r.pivot.x > 0.001f)                  // the left edge stays (the prefab's pivot is 0 there)
                    r.anchoredPosition = new Vector2(r.anchoredPosition.x + grow * r.pivot.x, r.anchoredPosition.y);
            }
        }
        if (!kb.enableAutoSizing)
        {
            float size = kb.fontSize;
            kb.enableWordWrapping = false;
            kb.fontSizeMax = size;
            kb.fontSizeMin = Mathf.Min(HINT_MIN, size);
            kb.enableAutoSizing = true;
        }
    }

    // LiveCheck "profhints": the hint lines in the client's language again after the languages were tried
    internal static void TextsAgain()
    {
        try
        {
            var v = window != null && !window.IsDisposed ? window.View : null;
            if (v != null)
                Texts(v);
        }
        catch (Exception) { }
    }

    // LiveCheck "profhints": every text the first hint line shows (the hint, the status lines) in the current language
    internal static string[] HintLines() => new[]
    {
        KbText(), Lang.F("The picture is {0} x {1} pixels: at most 4096 x 4096.", "Картинка {0} x {1} пикс.: не больше 4096 x 4096.", 5000, 3000),
        Lang.L("The picture could not be read (PNG or JPG)."), Lang.L("The file is too big (over 10 MB).", "Файл слишком большой (больше 10 МБ)."),
        Lang.L("The picture is larger than 4096 x 4096 pixels.", "Картинка больше 4096 x 4096 пикс."),
        Lang.L("The avatar could not be saved: the game server did not answer.", "Аватар не сохранён: сервер игры не ответил."),
        Lang.F("Avatar saved: {0} x {1}", "Аватар сохранён: {0} x {1}", 4096, 4096), Lang.L("Please wait…"),
    };

    static string KbText() => Lang.L("Max. file size: 10 MB", "Макс. размер файла: 10 МБ");

    static void Texts(UIEditProfileViewComponent v)
    {
        if (v.KbHintTextMeshProUGUI != null && Time.unscaledTime >= statusUntil)
            v.KbHintTextMeshProUGUI.text = KbText();
        if (v.PixelHintTextMeshProUGUI != null)
            v.PixelHintTextMeshProUGUI.text = Lang.L("Resolution: up to 4096 x 4096 pixels", "Разрешение: до 4096 x 4096 пикс.");
        var tips = ProfileData.AvatarTips;                // the "?" tooltip: "- JPG or GIF only", "- No larger than 15KB", the 115 x 125 line ...
        if (tips != null && tips.Count >= 6)
        {
            tips[0] = "- " + Lang.L("PNG or JPG", "PNG или JPG");
            tips[1] = "- " + Lang.L("No larger than 10 MB", "Не больше 10 МБ");
            tips[2] = "- " + Lang.L("Up to 4096 x 4096 pixels, shown at 115 x 125", "До 4096 x 4096 пикс., в досье 115 x 125");
            tips[5] = "- " + Lang.L("Large pictures are scaled down automatically", "Большие картинки уменьшаются сами");
        }
    }

    // ------------------------------------------------------------ U1: "Browse" for the avatar
    static bool Browse(string __0)
    {
        if (__0 != "avatar")
            return true;                                  // other pictures (the old clan window's): the client's own way
        Pick();
        return false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner, hInstance;
        public string lpstrFilter, lpstrCustomFilter;
        public int nMaxCustFilter, nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir, lpstrTitle;
        public int Flags;
        public short nFileOffset, nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData, lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved, FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetOpenFileNameW(ref OpenFileName ofn);

    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();

    static void Pick()
    {
        if (picking || sending)
            return;
        picking = true;
        IntPtr owner = IntPtr.Zero;
        try
        {
            owner = GetActiveWindow();
            if (owner == IntPtr.Zero)
                owner = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        }
        catch (Exception) { }
        string title = Lang.L("Choose the avatar picture", "Выберите картинку для аватара");
        string filter = Lang.L("Pictures") + " (PNG, JPG)\0*.png;*.jpg;*.jpeg\0" + Lang.L("All files") + "\0*.*\0\0";
        // (2026-12-19 review) the thread's answers in words made here, on the game's thread: Lang reads Unity's clock and the client's
        // language through IL2CPP calls, and a thread of our own is not attached to IL2CPP (its GC does not know it)
        string tooBig = Lang.L("The file is too big (over 10 MB).", "Файл слишком большой (больше 10 МБ).");
        string unreadable = Lang.L("The picture could not be read (PNG or JPG).");
        var th = new Thread(() =>
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                buf = Marshal.AllocHGlobal(FILE_CHARS * 2);
                Marshal.Copy(new byte[FILE_CHARS * 2], 0, buf, FILE_CHARS * 2);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf<OpenFileName>(), hwndOwner = owner, lpstrFilter = filter, nFilterIndex = 1, lpstrFile = buf,
                    nMaxFile = FILE_CHARS, lpstrTitle = title,
                    Flags = 0x1000 | 0x800 | 0x8 | 0x80000,     // OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_EXPLORER
                };
                if (!GetOpenFileNameW(ref ofn))
                    return;                                   // cancelled
                string path = Marshal.PtrToStringUni(buf);
                if (string.IsNullOrEmpty(path))
                    return;
                if (new FileInfo(path).Length > FILE_MAX)
                {
                    pickError = tooBig;
                    return;
                }
                pickedName = Path.GetFileName(path);
                picked = File.ReadAllBytes(path);
            }
            catch (Exception e)
            {
                pickError = unreadable;
                Log?.LogWarning("pilot profile (file dialog): " + e.Message);
            }
            finally
            {
                if (buf != IntPtr.Zero)
                    Marshal.FreeHGlobal(buf);
                picking = false;
            }
        });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
    }

    // the picture's size from its PNG / JPEG header (as server/pilot_bio.py image_info), false when it cannot tell: a picture over 4096 x
    // 4096 is refused before LoadImage decodes the whole of it on the main thread (the 10 MB file limit does not bound that: a 30 KB PNG of
    // 16000 x 16000 pixels is 1 GB once decoded; 2026-12-19 review)
    static bool HeaderSize(byte[] d, out int w, out int h)
    {
        w = h = 0;
        try
        {
            if (d.Length >= 24 && d[0] == 0x89 && d[1] == 'P' && d[2] == 'N' && d[3] == 'G' && d[12] == 'I' && d[13] == 'H' && d[14] == 'D' && d[15] == 'R')
            {
                w = (int)Math.Min(int.MaxValue, (uint)(d[16] << 24 | d[17] << 16 | d[18] << 8 | d[19]));
                h = (int)Math.Min(int.MaxValue, (uint)(d[20] << 24 | d[21] << 16 | d[22] << 8 | d[23]));
                return true;
            }
            if (d.Length >= 4 && d[0] == 0xFF && d[1] == 0xD8)
            {
                int o = 2;
                while (o + 9 < d.Length)
                {
                    if (d[o] != 0xFF) { o++; continue; }
                    int m = d[o + 1];
                    if (m == 0xFF) { o++; continue; }
                    if (m == 0x01 || m == 0xD8 || (m >= 0xD0 && m <= 0xD7)) { o += 2; continue; }
                    if (m == 0xD9 || m == 0xDA)
                        return false;                         // end / start of scan before any frame header
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
                    {
                        h = d[o + 5] << 8 | d[o + 6];
                        w = d[o + 7] << 8 | d[o + 8];
                        return true;
                    }
                    o += 2 + (d[o + 2] << 8 | d[o + 3]);
                }
            }
        }
        catch (IndexOutOfRangeException) { }
        return false;
    }

    // the display copy: the middle of the picture in the dossier's 115 : 125 frame, halved on the graphics card while it stays at least
    // 230 x 250 (a smooth result from a 4K picture), then exactly 230 x 250 -> PNG; size: the picture's own size (0 x 0: not PNG / JPG)
    static byte[] Display(byte[] file, out int w, out int h)
    {
        w = h = 0;
        if (HeaderSize(file, out int hw, out int hh) && (hw > SIDE_MAX || hh > SIDE_MAX))
        {
            w = hw;                                       // refused before LoadImage decodes it (HeaderSize)
            h = hh;
            return null;
        }
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        RenderTexture rt = null;
        Texture2D result = null;
        try
        {
            if (!ImageConversion.LoadImage(src, file, false) || src.width < 2 || src.height < 2)
                return null;
            w = src.width;
            h = src.height;
            if (w > SIDE_MAX || h > SIDE_MAX)
                return null;
            float aspect = (float)DISPLAY_W / DISPLAY_H;
            float cw = Mathf.Min(w, h * aspect), ch = Mathf.Min(h, w / aspect);      // the cut: the frame's shape from the middle
            float sx = cw / w, sy = ch / h;
            int curW = Mathf.Max(DISPLAY_W, Mathf.RoundToInt(cw)), curH = Mathf.Max(DISPLAY_H, Mathf.RoundToInt(ch));
            src.filterMode = FilterMode.Bilinear;
            rt = RenderTexture.GetTemporary(curW, curH, 0, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt, new Vector2(sx, sy), new Vector2((1 - sx) / 2, (1 - sy) / 2));
            while (curW / 2 >= DISPLAY_W && curH / 2 >= DISPLAY_H)
            {
                var half = RenderTexture.GetTemporary(curW / 2, curH / 2, 0, RenderTextureFormat.ARGB32);
                half.filterMode = FilterMode.Bilinear;
                Graphics.Blit(rt, half);
                RenderTexture.ReleaseTemporary(rt);
                rt = half;
                curW /= 2;
                curH /= 2;
            }
            if (curW != DISPLAY_W || curH != DISPLAY_H)
            {
                var fin = RenderTexture.GetTemporary(DISPLAY_W, DISPLAY_H, 0, RenderTextureFormat.ARGB32);
                fin.filterMode = FilterMode.Bilinear;
                Graphics.Blit(rt, fin);
                RenderTexture.ReleaseTemporary(rt);
                rt = fin;
            }
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            result = new Texture2D(DISPLAY_W, DISPLAY_H, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, DISPLAY_W, DISPLAY_H), 0, 0);
            result.Apply();
            RenderTexture.active = before;
            return ImageConversion.EncodeToPNG(result);
        }
        finally
        {
            if (rt != null)
                RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(src);
            if (result != null)
                UnityEngine.Object.Destroy(result);
        }
    }

    static void Upload(byte[] file, string name)
    {
        byte[] png = null;
        int w = 0, h = 0;
        try { png = Display(file, out w, out h); }
        catch (Exception e) { Log?.LogWarning("pilot profile (picture): " + e.Message); }
        if (png == null)
        {
            Status(w > SIDE_MAX || h > SIDE_MAX
                ? Lang.F("The picture is {0} x {1} pixels: at most 4096 x 4096.", "Картинка {0} x {1} пикс.: не больше 4096 x 4096.", w, h)
                : Lang.L("The picture could not be read (PNG or JPG)."), false);
            return;
        }
        Log?.LogInfo($"pilot profile: avatar {name} {w}x{h}, {file.Length} bytes -> {DISPLAY_W}x{DISPLAY_H}");
        // uid: whose avatar it is. An extra client (multi-client) runs this plugin with the same panel channel, and without its hero's id the
        // server wrote its picture into the server's own player's save (2026-12-19 review; panel_channel.avatar_owner)
        long uid = 0;
        try { uid = Hero.UserId; }
        catch (Exception) { }
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["file"] = Convert.ToBase64String(file), ["png"] = Convert.ToBase64String(png), ["name"] = name ?? "", ["uid"] = uid,
        });
        sending = true;
        Status(Lang.L("Please wait…"), true, 30f);
        Task.Run(async () =>
        {
            try
            {
                var (port, key) = GateTokens.Channel();
                if (port == 0 || key == null)
                {
                    replied = "{\"done\":false,\"offline\":true}";
                    return;
                }
                using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/avatar");
                req.Headers.Add("X-Anahtar", key);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using var res = await http.SendAsync(req).ConfigureAwait(false);
                replied = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                Log?.LogWarning("pilot profile (upload): " + e.Message);
                replied = "{\"done\":false,\"offline\":true}";
            }
            finally
            {
                sending = false;
            }
        });
    }

    static void Replied(string text, string name)
    {
        try
        {
            using var d = JsonDocument.Parse(text);
            var r = d.RootElement;
            if (r.TryGetProperty("done", out var done) && done.ValueKind == JsonValueKind.True)
            {
                int w = 0, h = 0;
                if (r.TryGetProperty("avatar", out var a) && a.ValueKind == JsonValueKind.Object)
                {
                    if (a.TryGetProperty("width", out var x) && x.ValueKind == JsonValueKind.Number) w = x.GetInt32();
                    if (a.TryGetProperty("height", out var y) && y.ValueKind == JsonValueKind.Number) h = y.GetInt32();
                }
                ForgetHero();
                Init.UploadHelper?.DownloadImage("avatar", null, null, true);      // the client's own refresh after an upload
                try
                {
                    var v = window != null && !window.IsDisposed ? window.View : null;
                    if (v?.AvatarInputTMPInputField != null)
                        v.AvatarInputTMPInputField.text = name ?? "";
                }
                catch (Exception) { }
                Status(Lang.F("Avatar saved: {0} x {1}", "Аватар сохранён: {0} x {1}", w, h), true);
                Log?.LogInfo($"pilot profile: avatar saved {w}x{h}");
                return;
            }
            string err = r.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            Status(err == "file_size" ? Lang.L("The file is too big (over 10 MB).", "Файл слишком большой (больше 10 МБ).")
                : err == "pixels" ? Lang.L("The picture is larger than 4096 x 4096 pixels.", "Картинка больше 4096 x 4096 пикс.")
                : err == "kind" || err == "display" ? Lang.L("The picture could not be read (PNG or JPG).")
                : Lang.L("The avatar could not be saved: the game server did not answer.", "Аватар не сохранён: сервер игры не ответил."), false);
            Log?.LogInfo("pilot profile: avatar refused: " + (err ?? text));
        }
        catch (Exception ex)
        {
            Log?.LogWarning("pilot profile (reply): " + ex.Message);
            Status(Lang.L("The avatar could not be saved: the game server did not answer.", "Аватар не сохранён: сервер игры не ответил."), false);
        }
    }

    // the result in the hint line under the avatar field (the window has no other status line), then the hint again
    static void Status(string text, bool ok, float sec = 6f)
    {
        status = text;
        statusOk = ok;
        statusUntil = Time.unscaledTime + sec;
        ShowStatus();
    }

    static Color? kbColor;                              // the hint line's own colour, back when the status is gone

    static void ShowStatus()
    {
        try
        {
            var t = window != null && !window.IsDisposed ? window.View?.KbHintTextMeshProUGUI : null;
            if (t == null)
                return;
            bool on = status != null && Time.unscaledTime < statusUntil;
            if (on && kbColor == null)
                kbColor = t.color;
            t.text = on ? status : KbText();
            if (on)
                t.color = statusOk ? new Color(0.55f, 0.95f, 0.6f) : new Color(1f, 0.5f, 0.45f);
            else if (kbColor != null)
                t.color = kbColor.Value;
            if (!on)
                status = null;
        }
        catch (Exception) { }
    }

    static string lastName;

    // LiveCheck "profile" with "avatar": a picture uploaded the way a picked file is (no file dialog)
    internal static void TestUpload(string path)
    {
        try
        {
            lastName = Path.GetFileName(path);
            Upload(File.ReadAllBytes(path), lastName);
        }
        catch (Exception e)
        {
            Log?.LogWarning("pilot profile (test upload): " + e.Message);
        }
    }

    void Update()
    {
        var file = picked;
        if (file != null)
        {
            picked = null;
            lastName = pickedName;
            Upload(file, lastName);
        }
        var err = pickError;
        if (err != null)
        {
            pickError = null;
            Status(err, false);
        }
        var r = replied;
        if (r != null)
        {
            replied = null;
            Replied(r, lastName);
        }
        if (status != null && Time.unscaledTime >= statusUntil)
            ShowStatus();
        if (flagWant != null && Time.unscaledTime >= flagNext)
            FlagRetry();
    }

    void LateUpdate()
    {
        var w = window;
        if (w == null)
            return;
        try
        {
            if (w.IsDisposed || !w.IsOpen)
            {
                window = null;
                return;
            }
            if (header == null || header.Pointer != laidOut)
                return;
            Keep();
        }
        catch (Exception)
        {
            window = null;
        }
    }

    // LiveCheck
    internal static string Report()
    {
        try
        {
            var v = window != null && !window.IsDisposed ? window.View : null;
            if (v == null)
                return "edit window closed; host " + Settings.DownloadImageHost;
            var parts = new List<string>();
            foreach (var r in rows ?? Array.Empty<RectTransform>())
                parts.Add($"{r.name} {(r.gameObject.activeInHierarchy ? "on" : "off")} y={r.anchoredPosition.y:0.#} h={r.sizeDelta.y:0.#}");
            static string Dd(string name, TMP_Dropdown d) => d == null ? name + " none"
                : $"{name} value {d.value}/{d.options?.Count ?? 0} '{d.captionText?.text}'{(d.placeholder != null && d.placeholder.enabled ? " (unset)" : "")}";
            var data = ProfileData.EditInternalPilotData;
            var ui = body?.parent?.parent?.TryCast<RectTransform>();
            return $"header {header?.sizeDelta.y:0.#}, body {body?.sizeDelta.y:0.#}, window at {ui?.anchoredPosition.y:0.#}; " + string.Join("; ", parts) +
                   $"; {Dd("day", v.DayDpTMPDropdown)}, {Dd("month", v.MonthDpTMPDropdown)}, {Dd("year", v.YearDpTMPDropdown)}, " +
                   $"{Dd("gender", v.GenderDpTMPDropdown)}, {Dd("country", v.CountryDpTMPDropdown)}; profile data '{data?.Country}' '{data?.Sex}' " +
                   $"{data?.Day}.{data?.Month}.{data?.Year} city '{data?.City}'" +
                   $"; kb '{v.KbHintTextMeshProUGUI?.text}', px '{v.PixelHintTextMeshProUGUI?.text}', host {Settings.DownloadImageHost}";
        }
        catch (Exception e)
        {
            return "report error " + e.Message.Split('\n')[0];
        }
    }
}
