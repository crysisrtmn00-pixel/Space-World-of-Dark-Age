// LiveCheck parts of the 2026-12-18 round (the in-game check after the merge; only when named, like every part since 2026-11-27).
// The round's other parts live with their fixes: clanlist (ClanWindow.cs), astral (AstralBounty.cs), disasm (Disassembly.cs), gg "spin"
// (GateTwelve.cs), achv (the achievement pictures asked from the atlas), profile (PilotProfile.cs: the dossier, EDIT PROFILE, "avatar").
// These use only the client's own classes and LiveCheck's helpers, so they compile without the other branches:
//   deluxe    the Monthly Deluxe window (VIP-набор месяца, bought with the euro jackpot): its state (pass, claimable, timer, the days by
//             state), the buy view's price label, tip and note, its buttons; "buy": "1" presses Buy like a player (the client's payment
//             button: the server opens the shop on the package), "confirm": "1" then buys it there (Buy, the confirmation's OK) and opens
//             the window again; "claim": "1" presses the day's Claim button (only while it is usable); "extend": "1" (a pass runs)
//             presses the plugin's Extend button under Claim instead of Buy (same path: the shop on the package, "confirm" buys it);
//             the report gives the Extend button's state, label, font size and place in the body (gap to Claim, room to the bottom)
//   achvtab   the pilot dossier's ACHIEVEMENTS as drawn: the overview's newest / nearly icons and every visible picture of the window
//             without a sprite (Unity draws those as white squares); "cats": the left list's categories opened one after another ("0,1"),
//             their items' icons (the achv part of the achievements fix asks the atlas for every picture instead)
//   profedit  the dossier's profile page (country, city, age, gender, interests, contact; the avatar's picture size) and the Edit Profile
//             window from its button: which rows show, the dropdowns and inputs, the avatar hints; "set": "1" fills the rows ("city",
//             "interests", "contact", "gender", "country", "day", "month", "year" as option indexes) and presses Save, then the dossier again
//             (the profile part of the dossier fix reports the plugin's own state and uploads an "avatar")
//   chatnick  a pilot's name in the chat clicked: a UI click at the name's screen point (event system raycast, pointer down / up / click
//             like the input module; nothing moves the real cursor) and one at the avatar's; the chat input after each (the name expected
//             once at its end as "<name>, ", caret at the end), the player menu closed again, the input and the Windows clipboard put
//             back ("how": "name,head"; "who": a text of the name). "twice": "1" clicks the same place again without clearing the input
//             (no second copy expected); "real": "1" also clicks with the real cursor (WinInput: the cursor is moved onto the name and put
//             back, the button messages go to the game's window; only while nobody used the computer for 60 s, else that click is
//             skipped): for a fix that reads Unity's mouse instead of the UI events; "send": a text added to the input after the clicks and
//             sent with the input's own submit (the client's send path), then "wait" s and the chat's last lines (the bot's answer)
//   chatlog   the chat window's last "count" messages (channel, sender, text): what bots wrote (whispers after a fight)
//   fight     the nearest alien named "name" (default Devourer) selected like a click ("click": "0": the target the hero has already,
//             e.g. from the server's ShipSelectRequest; a click needs the alien on screen), "laser": "1" the Ctrl key's attack (the client's
//             KeyBoardExecuteEvent.ActivateLaser), then "rounds" x "every" s its HP / shield as the client holds them (bars, change since
//             the start), the hit numbers on screen (zero / miss counted) and a screenshot; every unit with that name at the start and the
//             end; "stop": "1" Ctrl again at the end. Each round also lists the target's particle effects as the client holds them
//             (ParticleEffectComponentSystem.GetParticleEffectFromUnitByUnitID: effect id, prefab, the size its renderers cover next to the
//             model's): a shielded alien's Insta-Shield bubble is 84 'shield_instant' (p_devourer 2026-12-19: the server sends "0|n|ISH|<id>"
//             with the absorbed hits; 16 'invincibility' is VisualModifier INVINCIBILITY's ring)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Round1218(HashSet<string> only)
    {
        if (only.Contains("deluxe"))
            Deluxe1218();
        if (only.Contains("achvtab"))                    // not "achv" / "profile": those are the achievements and dossier fixes' own parts
            AchvTab1218();
        if (only.Contains("profedit"))
            ProfEdit1218();
        if (only.Contains("chatlog"))
            steps.Add(() => { R18.ChatLog((int)ArgF("count", 12)); return 1f; });
        if (only.Contains("chatnick"))
            ChatNick1218();
        if (only.Contains("fight"))
            Fight1218();
    }

    // ------------------------------------------------------------------ deluxe: the Monthly Deluxe window and its euro price
    [HideFromIl2Cpp]
    void Deluxe1218()
    {
        bool buy = Arg("buy", "0") == "1", confirm = Arg("confirm", "0") == "1", claim = Arg("claim", "0") == "1";
        bool extend = Arg("extend", "0") == "1";        // (2026-12-19) the plugin's Extend button under Claim instead of Buy (a pass runs)
        steps.Add(() => { CloseOthers(); MenuClick(WindowId.WindowIDMonthlyDeluxe); return 5f; });
        steps.Add(() => { if (!IsOpen(WindowId.WindowIDMonthlyDeluxe)) MenuClick(WindowId.WindowIDMonthlyDeluxe); return 3f; });
        steps.Add(() => { R18.DeluxeReport("opened"); Texts("deluxe", R18.DeluxeView()?.UITransform); Shot("deluxe_window"); return 1f; });
        if (buy || extend)
        {
            steps.Add(() =>                              // the client's own payment button (the server answers by opening the shop on the package)
            {
                var v = R18.DeluxeView();
                var b = extend ? MonthlyDeluxePrice.ExtendButton(v) : v?.BuyButton;
                Log?.LogInfo(extend ? $"live check: deluxe: Extend {R18.Btn(b)} {R18.ExtendPlace(v)}" : $"live check: deluxe: Buy {R18.Btn(b)}");
                if (b != null && b.gameObject.activeInHierarchy && b.interactable)
                    b.onClick.Invoke();
                return 8f;
            });
            steps.Add(() => { Log?.LogInfo($"live check: deluxe: shop open {IsOpen(WindowId.WindowIDShop)}"); ShopReport("deluxe"); Shot("deluxe_shop"); return 1f; });
            if (confirm)                                 // bought in the shop like a player: Buy, the confirmation, its OK
            {
                steps.Add(() => { Window<UIShop>(WindowId.WindowIDShop)?.View?.RightBuyBtnButton?.onClick.Invoke(); return 2f; });
                steps.Add(() =>
                {
                    var ok = Window<UIShop>(WindowId.WindowIDShop)?.View?.TipsOkButtonButton;
                    var box = ok == null ? null : ok.transform.parent != null && ok.transform.parent.parent != null ? ok.transform.parent.parent : ok.transform.parent;
                    Log?.LogInfo($"live check: deluxe: shop confirmation shown {(ok != null && ok.gameObject.activeInHierarchy)}");
                    Texts("deluxe shop confirmation", box);
                    Shot("deluxe_confirm");
                    return 0.5f;
                });
                steps.Add(() => { Window<UIShop>(WindowId.WindowIDShop)?.View?.TipsOkButtonButton?.onClick.Invoke(); return 5f; });
                steps.Add(() => { ShopReport("deluxe bought"); Shot("deluxe_bought"); return 1f; });
            }
            steps.Add(() => { if (IsOpen(WindowId.WindowIDShop)) MenuClick(WindowId.WindowIDShop); return 3f; });
            steps.Add(() => { if (!IsOpen(WindowId.WindowIDMonthlyDeluxe)) MenuClick(WindowId.WindowIDMonthlyDeluxe); return 5f; });
            steps.Add(() => { R18.DeluxeReport("after the purchase"); Texts("deluxe after", R18.DeluxeView()?.UITransform); Shot("deluxe_after_buy"); return 1f; });
        }
        if (claim)
        {
            steps.Add(() =>
            {
                var c = R18.DeluxeView()?.ClaimButton;
                Log?.LogInfo($"live check: deluxe: Claim {R18.Btn(c)}");
                if (c != null && c.gameObject.activeInHierarchy && c.interactable)
                    c.onClick.Invoke();
                return 4f;
            });
            steps.Add(() => { R18.DeluxeReport("after the claim"); Shot("deluxe_claimed"); return 1f; });
        }
        steps.Add(() => { if (IsOpen(WindowId.WindowIDMonthlyDeluxe)) MenuClick(WindowId.WindowIDMonthlyDeluxe); return 3f; });
    }

    // ------------------------------------------------------------------ achvtab: the dossier's achievements without white squares
    [HideFromIl2Cpp]
    void AchvTab1218()
    {
        var cats = new List<int>();
        foreach (var s in Arg("cats", "0").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(s.Trim(), out int k) && k >= 0)
                cats.Add(k);
        bool opened = false;
        steps.Add(() => { CloseOthers(); opened = R18.OpenSheet(); return 6f; });
        steps.Add(() =>
        {
            var b = R18.Sheet()?.View?.AchievementsButton;
            Log?.LogInfo($"live check: achvtab: dossier open {IsOpen(WindowId.WindowIDPilotSheet)}, ACHIEVEMENTS button {R18.Btn(b)}");
            b?.onClick.Invoke();
            return 4f;
        });
        steps.Add(() =>                                  // the overview (the user's screenshot: ДОСТИЖЕНИЯ > Обзор)
        {
            var s = R18.Sheet();
            var root = s?.View?.OverviewRootImage;
            if (s != null && (root == null || !root.gameObject.activeInHierarchy))
            {
                UIPilotSheetSystem.SwitchToOverview(s);
                Log?.LogInfo("live check: achvtab: overview switched on (SwitchToOverview)");
            }
            return 3f;
        });
        steps.Add(() => { R18.AchvReport("overview"); R18.WhiteScan("achvtab overview", R18.Sheet()?.View?.UITransform); Shot("achvtab_overview"); return 1f; });
        foreach (int k in cats)
        {
            int kk = k;
            steps.Add(() => { R18.AchvCategory(kk); return 3f; });
            steps.Add(() => { R18.AchvReport("category " + kk); R18.WhiteScan("achvtab category " + kk, R18.Sheet()?.View?.UITransform); Shot("achvtab_cat" + kk); return 1f; });
        }
        steps.Add(() => { R18.CloseSheet(opened); return 3f; });
    }

    // ------------------------------------------------------------------ profedit: the dossier's profile fields and the Edit Profile window
    [HideFromIl2Cpp]
    void ProfEdit1218()
    {
        bool set = Arg("set", "0") == "1";
        bool opened = false;
        steps.Add(() => { CloseOthers(); opened = R18.OpenSheet(); return 6f; });
        steps.Add(() => { R18.Sheet()?.View?.ProfileButton?.onClick.Invoke(); return 3f; });
        steps.Add(() => { R18.SheetReport("dossier"); Texts("profedit dossier", R18.Sheet()?.View?.ProfilePanelImage?.transform); Shot("profedit_dossier"); return 1f; });
        steps.Add(() =>
        {
            var b = R18.Sheet()?.View?.EditProfileBtnButton;
            Log?.LogInfo($"live check: profedit: edit button {R18.Btn(b)}");
            b?.onClick.Invoke();
            return 4f;
        });
        steps.Add(() => { R18.EditReport("opened"); Texts("profedit edit window", R18.Edit()?.View?.UITransform); Shot("profedit_edit"); return 1f; });
        if (set)
        {
            steps.Add(() =>
            {
                R18.EditFill(Arg("city", "Live check city"), Arg("interests", "Live check interests"), Arg("contact", "Live check contact"),
                             (int)ArgF("gender", 1), (int)ArgF("country", 1), (int)ArgF("day", 4), (int)ArgF("month", 5), (int)ArgF("year", 20));
                return 1.5f;
            });
            steps.Add(() =>
            {
                R18.EditReport("filled");
                Shot("profedit_edit_filled");
                var b = R18.Edit()?.View?.SaveBtnButton;
                Log?.LogInfo($"live check: profedit: Save {R18.Btn(b)}");
                b?.onClick.Invoke();
                return 4f;
            });
            steps.Add(() => { R18.EditReport("after Save"); Shot("profedit_saved"); return 0.5f; });
            steps.Add(() => { R18.CloseEdit(); return 2f; });
            steps.Add(() => { R18.CloseSheet(true); return 3f; });                       // the dossier again, as the player opens it
            steps.Add(() => { R18.OpenSheet(); return 6f; });
            steps.Add(() => { R18.Sheet()?.View?.ProfileButton?.onClick.Invoke(); return 3f; });
            steps.Add(() => { R18.SheetReport("dossier after Save"); Texts("profedit dossier after", R18.Sheet()?.View?.ProfilePanelImage?.transform); Shot("profedit_dossier_after"); return 1f; });
        }
        steps.Add(() => { R18.CloseEdit(); return 2f; });
        steps.Add(() => { R18.CloseSheet(opened); return 3f; });
    }

    // ------------------------------------------------------------------ chatnick: a name in the chat clicked, the chat input after it
    [HideFromIl2Cpp]
    void ChatNick1218()
    {
        string who = Arg("who", ""), send = Arg("send");
        bool twice = Arg("twice", "0") == "1", real = Arg("real", "0") == "1";
        float wait = Math.Max(1f, ArgF("wait", 10f));
        string keepInput = null, keepClip = null;
        bool clipRead = false, opened = false;
        steps.Add(() =>
        {
            var c = R18.Chat();
            if (c == null || !c.IsOpen)
            {
                MenuClick(WindowId.WindowIDChat);
                opened = true;
            }
            return opened ? 3f : 0.5f;
        });
        steps.Add(() =>
        {
            var f = R18.Chat()?.View?.SendAreaTMPInputField;
            keepInput = f != null ? f.text : null;
            keepClip = R18.Board.Read(out clipRead);
            Log?.LogInfo($"live check: chatnick: chat open {R18.Chat()?.IsOpen}, input '{keepInput}', clipboard read {clipRead}; real input: " +
                         $"nobody at the computer for {WinInput.Idle():0} s, {WinInput.State()}");
            R18.ChatLog(8);
            return 0.5f;
        });
        foreach (var raw in Arg("how", "name,head").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string how = raw.Trim();
            ChatNickClick(how, who, false, true, "");
            if (twice)
                ChatNickClick(how, who, false, false, " again");
            if (real)
            {
                ChatNickClick(how, who, true, true, " real");
                if (twice)
                    ChatNickClick(how, who, true, false, " real again");
            }
        }
        if (send != null)                                // the input as the clicks left it + the text, sent the client's way (its submit)
        {
            steps.Add(() =>
            {
                var f = R18.Chat()?.View?.SendAreaTMPInputField;
                if (f == null)
                {
                    Log?.LogWarning("live check: chatnick: no chat input to send from");
                    return 0.5f;
                }
                string text = (f.text ?? "") + send;
                f.text = text;
                f.onSubmit?.Invoke(text);
                Log?.LogInfo($"live check: chatnick: sent '{text}' with the input's submit; input now '{f.text}'; waiting {wait:0} s for answers");
                return wait;
            });
            steps.Add(() => { R18.ChatLog(12); Shot("chatnick_sent"); return 0.5f; });
        }
        steps.Add(() =>
        {
            R18.SetInput(keepInput ?? "");
            bool back = clipRead && R18.Board.Write(keepClip ?? "");
            Log?.LogInfo($"live check: chatnick: input put back '{keepInput}', clipboard put back {back}");
            if (opened)
                MenuClick(WindowId.WindowIDChat);
            return 1f;
        });
    }

    // one click on the name ("name") or the avatar ("head") of the newest shown message of another pilot: a UI click through the event
    // system, or (real) the real cursor put on that point and the button messages to the game's window (WinInput; skipped when the cursor
    // may not be moved: someone used the computer within 60 s and the game is not in front); "clear": the input emptied first
    [HideFromIl2Cpp]
    void ChatNickClick(string how, string who, bool real, bool clear, string label)
    {
        string name = null, tag = how + label;
        Vector2? at = null;
        bool moved = false;
        steps.Add(() =>
        {
            if (clear)
                R18.SetInput("");
            string head = R18.ChatTarget(how, who, out at, out name);
            if (at == null)
            {
                Log?.LogWarning($"live check: chatnick {tag}: {head}");
                return 0.5f;
            }
            if (!real)
            {
                Log?.LogInfo($"live check: chatnick {tag}: {head}; " + R18.ClickAt(at.Value, how));
                return 1.5f;
            }
            string front = WinInput.Front();
            string mv = WinInput.Move(at.Value);
            moved = mv.Contains("cursor moved");
            Log?.LogInfo($"live check: chatnick {tag}: {head}; window {front}; {mv}" + (moved ? "" : " -> NOT clicked (the real cursor may not be moved now)"));
            return 0.25f;
        });
        if (real)
        {
            steps.Add(() => { if (moved) WinInput.Button(true); return 0.12f; });
            steps.Add(() => { if (moved) Log?.LogInfo($"live check: chatnick {tag}: " + WinInput.Button(false)); return 1.2f; });
        }
        steps.Add(() =>
        {
            string back = real ? "; " + WinInput.RestoreCursor() : "";
            Log?.LogInfo($"live check: chatnick {tag}: after the click {R18.InputState()}; {R18.Expect(name)}; clipboard '{Clip(R18.Board.Read(out _))}'{back}");
            Shot("chatnick_" + tag.Replace(' ', '_'));
            R18.CloseMenu();
            return 1f;
        });
    }

    // ------------------------------------------------------------------ fight: an alien attacked, its HP / shield as the client holds them
    [HideFromIl2Cpp]
    void Fight1218()
    {
        string name = Arg("name", "Devourer"), tag = Arg("tag", "fight");
        int rounds = Math.Max(1, (int)ArgF("rounds", 6));
        float every = Math.Max(0.2f, ArgF("every", 2f));
        bool laser = Arg("laser", "1") == "1", stop = Arg("stop", "1") == "1", click = Arg("click", "1") == "1";
        long hp0 = -1, sh0 = -1, target = 0;
        steps.Add(() =>
        {
            CloseOthers();
            Log?.LogInfo($"live check: fight {tag}: " + R18.Units(name));
            if (click)
                ClickNpc(name, ArgF("frac", 0.3f));
            else
                Log?.LogInfo($"live check: fight {tag}: no click, the hero's target {TargetText()}");
            return 2f;
        });
        steps.Add(() =>
        {
            TargetReport("fight " + tag);
            var u = SelectedShip();
            target = u != null ? u.Id : 0;
            (hp0, sh0) = R18.HpShield(u);
            Bars($"fight {tag} start", u);
            Log?.LogInfo($"live check: fight {tag}: " + R18.NumbersOnScreen());
            Log?.LogInfo($"live check: fight {tag}: " + R18.Effects(u));
            Shot($"fight_{tag}_selected");
            return 0.5f;
        });
        if (laser)
            steps.Add(() => { new KeyBoardExecuteEvent().ActivateLaser(); Log?.LogInfo($"live check: fight {tag}: Ctrl (KeyBoardExecuteEvent.ActivateLaser) on {TargetText()}"); return 1f; });
        for (int i = 1; i <= rounds; i++)
        {
            int k = i;
            steps.Add(() =>
            {
                var u = SelectedShip();
                var (hp, sh) = R18.HpShield(u);
                Log?.LogInfo($"live check: fight {tag} {k}/{rounds}: target {TargetText()} (started on {target}), HP {hp} shield {sh}; since the start " +
                             $"HP {(hp0 >= 0 && hp >= 0 ? hp - hp0 : 0):+#;-#;0} shield {(sh0 >= 0 && sh >= 0 ? sh - sh0 : 0):+#;-#;0}; {R18.NumbersOnScreen()}");
                Bars($"fight {tag} {k}", u);
                Log?.LogInfo($"live check: fight {tag} {k}/{rounds}: " + R18.Effects(u));
                Shot($"fight_{tag}_{k:00}");
                return every;
            });
        }
        if (laser && stop)
            steps.Add(() => { new KeyBoardExecuteEvent().ActivateLaser(); Log?.LogInfo($"live check: fight {tag}: Ctrl again (stop)"); return 1f; });
        steps.Add(() => { Log?.LogInfo($"live check: fight {tag} end: " + R18.Units(name)); TargetReport("fight " + tag + " end"); return 0.5f; });
    }

    // ------------------------------------------------------------------ the parts' reports (static: no IL2CPP side)
    static class R18
    {
        internal static UIMonthlyDeluxeViewComponent DeluxeView() => Window<UIMonthlyDeluxe>(WindowId.WindowIDMonthlyDeluxe)?.View;

        internal static UIPilotSheet Sheet() => Window<UIPilotSheet>(WindowId.WindowIDPilotSheet);

        internal static UIEditProfile Edit() => Window<UIEditProfile>(WindowId.WindowIDEditProfile);

        internal static UIChat Chat() => Window<UIChat>(WindowId.WindowIDChat);

        internal static string Btn(UnityEngine.UI.Button b) =>
            b == null ? "none" : b.gameObject.activeInHierarchy ? (b.interactable ? "usable" : "grey") : "hidden";

        static string T(TMPro.TMP_Text t) => t == null ? "-" : t.gameObject.activeInHierarchy ? "'" + Clip(t.text) + "'" : "(hidden '" + Clip(t.text) + "')";

        static string PathOf(Transform t, int max = 4)
        {
            if (t == null)
                return "-";
            string p = t.name;
            var q = t.parent;
            for (int i = 0; i < max && q != null; i++, q = q.parent)
                p = q.name + "/" + p;
            return p;
        }

        // the window's state as the client holds it (MonthlyDeluxeComponent: HasPass / Claimable / Timer / the days) and what it shows
        internal static void DeluxeReport(string when)
        {
            var w = Window<UIMonthlyDeluxe>(WindowId.WindowIDMonthlyDeluxe);
            if (w == null)
            {
                Log?.LogWarning($"live check: deluxe {when}: no window entity");
                return;
            }
            var c = w.MonthlyDeluxeComponent;
            var v = w.View;
            var states = new Dictionary<string, int>();
            var first = new List<string>();
            var last = new List<string>();
            int today = -1, n = c?.Rewards != null ? c.Rewards.Count : -1;
            for (int i = 0; i < n; i++)
            {
                var r = c.Rewards[i];
                string st = r?.State ?? "-";
                states[st] = states.TryGetValue(st, out int x) ? x + 1 : 1;
                if (r != null && r.State == MonthlyDeluxeVo.Today)
                    today = i;
                string row = $"{i}:{r?.LootId} x{r?.Amount} {st}";
                if (i < 3)
                    first.Add(row);
                else if (i >= n - 2)
                    last.Add(row);
            }
            var parts = new List<string>();
            foreach (var kv in states)
                parts.Add(kv.Key + " " + kv.Value);
            Log?.LogInfo($"live check: deluxe {when}: open {w.IsOpen}, pass {c?.HasPass}, claimable {c?.Claimable}, timer {c?.Timer}, days {n} " +
                         $"({string.Join(", ", parts)}; today {today}) first [{string.Join(" | ", first)}] last [{string.Join(" | ", last)}]; " +
                         $"buy {Btn(v?.BuyButton)} label {T(v?.BuyLabelTextMeshProUGUI)}, tip {T(v?.ButTipTextMeshProUGUI)}, note {T(v?.NoteTextMeshProUGUI)}; " +
                         $"claim {Btn(v?.ClaimButton)} label {T(v?.ClaimLabelTextMeshProUGUI)}; time tip {T(v?.TimeTipTextMeshProUGUI)} time {T(v?.TimeTextMeshProUGUI)}; " +
                         $"tiles {(v?.ListContentGridLayoutGroup != null ? v.ListContentGridLayoutGroup.transform.childCount : -1)}; " +
                         $"extend {ExtendState(v)}");
        }

        // (2026-12-19) the plugin's Extend button (MonthlyDeluxe.cs): shown, usable, its label and its place
        internal static string ExtendState(UIMonthlyDeluxeViewComponent v)
        {
            var b = MonthlyDeluxePrice.ExtendButton(v);
            if (b == null)
                return "none";
            var t = b.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            return $"{Btn(b)} label {T(t)} (font {(t != null ? t.fontSize : 0f):0.#}) {ExtendPlace(v)}";
        }

        // where the Extend button is in the window body (screen-independent: the body's own units): its rect, the gap to Claim above
        // it, the room left to the body's bottom edge, and whether it overlaps Claim / the note text
        internal static string ExtendPlace(UIMonthlyDeluxeViewComponent v)
        {
            var b = MonthlyDeluxePrice.ExtendButton(v);
            var claim = v?.ClaimButton;
            var body = claim != null && claim.transform.parent != null ? claim.transform.parent.parent : null;
            if (b == null || claim == null || body == null)
                return "(no place)";
            var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);   // filled by Unity (an IL2CPP array)
            Rect R(Component x)
            {
                x.GetComponent<RectTransform>().GetWorldCorners(corners);
                Vector3 a = body.InverseTransformPoint(corners[0]), z = body.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(Math.Min(a.x, z.x), Math.Min(a.y, z.y), Math.Max(a.x, z.x), Math.Max(a.y, z.y));
            }
            Rect e = R(b), c = R(claim);
            var br = body.GetComponent<RectTransform>().rect;
            string note = v.NoteTextMeshProUGUI != null && v.NoteTextMeshProUGUI.gameObject.activeInHierarchy
                ? (R(v.NoteTextMeshProUGUI).Overlaps(e) ? "overlaps the note" : "clear of the note") : "no note";
            return $"at x {e.xMin:0}..{e.xMax:0} y {e.yMin:0}..{e.yMax:0} in the body ({br.width:0} x {br.height:0}, y {br.yMin:0}..{br.yMax:0}); " +
                   $"{c.yMin - e.yMax:0.#} under Claim (y {c.yMin:0}..{c.yMax:0}), {e.yMin - br.yMin:0.#} above the body's bottom; " +
                   $"{(c.Overlaps(e) ? "OVERLAPS Claim" : "clear of Claim")}, {note}";
        }

        // ---- the dossier (UIPilotSheet): opened from its menu icon when it has one (the window system's ShowWindow is the fallback)
        internal static bool OpenSheet()
        {
            if (IsOpen(WindowId.WindowIDPilotSheet))
                return false;                            // already open: left open at the end
            var mc = Window<UIMainCenterNew>(WindowId.WindowIDMainCenterNew);
            string item = null;
            if (mc?.WindowIdToConstants != null && mc.WindowIdToConstants.TryGetValue(WindowId.WindowIDPilotSheet, out item) && item != null)
                MenuClick(WindowId.WindowIDPilotSheet);
            else
            {
                Log?.LogInfo("live check: the dossier has no menu icon: opened through the window system");
                Show(WindowId.WindowIDPilotSheet);
            }
            return true;
        }

        internal static void CloseSheet(bool opened)
        {
            if (!opened || !IsOpen(WindowId.WindowIDPilotSheet))
                return;
            var mc = Window<UIMainCenterNew>(WindowId.WindowIDMainCenterNew);
            string item = null;
            if (mc?.WindowIdToConstants != null && mc.WindowIdToConstants.TryGetValue(WindowId.WindowIDPilotSheet, out item) && item != null)
                MenuClick(WindowId.WindowIDPilotSheet);
            if (IsOpen(WindowId.WindowIDPilotSheet))
                UIComponentSystem.CloseWindow(UI(), WindowId.WindowIDPilotSheet);
        }

        internal static void CloseEdit()
        {
            var e = Edit();
            if (e == null || !e.IsOpen)
                return;
            var b = e.View?.CloseButton;
            if (b != null && b.gameObject.activeInHierarchy)
                b.onClick.Invoke();
            if (IsOpen(WindowId.WindowIDEditProfile))
                UIComponentSystem.CloseWindow(UI(), WindowId.WindowIDEditProfile);
        }

        // an achievement icon item: its pictures (sprite names; NONE = no sprite: a white square) and its first text
        static string Item(GameObject go, ref int white, ref int all)
        {
            if (go == null)
                return "null";
            var pics = new List<string>();
            foreach (var img in go.GetComponentsInChildren<UnityEngine.UI.Image>(false))
            {
                if (img == null || !img.isActiveAndEnabled || img.color.a < 0.05f)
                    continue;
                var sp = img.overrideSprite;
                all++;
                if (sp == null)
                    white++;
                if (pics.Count < 3)
                    pics.Add(img.name + "=" + (sp != null ? sp.name : "NONE"));
            }
            string text = "";
            foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(false))
                if (t != null && !string.IsNullOrWhiteSpace(t.text))
                {
                    text = " '" + Clip(t.text) + "'";
                    break;
                }
            return $"{go.name}{(go.activeInHierarchy ? "" : "(off)")}{text} [{string.Join(", ", pics)}]";
        }

        static string Items(Il2CppSystem.Collections.Generic.List<GameObject> list, int max, out int white, out int all)
        {
            white = all = 0;
            if (list == null)
                return "no list";
            var rows = new List<string>();
            int shown = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var go = list[i];
                if (go == null || !go.activeInHierarchy)
                    continue;
                shown++;
                string r = Item(go, ref white, ref all);
                if (rows.Count < max)
                    rows.Add(r);
            }
            return $"{shown} shown of {list.Count}: {string.Join(" | ", rows)}";
        }

        internal static void AchvReport(string when)
        {
            var s = Sheet();
            var v = s?.View;
            if (v == null)
            {
                Log?.LogWarning($"live check: achvtab {when}: no dossier window");
                return;
            }
            bool On(Component c) => c != null && c.gameObject.activeInHierarchy;
            string newest = Items(s.UI_NewestIconItem_List, 10, out int w1, out int a1);
            string nearly = Items(s.UI_NearlyIconItem_List, 10, out int w2, out int a2);
            string items = Items(s.UI_AchievementItem_List, 12, out int w3, out int a3);
            Log?.LogInfo($"live check: achvtab {when}: page '{s.CurClickCategory}', achievements panel {On(v.AchievementsPanelImage)}, overview {On(v.OverviewRootImage)}, " +
                         $"points {T(v.AchievementPointsCountTextMeshProUGUI)}, title {T(v.MyAchievementTitleTextMeshProUGUI)}, progress {T(v.TotalAchievementProgressTextMeshProUGUI)}; " +
                         $"icons without a sprite (white squares): newest {w1} of {a1}, nearly {w2} of {a2}, list {w3} of {a3}");
            Log?.LogInfo($"live check: achvtab {when}: newest {newest}");
            Log?.LogInfo($"live check: achvtab {when}: nearly {nearly}");
            Log?.LogInfo($"live check: achvtab {when}: list {items}");
        }

        // the left list's category k clicked like a player (its Button, else its Toggle, else a pointer click)
        internal static void AchvCategory(int k)
        {
            var s = Sheet();
            var list = s?.UI_OptionItem_List;
            var shown = new List<GameObject>();
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null && list[i].activeInHierarchy)
                        shown.Add(list[i]);
            if (k >= shown.Count)
            {
                Log?.LogWarning($"live check: achvtab: category {k}: only {shown.Count} categories shown");
                return;
            }
            var go = shown[k];
            string label = "";
            foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(false))
                if (t != null && !string.IsNullOrWhiteSpace(t.text))
                {
                    label = Clip(t.text);
                    break;
                }
            var b = go.GetComponentInChildren<UnityEngine.UI.Button>(false);
            var tg = b == null ? go.GetComponentInChildren<UnityEngine.UI.Toggle>(false) : null;
            if (b != null)
                b.onClick.Invoke();
            else if (tg != null)
            {
                tg.isOn = true;
                tg.onValueChanged.Invoke(true);
            }
            else
                UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Log?.LogInfo($"live check: achvtab: category {k} '{label}' ({go.name}) clicked by {(b != null ? "button " + b.name : tg != null ? "toggle " + tg.name : "pointer")}; page now '{s.CurClickCategory}'");
        }

        // every visible picture under root that Unity draws white: an Image without a sprite, a RawImage without a texture
        internal static void WhiteScan(string label, Transform root)
        {
            if (root == null)
            {
                Log?.LogWarning($"live check: {label}: white scan: no window");
                return;
            }
            var rows = new List<string>();
            int n = 0, pics = 0;
            foreach (var g in root.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
            {
                if (g == null || !g.isActiveAndEnabled || g.color.a < 0.05f || g.TryCast<TMPro.TMP_Text>() != null)
                    continue;
                var img = g.TryCast<UnityEngine.UI.Image>();
                var raw = img == null ? g.TryCast<UnityEngine.UI.RawImage>() : null;
                if (img == null && raw == null)
                    continue;
                pics++;
                bool white = img != null ? img.overrideSprite == null : raw.texture == null;
                if (!white)
                    continue;
                n++;
                var rt = g.rectTransform;
                if (rows.Count < 20)
                    rows.Add(FormattableString.Invariant($"{PathOf(g.transform)} {rt.rect.width:0}x{rt.rect.height:0} colour {g.color.r:0.##},{g.color.g:0.##},{g.color.b:0.##},{g.color.a:0.##}"));
            }
            Log?.LogInfo($"live check: {label}: {n} of {pics} visible pictures drawn white (no sprite / texture){(rows.Count > 0 ? ": " + string.Join(" | ", rows) : "")}");
        }

        // ---- profile
        internal static void SheetReport(string when)
        {
            var s = Sheet();
            var v = s?.View;
            if (v == null)
            {
                Log?.LogWarning($"live check: profedit {when}: no dossier window");
                return;
            }
            string Pic(UnityEngine.UI.Image i)
            {
                if (i == null)
                    return "-";
                var sp = i.overrideSprite;
                var tex = sp != null ? sp.texture : null;
                return (sp != null ? sp.name : "NONE") + (tex != null ? $" {tex.width}x{tex.height}" : "") + $" shown {i.isActiveAndEnabled}" +
                       FormattableString.Invariant($" rect {i.rectTransform.rect.width:0}x{i.rectTransform.rect.height:0}");
            }
            Log?.LogInfo($"live check: profedit {when}: name {T(v.NameTextMeshProUGUI)}; info {T(v.PlayerInfoTitleTextMeshProUGUI)}: " +
                         $"{T(v.CountryTitleTextMeshProUGUI)} {T(v.CountryDescTextMeshProUGUI)} | {T(v.CityTitleTextMeshProUGUI)} {T(v.CityDescTextMeshProUGUI)} | " +
                         $"{T(v.AgeTitleTextMeshProUGUI)} {T(v.AgeDescTextMeshProUGUI)} | {T(v.GenderTitleTextMeshProUGUI)} {T(v.GenderDescTextMeshProUGUI)} | " +
                         $"{T(v.InterestsTitleTextMeshProUGUI)} {T(v.InterestsDescTextMeshProUGUI)} | {T(v.ContactTitleTextMeshProUGUI)} {T(v.ContactDescTextMeshProUGUI)}; " +
                         $"flag {Pic(v.FlagImageImage)}; avatar {Pic(v.HeadIconImage)}; achievement head {Pic(v.AchievementHeadImageImage)}; edit button {Btn(v.EditProfileBtnButton)}");
            var d = ProfileData.EditInternalPilotData;
            if (d != null)
                Log?.LogInfo($"live check: profedit {when}: the client's edit data: name '{d.Name}', country '{d.Country}', city '{d.City}', sex '{d.Sex}', " +
                             $"interest '{d.Interest}', contact '{d.Contact}', day {d.Day} month {d.Month} year {d.Year} age {d.Age}, status '{Clip(d.Status)}'");
        }

        static string Row(TMPro.TMP_Text title) => title == null ? "-" : $"{(title.gameObject.activeInHierarchy ? "shown" : "HIDDEN")} '{Clip(title.text)}'";

        static string Dd(TMPro.TMP_Dropdown d) => d == null ? "-" :
            $"{(d.gameObject.activeInHierarchy ? "" : "(hidden) ")}{(d.interactable ? "" : "(grey) ")}value {d.value} of {(d.options != null ? d.options.Count : -1)} '{(d.captionText != null ? Clip(d.captionText.text) : "-")}'";

        static string In(TMPro.TMP_InputField f) => f == null ? "-" :
            $"{(f.gameObject.activeInHierarchy ? "" : "(hidden) ")}{(f.interactable && !f.readOnly ? "" : "(read only) ")}'{Clip(f.text)}'";

        internal static void EditReport(string when)
        {
            var e = Edit();
            var v = e?.View;
            if (v == null)
            {
                Log?.LogWarning($"live check: profedit {when}: no Edit Profile window");
                return;
            }
            var rt = v.UITransform != null ? v.UITransform.TryCast<RectTransform>() : null;
            Log?.LogInfo($"live check: profedit edit {when}: open {e.IsOpen}, size {(rt != null ? FormattableString.Invariant($"{rt.rect.width:0}x{rt.rect.height:0}") : "-")}; " +
                         $"name {Row(v.PilotNameTitleTextMeshProUGUI)} {In(v.PilotNameInputTMPInputField)}; birth {Row(v.DateOfBirthTitleTextMeshProUGUI)} day {Dd(v.DayDpTMPDropdown)} " +
                         $"month {Dd(v.MonthDpTMPDropdown)} year {Dd(v.YearDpTMPDropdown)}; gender {Row(v.GenderTitleTextMeshProUGUI)} {Dd(v.GenderDpTMPDropdown)}; " +
                         $"country {Row(v.CountryTitleTextMeshProUGUI)} {Dd(v.CountryDpTMPDropdown)}; city {Row(v.CityTitleTextMeshProUGUI)} {In(v.CityInputTMPInputField)}; " +
                         $"interests {Row(v.InterestsTitleTextMeshProUGUI)} {In(v.InterestsInputTMPInputField)}; contact {Row(v.ContactTitleTextMeshProUGUI)} {In(v.ContactInputTMPInputField)}; " +
                         $"avatar {Row(v.AvatarTitleTextMeshProUGUI)} {In(v.AvatarInputTMPInputField)} browse {Btn(v.BrowseBtnButton)}, hints {T(v.KbHintTextMeshProUGUI)} {T(v.PixelHintTextMeshProUGUI)}; " +
                         $"save {Btn(v.SaveBtnButton)}");
            var d = ProfileData.EditInternalPilotData;
            if (d != null)
                Log?.LogInfo($"live check: profedit edit {when}: the client's edit data: country '{d.Country}', city '{d.City}', sex '{d.Sex}', interest '{d.Interest}', " +
                             $"contact '{d.Contact}', day {d.Day} month {d.Month} year {d.Year} age {d.Age}");
        }

        // the rows filled the way a player does: dropdown values (their onValueChanged), input texts and their end of editing
        internal static void EditFill(string city, string interests, string contact, int gender, int country, int day, int month, int year)
        {
            var v = Edit()?.View;
            if (v == null)
            {
                Log?.LogWarning("live check: profedit: no Edit Profile window to fill");
                return;
            }
            var done = new List<string>();
            void Pick(string what, TMPro.TMP_Dropdown d, int i)
            {
                if (d == null || d.options == null || d.options.Count == 0)
                {
                    done.Add(what + " -");
                    return;
                }
                d.value = Math.Max(0, Math.Min(i, d.options.Count - 1));
                done.Add($"{what} {d.value} '{(d.captionText != null ? Clip(d.captionText.text) : "")}'");
            }
            void Type(string what, TMPro.TMP_InputField f, string s)
            {
                if (f == null)
                {
                    done.Add(what + " -");
                    return;
                }
                f.text = s;
                f.onEndEdit?.Invoke(s);
                done.Add($"{what} '{f.text}'");
            }
            Pick("gender", v.GenderDpTMPDropdown, gender);
            Pick("country", v.CountryDpTMPDropdown, country);
            Pick("year", v.YearDpTMPDropdown, year);
            Pick("month", v.MonthDpTMPDropdown, month);
            Pick("day", v.DayDpTMPDropdown, day);
            Type("city", v.CityInputTMPInputField, city);
            Type("interests", v.InterestsInputTMPInputField, interests);
            Type("contact", v.ContactInputTMPInputField, contact);
            Log?.LogInfo("live check: profedit: filled " + string.Join(", ", done));
        }

        // ---- chat
        internal static void SetInput(string s)
        {
            var f = Chat()?.View?.SendAreaTMPInputField;
            if (f != null)
                f.text = s ?? "";
        }

        internal static string InputState()
        {
            var v = Chat()?.View;
            var f = v?.SendAreaTMPInputField;
            var m = v?.MenuDropdownTMPDropdown;
            return f == null ? "no chat input" :
                $"input '{f.text}' (caret {f.caretPosition}, focused {f.isFocused}), player menu {(m == null ? "-" : m.IsExpanded ? "open" : m.gameObject.activeInHierarchy ? "shown" : "closed")}";
        }

        internal static void CloseMenu()
        {
            var m = Chat()?.View?.MenuDropdownTMPDropdown;
            if (m != null && m.IsExpanded)
                m.Hide();
        }

        // the last messages the chat window shows (DisplayMessages: what its list draws, the channels together)
        internal static void ChatLog(int count)
        {
            var c = Chat();
            var list = c?.DisplayMessages;
            if (list == null)
            {
                Log?.LogWarning("live check: chatlog: no chat window data");
                return;
            }
            int from = Math.Max(0, list.Count - Math.Max(1, count));
            var rows = new List<string>();
            for (int i = from; i < list.Count; i++)
            {
                var dm = list[i];
                var m = dm?.Message;
                if (m == null)
                    continue;
                string ch = "";
                try
                {
                    ch = dm.Room != null ? UIChatSystem.GetChannelDisplayName(dm.Room) : "";
                }
                catch (Exception)
                {
                }
                rows.Add($"#{m.Sequence} {ch} {(m.User != null ? m.User.Username : "?")}{(string.IsNullOrEmpty(m.WhisperType) || m.WhisperType == ChatMessageVo.WhisperTypeNone ? "" : " (whisper " + m.WhisperType + ")")}: {m.Message}");
            }
            Log?.LogInfo($"live check: chatlog: {list.Count} messages shown, the last {rows.Count}:");
            foreach (var r in rows)
                Log?.LogInfo("live check: chatlog: " + (r.Length > 400 ? r.Substring(0, 400) + " ..." : r));
        }

        // a UI click at a screen point the way the input module delivers a real one: an event system raycast, then pointer down, up and
        // click on what is hit (nothing moves the real cursor)
        internal static string ClickAt(Vector2 pos, string label)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
                return label + ": no event system";
            var data = new UnityEngine.EventSystems.PointerEventData(es);
            data.position = pos;
            data.pressPosition = pos;
            data.button = UnityEngine.EventSystems.PointerEventData.InputButton.Left;
            data.clickCount = 1;
            data.clickTime = Time.unscaledTime;
            data.eligibleForClick = true;
            var results = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, results);
            if (results.Count == 0)
                return FormattableString.Invariant($"{label}: nothing at {pos.x:0},{pos.y:0}");
            var hit = results[0];
            var go = hit.gameObject;
            data.pointerCurrentRaycast = hit;
            data.pointerPressRaycast = hit;
            var down = UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
            data.pointerPress = down;
            data.rawPointerPress = go;
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
            var click = UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            return FormattableString.Invariant($"{label}: click at {pos.x:0},{pos.y:0} hit '{PathOf(go != null ? go.transform : null)}' ({results.Count} hits), ") +
                   $"down -> {(down != null ? down.name : "none")}, click -> {(click != null ? click.name : "none")}";
        }

        static Vector2 ToScreen(Transform t, Vector3 world)
        {
            var canvas = t.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            return RectTransformUtility.WorldToScreenPoint(cam, world);
        }

        // the newest shown message of another pilot ("who": a text of the name), then a click on its name in the text (how "name": the
        // name's link, else its letters) or on its avatar (how "head")
        // how close the input is to what the click should make: the name once, at its end as "<name>, ", the caret behind it
        internal static string Expect(string name)
        {
            var f = Chat()?.View?.SendAreaTMPInputField;
            if (f == null || string.IsNullOrEmpty(name))
                return "no check (no chat input or no name clicked)";
            string t = f.text ?? "";
            int n = 0;
            for (int i = t.IndexOf(name, StringComparison.Ordinal); i >= 0; i = t.IndexOf(name, i + name.Length, StringComparison.Ordinal))
                n++;
            return $"name '{name}' {n}x in the input, ends with '{name}, ' {t.EndsWith(name + ", ", StringComparison.Ordinal)}, " +
                   $"caret at the end {f.caretPosition >= t.Length}";
        }

        // the screen point (Unity's pixels) of the name ("name": its link, else its letters in the row's text) or of the avatar button
        // ("head") of the newest shown message of another pilot ("who": a text of the name); the text says what was found
        internal static string ChatTarget(string how, string who, out Vector2? at, out string name)
        {
            at = null;
            name = null;
            var c = Chat();
            var lv = c?.View?.MessageListLoopListView;
            var items = lv?.ItemList;
            var list = c?.DisplayMessages;
            if (items == null || list == null)
                return "no chat list";
            LoopListViewItem cell = null;
            ChatMessageVo msg = null;
            int seen = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it == null || !it.gameObject.activeInHierarchy)
                    continue;
                int idx = UIChatSystem.GetMessageIndex(c, it.ItemIndex);
                if (idx < 0 || idx >= list.Count)
                    continue;
                var m = list[idx]?.Message;
                var u = m?.User;
                if (u == null || string.IsNullOrEmpty(u.Username) || u.IsSystem() || UIChatSystem.IsSelfMessage(m))
                    continue;
                if (who.Length > 0 && u.Username.IndexOf(who, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                seen++;
                if (cell == null || it.ItemIndex > cell.ItemIndex)
                {
                    cell = it;
                    msg = m;
                }
            }
            if (cell == null)
                return $"no shown message of another pilot{(who.Length > 0 ? " named like '" + who + "'" : "")} ({items.Count} rows shown)";
            name = msg.User.Username;
            string head = $"message {cell.ItemIndex} of '{name}' ({seen} candidates): '{Clip(msg.Message)}'; ";
            if (how == "head")
            {
                UnityEngine.UI.Button best = null;
                foreach (var b in cell.GetComponentsInChildren<UnityEngine.UI.Button>(false))
                    if (b != null && (best == null || b.name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0))
                        best = b;
                if (best == null)
                    return head + "no avatar button in the row";
                var rt = best.transform.TryCast<RectTransform>();
                if (rt == null)
                    return head + $"avatar button {best.name} without a RectTransform";
                var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
                rt.GetWorldCorners(corners);
                var mid = (corners[0] + corners[2]) / 2f;
                at = ToScreen(best.transform, mid);
                return head + FormattableString.Invariant($"avatar button {best.name} at {at.Value.x:0},{at.Value.y:0}");
            }
            // the name in the message text: its link (the client's usernameClick| links) or its letters
            foreach (var t in cell.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (t == null || string.IsNullOrEmpty(t.text))
                    continue;
                t.ForceMeshUpdate(false, false);
                var ti = t.textInfo;
                int first = -1, len = 0;
                string link = null;
                for (int i = 0; ti != null && i < ti.linkCount; i++)
                {
                    var li = ti.linkInfo[i];
                    string id = li.GetLinkID() ?? "", lt = li.GetLinkText() ?? "";
                    if (id.IndexOf(name, StringComparison.Ordinal) >= 0 || lt.IndexOf(name, StringComparison.Ordinal) >= 0)
                    {
                        first = li.linkTextfirstCharacterIndex;
                        len = li.linkTextLength;
                        link = id;
                        break;
                    }
                }
                if (first < 0)
                {
                    string parsed = t.GetParsedText() ?? "";
                    first = parsed.IndexOf(name, StringComparison.Ordinal);
                    len = name.Length;
                }
                if (first < 0 || ti == null || first >= ti.characterCount)
                    continue;
                int lastAt = Math.Min(ti.characterCount - 1, first + Math.Max(1, len) - 1);
                int mid = (first + lastAt) / 2;
                var ci = ti.characterInfo[mid];
                var local = (ci.bottomLeft + ci.topRight) / 2f;
                var world = t.transform.TransformPoint(local);
                at = ToScreen(t.transform, world);
                return head + $"text {t.name} '{Clip(t.text)}', {(link != null ? "link '" + link + "'" : "no link: its letters")} chars {first}-{lastAt} " +
                       FormattableString.Invariant($"at {at.Value.x:0},{at.Value.y:0}");
            }
            return head + "the name is not in a text of the row";
        }

        // ---- fight
        internal static (long, long) HpShield(Unit u)
        {
            var n = u?.GetComponent<NumericComponent>();
            if (n == null)
                return (-1, -1);
            return (NumericComponentSystem.GetAsLong(n, 10011), NumericComponentSystem.GetAsLong(n, 10051));
        }

        // the unit's particle effects as the client holds them (ParticleEffectComponent of the zone scene, by unit id): effect id
        // (84 the Insta-Shield bubble, 16 VisualModifier INVINCIBILITY's ring ...), prefab, the ground size its renderers cover (x by z),
        // next to the size of the unit's own model
        internal static string Effects(Unit u)
        {
            if (u == null)
                return "effects: no target";
            try
            {
                var zone = Game.ZoneScene;
                var pc = zone != null ? zone.GetComponent<ParticleEffectComponent>() : null;
                var list = pc != null ? ParticleEffectComponentSystem.GetParticleEffectFromUnitByUnitID(pc, u.Id) : null;
                var parts = new List<string>();
                int n = list != null ? list.Count : 0;
                for (int i = 0; i < n; i++)
                {
                    var e = list[i];
                    if (e == null)
                        continue;
                    string path = e.Config != null && e.Config.EffectPath != null ? e.Config.EffectPath : e.Name;
                    parts.Add($"{e.EffectID} '{path}' {Size(e.Go)}" + (e.Go != null && !e.Go.activeInHierarchy ? " (hidden)" : ""));
                }
                return $"effects on {u.Id} (model {Size(u.GameObject)}): " + (parts.Count > 0 ? string.Join(" | ", parts) : "none");
            }
            catch (Exception x)
            {
                return "effects: " + x.GetType().Name + " " + x.Message;
            }
        }

        static string Size(GameObject go)
        {
            if (go == null)
                return "-";
            bool any = false;
            Bounds b = default;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                    continue;
                if (!any)
                    b = r.bounds;
                else
                    b.Encapsulate(r.bounds);
                any = true;
            }
            return any ? FormattableString.Invariant($"{b.size.x:0}x{b.size.z:0}") : "no renderer";
        }

        // every unit the client has whose shown name has the text: id, HP / shield as held, distance from the hero
        internal static string Units(string name)
        {
            var zone = Game.ZoneScene;
            var uc = zone != null ? UnitHelper.GetUnitComponentFromZoneScene(zone) : null;
            var npcs = uc != null ? UnitComponentSystem.GetNPCDict(uc) : null;
            var hero = MyUnit();
            Vector3 hp = hero != null && hero.GameObject != null ? hero.GameObject.transform.position : Vector3.zero;
            var rows = new List<string>();
            int n = 0;
            if (npcs != null)
                foreach (var kv in npcs)
                {
                    var u = kv.Value;
                    var sc = u?.GetComponent<ShipComponent>();
                    string un = sc != null && sc.Info != null && sc.Info.Username != null ? sc.Info.Username.Value : null;
                    if (un == null || un.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    n++;
                    var (h, s) = HpShield(u);
                    var num = u.GetComponent<NumericComponent>();
                    long hm = num != null ? NumericComponentSystem.GetAsLong(num, 10021) : -1, sm = num != null ? NumericComponentSystem.GetAsLong(num, 10061) : -1;
                    float d = u.GameObject != null ? (u.GameObject.transform.position - hp).magnitude : -1f;
                    if (rows.Count < 8)
                        rows.Add(FormattableString.Invariant($"{u.Id} '{un}' HP {h}/{hm} shield {s}/{sm} at {d:0.#}"));
                }
            return $"{n} units named like '{name}': {string.Join(" | ", rows)}";
        }

        // the hit numbers on screen now (texts outside the windows that are a number or the client's "miss" word)
        internal static string NumbersOnScreen()
        {
            string miss = null;
            try
            {
                miss = LocalizationManager.GetTextById("shot_miss");
            }
            catch (Exception)
            {
            }
            var seen = new List<string>();
            int n = 0, misses = 0, zeros = 0;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<TMPro.TMP_Text>())
            {
                if (t == null || !t.isActiveAndEnabled)
                    continue;
                string s = (t.text ?? "").Trim();
                if (s.Length == 0 || s.Length > 16)
                    continue;
                bool isMiss = (!string.IsNullOrEmpty(miss) && miss != "shot_miss" && s == miss) || s.Equals("MISS", StringComparison.OrdinalIgnoreCase) ||
                              s.Equals("MISS!", StringComparison.OrdinalIgnoreCase);
                bool number = System.Text.RegularExpressions.Regex.IsMatch(s, @"^[-+]?\d[\d .,]*$");
                if (!isMiss && !number)
                    continue;
                bool window = false;
                for (var p = t.transform; p != null && !window; p = p.parent)
                    window = p.name == "WindowRoot";
                if (window)
                    continue;
                n++;
                if (isMiss)
                    misses++;
                else if (s.Trim('+', '-') == "0")
                    zeros++;
                if (seen.Count < 14)
                    seen.Add(s);
            }
            return $"{n} numbers on screen ({zeros} zero, {misses} miss) [{string.Join(", ", seen)}] (miss text '{miss}')";
        }

        // ---- the Windows clipboard (ChatCopyName copies a clicked name there: put back after the check)
        internal static class Board
        {
            [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr owner);
            [DllImport("user32.dll")] static extern bool CloseClipboard();
            [DllImport("user32.dll")] static extern bool EmptyClipboard();
            [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
            [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr mem);
            [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
            [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
            [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr mem);
            [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr mem);
            [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr mem);
            const uint CF_UNICODETEXT = 13, GMEM_MOVEABLE = 0x0002;

            static bool Open()
            {
                for (int i = 0; i < 5; i++)
                {
                    if (OpenClipboard(IntPtr.Zero))
                        return true;
                    System.Threading.Thread.Sleep(10);
                }
                return false;
            }

            // the clipboard's text (ok false: it could not be read, so it is not written back either)
            internal static string Read(out bool ok)
            {
                ok = false;
                if (!Open())
                    return null;
                try
                {
                    ok = true;
                    if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
                        return "";
                    IntPtr h = GetClipboardData(CF_UNICODETEXT);
                    if (h == IntPtr.Zero)
                        return "";
                    IntPtr p = GlobalLock(h);
                    try
                    {
                        return p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p) ?? "";
                    }
                    finally
                    {
                        GlobalUnlock(h);
                    }
                }
                finally
                {
                    CloseClipboard();
                }
            }

            internal static bool Write(string text)
            {
                if (!Open())
                    return false;
                try
                {
                    EmptyClipboard();
                    if (string.IsNullOrEmpty(text))
                        return true;
                    var bytes = (text.Length + 1) * 2;
                    IntPtr mem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes);
                    if (mem == IntPtr.Zero)
                        return false;
                    IntPtr p = GlobalLock(mem);
                    Marshal.Copy(text.ToCharArray(), 0, p, text.Length);
                    Marshal.WriteInt16(p, text.Length * 2, 0);
                    GlobalUnlock(mem);
                    if (SetClipboardData(CF_UNICODETEXT, mem) == IntPtr.Zero)
                    {
                        GlobalFree(mem);
                        return false;
                    }
                    return true;
                }
                finally
                {
                    CloseClipboard();
                }
            }
        }
    }
}
