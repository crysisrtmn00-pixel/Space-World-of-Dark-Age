// The Hermes Gate as the 12th gate of the client's Galaxy Gates window (user request 2026-11-27: "Добавь в игру 12 порт а не только в панели
// ... добавить двенадцатый порт в окно к другим 11"). The 1.1.119 client knows 11 gates:
//   * GalaxyGateComponentSystem.InitApplicationModesList: mode -> id (alpha 201 ... streuner 19) in GalaxyGateComponent.ApplicationModes;
//   * GalaxyGateBuilderModel: one GalaxyGateBuilderAssets (multiplier, probabilities, rewards) and one RelationData {GateId, Name, State,
//     Assets} per gate in RelationList; the window's toggle n selects RelationList[n] (UIGalaxyGatesSystem.OnClickGate -> SetGate);
//   * GetGateMaxPartsCount / GetGateTotalWaves: a switch up to id 19; GetGateVo: the gate's data from GalaxyGateComponent.Gates;
//   * the prefab's 11 toggles (_groupGate: gateBtn0 ... gateBtn10).
// This adds mode "hermes" = 20, 264 parts and 15 waves, a GateVo when the client has none, and a 12th toggle (a copy of gateBtn10) that
// selects gate 20 the way OnClickGate selects the others (SetGate, then the window's own Ref* methods with the gate's data). Live check
// 2026-11-28: a RelationData added to RelationList reached the client's list as a pointer (the interop passes this struct boxed), the window
// then read a pointer as the gate id; so no relation is added and the 12th toggle does not go through OnClickGate. The client has no part
// pictures for it: the door is the Hermes Gate picture (BepInEx/openorbit/gates/hermes.png, written by the panel), kept on
// while the gate is unfinished (the client turns an unfinished gate's door off and draws its parts) and appearing with the parts found
// (30% to 100%), and the space background the Hermes map's (backgrounds/hermes_gate.jpg); the part loader is skipped. The client still puts a pooled copy of _doorPre on
// the door for every part, which normally gets that part's picture: without one Unity drew each copy white (live 2026-11-28: 14 white
// rectangles hid the door), so the empty copies get a transparent picture (NoWhiteParts; the client gives them a part picture again when
// it reuses them for another gate). The server is told "GG12|1" (LegacyModule) and only then puts Hermes into the window's builder info
// (galaxy_gates.Gates.hidden).
// The generator like the other gates (user report 2026-12-18: "после первого нажатие кнопка стала серой", pilot level 17; 1.1.120
// disassembly): OnClickEnergy greys the energy button and its amount list until the event MaterializeEnableEnergyButton, which the
// client publishes after a spin reply without new parts (ParseOutputList) or, with new parts, once LoadGateImage has their pictures
// (HandleGateImageLoaded). The skipped loader never published it, so the button stayed grey after the first spin that found a part:
// NoPartImages gives it back (EnableEnergyBtn). SetGate keeps the shown gate's assets (multiplier, "apply on the next materialization")
// for the 11 ids it knows only, so Hermes showed and used the gate shown before it (x5 = Kuiper's): Select hands the window Hermes' own
// assets, SetMultiplierDataAt (a no-op for mode 20) gets them updated (Multiplier), and the log's "%GATE_NAME%" gets a name (GateName).
// The gate's name in the log (live check 2026-12-19: the part lines still read "Часть 93/телепорт" with no name): the line is
// PartOutputVo.ToStr, "log_entry_part" with %GATE_NAME% = the text "gate_name_" + GateVo.Name of the GateVo that ParseOutputList takes
// from GetGateVo. That GateVo is the client's own: ParseInitUserData makes a new one for every gate of the server's builder info (at
// Gates[id - 1]) and names it from RelationList only, which has no Hermes (and must not get one), so it asked for "gate_name_" (no
// text). Named() gives it the name "hermes" (GetGateVo for id 20, the builder info), so GateName is asked for "gate_name_hermes".
// The look (user request 2026-12-19, "поменяй название и поменяй скрин телепорта гермес ... что бы был и во вкладке гермес красный круг"):
// the gate's portal in space is the client's design 303 (a red ring), but its tooltip read "Этот телепорт переносит на GG Orb" (BuildInfo
// .GetToolTip: the client's "ttip_jumpgate" with %MAP% = PortalPattern.ToolTip of the design, "GG Orb" for 303, a design only Hermes uses):
// PortalTip says the Hermes Gate in the client's language. The door picture (BepInEx/openorbit/gates/hermes.png) is now that red ring,
// drawn from the client's own 2D portal sheet (portals_2d_assets_all.bundle, portal_303 frame effect_portal_040), and the space behind
// it is the dark left part of the Hermes map's background (SpaceCrop), without its planet, which read as the gate's picture.
// The energy button (review 2026-12-18): the client writes its label as a fixed English "Energy({0:N0} U.)" for all 12 gates
// (RefreshEnergyPrice: one button, one price for the window); EnergyLabel says it with the client's own Galaxy Gates texts, the price the
// way the Buy lives button shows its own ("Купить жизни (5,000 URI)" -> "Энергия (0 URI)").
using System;
using System.IO;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OpenOrbit;

public class GateTwelve : MonoBehaviour
{
    public GateTwelve(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const int ID = 20, PARTS = 264, WAVES = 15, INDEX = 11;
    const string MODE = "hermes";
    // the parts needed: the server's (the world's, World Editor) number from its "0|OO|GGPARTS|" line (GateParts.cs, 2026-12-20: the
    // window showed "406 / 264" with 999 set in the editor), 264 (the original game's) until the line comes
    static int Need => GateParts.Total(ID, PARTS);
    static GalaxyGateBuilderAssets assets;
    static Sprite door, space;
    static bool told;
    static int said;
    float next;

    internal static void Apply(Harmony h)
    {
        Type g = typeof(GalaxyGateComponentSystem), w = typeof(UIGalaxyGatesSystem);
        var modes = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.InitApplicationModesList));
        var model = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GalaxyGateBuilderModel));
        var parts = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GetGateMaxPartsCount));
        var waves = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GetGateTotalWaves));
        var vo = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GetGateVo));
        var info = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.ParseInitUserData));
        if (info != null)
            h.Patch(info, postfix: Y(nameof(Info)));
        var load = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.LoadGateImage));
        var remote = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.GetGateImageRemote));
        var btn = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.InitGateBtn));
        var click = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.OnClickGate));
        var doorM = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.RefDoorImage));
        Plugin.Find(modes, parts, waves, vo, btn, click, doorM);
        h.Patch(modes, postfix: Y(nameof(Modes)));
        h.Patch(parts, postfix: Y(nameof(Parts)));
        h.Patch(waves, postfix: Y(nameof(Waves)));
        h.Patch(vo, postfix: Y(nameof(Vo)));
        if (load != null)
            h.Patch(load, prefix: Y(nameof(NoPartImages)));
        if (remote != null)
            h.Patch(remote, prefix: Y(nameof(NoRemoteImage)));
        h.Patch(btn, postfix: Y(nameof(Buttons)));
        h.Patch(click, postfix: Y(nameof(Clicked)));
        h.Patch(doorM, prefix: Y(nameof(NoDoorParts)), postfix: Y(nameof(Door)));
        var mult = AccessTools.Method(g, nameof(GalaxyGateComponentSystem.SetMultiplierDataAt));
        if (mult != null)
            h.Patch(mult, postfix: Y(nameof(Multiplier)));
        var text = AccessTools.Method(typeof(LocalizationManager), nameof(LocalizationManager.GetTextById));
        if (text != null)
            h.Patch(text, postfix: Y(nameof(GateName)));
        var tip = AccessTools.Method(typeof(BuildInfo), nameof(BuildInfo.GetToolTip));
        if (tip != null)
            h.Patch(tip, postfix: Y(nameof(PortalTip)));
        var price = AccessTools.Method(w, nameof(UIGalaxyGatesSystem.RefreshEnergyPrice));
        if (price != null)
            h.Patch(price, postfix: Y(nameof(EnergyLabel)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(GateTwelve), name);

    static void Say(string s)
    {
        if (said++ < 40)
            Log?.LogInfo("gate 12: " + s);
    }

    // ---- the gate's data
    static void Modes(GalaxyGateComponent __0)
    {
        try
        {
            var d = __0?.ApplicationModes;
            if (d != null && !d.ContainsKey(MODE))
            {
                d.Add(MODE, ID);
                Say("mode hermes = 20 added");
            }
            // its data before the server's builder info comes (live 2026-11-28: the info filled only gates the client already had: 0/264)
            var gates = __0?.Gates;
            if (gates != null && !gates.ContainsKey(ID))
            {
                var v = new GateVo(0, Need, -1, -1, false, null, null);
                v.GateId = ID;
                v.Name = MODE;
                v.TotalWave = WAVES;
                gates[ID] = v;
                Say("gate data created before the builder info");
            }
            Tell();
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: modes: " + e.Message);
        }
    }

    // the server's builder info: its Hermes row into the gate's data (the client fills only the gates of its own list)
    static void Info(GalaxyGateComponent __0, net.bigpoint.darkorbit.com.module.GalaxyGateBuilderInfoCommand __1)
    {
        try
        {
            var rows = __1?.gates;
            if (rows == null || __0 == null)
                return;
            for (int i = 0; i < rows.Count; i++)
            {
                var m = rows[i];
                if (m == null || m.id != ID)
                    continue;
                var v = GalaxyGateComponentSystem.GetGateVo(__0, ID);
                if (v == null)
                    break;
                v.PartsCount = m.currPart;
                v.PartsTotal = Need;
                v.LivesLeft = m.livesLeft;
                v.LifePrice = m.lifePrice;
                v.FinishState = (int)m.state == 1;                       // galaxy_gates FINISHED
                v.CurrentWave = m.currWave;
                v.TotalWave = WAVES;
                Named(v);                                                // the client's new GateVo of this info has no name
                assets ??= new GalaxyGateBuilderAssets("&hermes=1");
                assets.SetMultiplierValue(m.multiplier);
                Say($"server info: parts {m.currPart}/{Need}, lives {m.livesLeft}, finished {(int)m.state == 1}, multiplier {m.multiplier}");
                break;
            }
            // the info ends with SetMode(alpha), which hands the window Alpha's assets: Hermes on show gets its own back
            if (__0.DisplayedGateID == ID)
            {
                Own(__0);
                if (!GateTokens.Gone(win) && win.View != null)
                {
                    UIGalaxyGatesSystem.RefMult(win, assets.GetMultiplierValue());
                    UIGalaxyGatesSystem.RefMultBtn(win, assets.GetMultiplierState());
                    // the counter of the gate on show from this info too (2026-12-21, "не обновляется части если они выпали": an info that
                    // comes while Hermes shows - a token's "Закрыть немедленно", a World Editor change - left the window's old count)
                    var vo = GalaxyGateComponentSystem.GetGateVo(__0, ID);
                    if (vo != null && win.IsOpen)
                    {
                        UIGalaxyGatesSystem.RefProgress(win, vo.PartsCount, Need, false);
                        UIGalaxyGatesSystem.RefJumpBtn(win, vo.FinishState);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: info: " + e.Message);
        }
    }

    static void Parts(int __0, ref int __result)
    {
        if (__0 == ID)
            __result = Need;
    }

    static void Waves(int __0, ref int __result)
    {
        if (__0 == ID)
            __result = WAVES;
    }

    static void Vo(GalaxyGateComponent __0, int __1, ref GateVo __result)
    {
        if (__1 != ID)
            return;
        try
        {
            if (__result != null)                       // the client's own (the builder info's): named here before any line reads it
            {
                Named(__result);
                return;
            }
            var gates = __0?.Gates;
            if (gates == null)
                return;
            if (!gates.TryGetValue(ID, out var v) || v == null)
            {
                v = new GateVo(0, Need, -1, -1, false, null, null);
                v.GateId = ID;
                v.Name = MODE;
                v.TotalWave = WAVES;
                gates[ID] = v;
                Say("gate data created");
            }
            __result = v;
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: data: " + e.Message);
        }
    }

    // the gate's name for the client's lines: "gate_name_" + GateVo.Name is the text of the log's part lines (PartOutputVo.ToStr), of the
    // duplicate part, finished gate and buy lives texts (GateVo.ShowName); the client names its GateVo from RelationList only
    // (ParseInitUserData), which has no Hermes
    static int namedSaid;

    static void Named(GateVo v)
    {
        if (v == null || !string.IsNullOrEmpty(v.Name))
            return;
        v.Name = MODE;                                  // GateVo.set_Name: the game's own store, with the GC's write barrier
        if (namedSaid++ < 3)
            Say("the client's gate data named 'hermes' (it names its gates from RelationList, which has no Hermes)");
    }

    static UIGalaxyGates win;                       // the window last seen (Buttons / Select)

    // the client has no part pictures of this gate: its door is drawn whole (Door); the part list still counts (live 2026-11-28: after a
    // spin the window stayed at 0 / 264, the client counts the parts when their pictures are loaded). __3: the call comes from the parts
    // command (window start), not from a spin reply (ParseOutputList); after a spin the loaded pictures are what gives the energy button back.
    // A 1 000 energy spin reached here only since 2026-12-21: ParseOutputList read its amount as -24 and never asked for the pictures
    // (GateParts.Output gives it 1000), so the counter stayed at the last opening's count ("21 / 999" with new parts in the log)
    static bool NoPartImages(GalaxyGateComponent __0, int __1, Il2CppSystem.Collections.Generic.List<short> __2, bool __3)
    {
        if (__1 != ID)
            return true;
        try
        {
            int n = __2 != null ? __2.Count : 0;
            var v = __0 != null ? GalaxyGateComponentSystem.GetGateVo(__0, ID) : null;
            if (v != null)
            {
                v.PartsCount = n;
                v.PartsTotal = Need;
                if (n >= Need)
                    v.FinishState = true;
            }
            if (!GateTokens.Gone(win) && __0 != null && __0.DisplayedGateID == ID && win.IsOpen)
            {
                UIGalaxyGatesSystem.RefProgress(win, n, Need, false);
                UIGalaxyGatesSystem.RefJumpBtn(win, n >= Need);
                if (v != null)
                    UIGalaxyGatesSystem.RefDoorImage(win, v);
            }
            if (!__3)
                EnergyBack();
            Say($"parts {n}/{Need}{(__3 ? "" : ", energy button back")}");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: parts: " + e.Message);
        }
        return false;
    }

    static bool NoRemoteImage(int __1) => __1 != ID;

    // ---- the window
    static void Buttons(UIGalaxyGates __0)
    {
        try
        {
            win = __0;
            var v = __0?.View;
            if (v == null)
                return;
            Transform root = v.GroupGateToggleGroup != null ? v.GroupGateToggleGroup.transform : null;
            var last = Find(root, "gateBtn10") ?? Find(v.UITransform, "gateBtn10");
            if (last == null)
            {
                Say("no gateBtn10 in the window");
                return;
            }
            if (last.parent.Find("gateBtn11") != null)
                return;
            var go = UnityEngine.Object.Instantiate(last.gameObject, last.parent);
            go.name = "gateBtn11";
            go.transform.SetSiblingIndex(last.GetSiblingIndex() + 1);
            string label = null;
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == null)
                    continue;
                label ??= Label(t.text);
                t.text = label;
            }
            var tg = go.GetComponent<Toggle>();
            if (tg != null)
            {
                tg.onValueChanged.RemoveAllListeners();
                tg.SetIsOnWithoutNotify(false);
                tg.group = v.GroupGateToggleGroup;
                var self = __0;
                tg.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(on =>
                {
                    if (on)
                        Select(self);
                })));
            }
            Say($"12th button '{label}' added");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: button: " + e);
        }
    }

    // another gate's label in the window's own words: the name between « » or the Latin gate name replaced ("ТЕЛЕПОРТ «КОЙПЕР»" ->
    // "ТЕЛЕПОРТ «ГЕРМЕС»", "KUIPER GATE" -> "HERMES GATE"); otherwise "Hermes Gate" in the label's letters
    static string Label(string other)
    {
        other ??= "";
        bool caps = true, ru = false;
        foreach (char c in other)
        {
            if (c >= 'Ѐ' && c <= 'ӿ')
                ru = true;
            if (char.IsLetter(c) && char.IsLower(c))
                caps = false;
        }
        string name = ru ? "Гермес" : "Hermes";
        if (caps)
            name = name.ToUpperInvariant();
        int a = other.IndexOf('«'), b = other.IndexOf('»');
        if (a >= 0 && b > a)
            return other.Substring(0, a + 1) + name + other.Substring(b);
        var m = System.Text.RegularExpressions.Regex.Match(other, @"\b(ALPHA|BETA|GAMMA|DELTA|EPSILON|ZETA|KAPPA|LAMBDA|KRONOS|HADES|KUIPER)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success)
            return other.Substring(0, m.Index) + name + other.Substring(m.Index + m.Length);
        string s = ru ? "Врата Гермес" : Lang.L("Hermes Gate", "Врата Гермес");
        return caps ? s.ToUpperInvariant() : s;
    }

    static Transform Find(Transform root, string name)
    {
        if (root == null)
            return null;
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = Find(root.GetChild(i), name);
            if (r != null)
                return r;
        }
        return null;
    }

    static int Selected(UIGalaxyGates w)
    {
        var com = w?.GateCom;
        return com != null ? com.DisplayedGateID : 0;
    }

    // another gate chosen with its own toggle: the 12th toggle goes off (it is not in the client's own list of toggles)
    static void Clicked(UIGalaxyGates __0, bool __1, int __2)
    {
        try
        {
            if (!__1)
                return;
            var v = __0?.View;
            var t = v != null ? Find(v.UITransform, "gateBtn11") : null;
            var tg = t != null ? t.GetComponent<Toggle>() : null;
            if (tg != null && tg.isOn)
                tg.SetIsOnWithoutNotify(false);
            NotHermes(__0);
        }
        catch (Exception)
        {
        }
    }

    // (2026-12-20, "после «Гермеса» альфа и другие порты показывает его красное кольцо") OnClickGate refreshes a gate only when it has its
    // GateVo (1.1.121 disassembly: GetGateVo, then nothing when it is null); the GateVo comes from the server's builder info. That info did
    // not come (the server could not encode the amount 1000: galaxy_gates.wire_spin), so every gate chosen after Hermes kept Hermes' door,
    // "0 / 999" and "Волна 0 / 15". The cause is fixed on the server; should the info be missing again, the gate chosen at least does not
    // wear Hermes' picture, and the log says why
    static int noDataSaid;

    static void NotHermes(UIGalaxyGates w)
    {
        var com = w?.GateCom;
        var v = w?.View;
        if (com == null || v == null || com.DisplayedGateID == ID)
            return;
        GateVo vo = null;
        try
        {
            vo = GalaxyGateComponentSystem.GetGateVo(com, com.DisplayedGateID);
        }
        catch (Exception)
        {
        }
        if (vo != null)
            return;                                         // the client refreshed it (RefDoorImage -> Door gave the pictures back)
        GiveBack(v);
        var img = v.DoorImage;
        if (img != null && door != null && img.sprite != null && img.sprite.Pointer == door.Pointer)
            img.enabled = false;                            // no picture of the shown gate to give back: no door rather than Hermes'
        if (img != null && tinted)
        {
            img.color = Color.white;
            tinted = false;
        }
        if (noDataSaid++ < 3)
            Log?.LogWarning($"gate 12: gate {com.DisplayedGateID} chosen without its gate data (no builder info from the server?): the window shows nothing of it, Hermes' door taken off");
    }

    // gate 20 selected the way OnClickGate selects a gate: SetGate, the title, the background, then the window's own Ref* methods with its data
    static void Select(UIGalaxyGates w)
    {
        try
        {
            var com = w?.GateCom;
            var v = w?.View;
            if (com == null || v == null)
                return;
            win = w;
            if (v.ChancePanelTransform != null)
                v.ChancePanelTransform.gameObject.SetActive(false);
            GalaxyGateComponentSystem.SetGate(com, ID);
            Own(com);                                // SetGate leaves the assets of the gate shown before for an id it does not know
            if (v.TitleTextMeshProUGUI != null)                    // the title of the gate shown before: the window's own words
                v.TitleTextMeshProUGUI.text = Label(v.TitleTextMeshProUGUI.text);
            var bg = v.SpaceBgImage != null ? Space(v.SpaceBgImage.rectTransform.rect) : null;
            if (bg != null && v.SpaceBgImage != null)
            {
                if (v.SpaceBgImage.sprite != null && v.SpaceBgImage.sprite.Pointer != bg.Pointer)
                    origSpace = v.SpaceBgImage.sprite;      // the gate shown before: given back when another gate is selected (Door)
                v.SpaceBgImage.sprite = bg;
                v.SpaceBgImage.color = Color.white;
            }
            var vo = GalaxyGateComponentSystem.GetGateVo(com, ID);
            if (vo != null)
            {
                // always the world's total: the GateVo can be made before the server's GGPARTS line came and keep the client's 264
                // (live check 2026-12-20: "0 / 264" with 999 set in the World Editor)
                int total = Need;
                vo.PartsTotal = total;
                UIGalaxyGatesSystem.RefWave(w, vo.CurrentWave, vo.TotalWave > 0 ? vo.TotalWave : WAVES, false);
                UIGalaxyGatesSystem.RefProgress(w, vo.PartsCount, total, false);
                UIGalaxyGatesSystem.RefJumpBtn(w, vo.FinishState);
                UIGalaxyGatesSystem.RefLivesLeft(w, vo.LivesLeft);
                UIGalaxyGatesSystem.RefLifePrice(w, vo.LifePrice);
                UIGalaxyGatesSystem.RefBuyLivesBtn(w, vo.FinishState);
                UIGalaxyGatesSystem.RefMult(w, assets.GetMultiplierValue());
                UIGalaxyGatesSystem.RefMultBtn(w, assets.GetMultiplierState());
                UIGalaxyGatesSystem.RefKronos(w, vo);
                UIGalaxyGatesSystem.RefDoorImage(w, vo);
            }
            Say($"selected: gate {Selected(w)}, parts {(vo != null ? vo.PartsCount + "/" + vo.PartsTotal : "-")}, lives {(vo != null ? vo.LivesLeft : 0)}, finished {(vo != null && vo.FinishState)}, multiplier {assets.GetMultiplierValue()} (next {assets.GetMultiplierState()})");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: select: " + e);
        }
    }

    // Hermes' own assets for the window (its multiplier and "apply on the next materialization", which the energy request sends), as
    // SetGate hands every other gate its own. Mode 20: SetGate changes the assets only when the mode changes, so a later toggle of the gate
    // shown before Hermes would have kept Hermes' (Mode is read by InitData, SetGate, SetMode and SetMultiplierDataAt only)
    static void Own(GalaxyGateComponent com)
    {
        assets ??= new GalaxyGateBuilderAssets("&hermes=1");
        try
        {
            var cur = com.CurrentAssets;
            if (cur == null || cur.Pointer != assets.Pointer)      // (2026-12-13) a reference field: with the GC's write barrier (GcSafe.cs)
                GcSafe.SetField(com, nameof(GalaxyGateComponent.CurrentAssets), assets.Cast<IGalaxyGateBuilderAssets>());
            com.Mode = ID;
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: assets: " + e.Message);
        }
    }

    // what the client's EventSystem does with MaterializeEnableEnergyButton for the window on show (UIGalaxyGatesSystem.EnableEnergyBtn, a
    // listener while the window is shown; ShowWindow does the same on every opening): the energy button and its amount list usable again
    static int energySaid;

    static void EnergyBack()
    {
        try
        {
            if (GateTokens.Gone(win) || win.View == null || win.View.EnergyBtnButton == null || win.View.DropdownTMPDropdown == null)
                return;
            UIGalaxyGatesSystem.EnableEnergyBtn(win, null);
            if (energySaid++ < 5)
                Log?.LogInfo("gate 12: energy button usable again");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: energy button: " + e.Message);
        }
    }

    // SetMultiplierDataAt(com, value, on, mode) keeps a gate's multiplier and its "next materialization" state (the spin reply: on at the
    // maximum, x6); the client's switch has no mode 20, so Hermes' are kept here, and the window shows them like UpdateMultiplierEvent_CHANGE
    static void Multiplier(GalaxyGateComponent __0, int __1, bool __2, int __3)
    {
        if (__3 != ID)
            return;
        try
        {
            assets ??= new GalaxyGateBuilderAssets("&hermes=1");
            bool changed = assets.GetMultiplierValue() != __1 || assets.GetMultiplierState() != __2;
            assets.SetMultiplierState(__2);
            assets.SetMultiplierValue(__1);
            if (changed && __0 != null && __0.DisplayedGateID == ID && !GateTokens.Gone(win) && win.View != null)
            {
                UIGalaxyGatesSystem.RefMult(win, __1);
                UIGalaxyGatesSystem.RefMultBtn(win, __2);
            }
            if (changed)
                Say($"multiplier {__1} (next {__2})");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: multiplier: " + e.Message);
        }
    }

    // the gate's name in the client's lines ("Часть 224/телепорт %GATE_NAME%" in the log, the duplicate part note): GateVo.ShowName and
    // PartOutputVo.ToStr read "gate_name_" + the GateVo's Name (Named: "hermes"), a text the client has for its 11 gates only (theirs:
    // ALPHA … KUIPER, "_long" Alpha … Kuiper; asked in its Galaxy Gates category)
    static void GateName(string __0, ref string __result)
    {
        if (__0 == null || __0.Length < 16 || __0[10] != 'h' || !__0.StartsWith("gate_name_hermes", StringComparison.Ordinal))
            return;
        if (__0.Length == 16)
            __result = Lang.Ru ? "ГЕРМЕС" : "HERMES";
        else if (__0 == "gate_name_hermes_long")
            __result = Lang.Ru ? "Гермес" : "Hermes";
    }

    // ---- the energy button's label, the same for all 12 gates (one button and one price for the window). The client writes a fixed English
    // "Energy({0:N0} U.)" (UIGalaxyGatesSystem.RefreshEnergyPrice: the price of the chosen amount beyond the extra energy); its own Galaxy
    // Gates texts say it in the client's language: "label_produce" (Energy / Энергия / Enerji / Energie / Energía / Énergie / Energia) and
    // the price as the Buy lives button writes its own (RefLifePrice: "pricetag_uridium_compact", "%VALUE% U." / "%VALUE% URI"). The number
    // is the client's own (its N0 text). The longer words fit one line: the label shrinks when it has to (at most to 60%).
    const string ENERGY_HEAD = "Energy(", ENERGY_TAIL = " U.)";
    static int energySaidLabel, energyLabels;

    static void EnergyLabel(UIGalaxyGates __0)
    {
        try
        {
            var t = GateTokens.Gone(__0) ? null : __0.View?.BuyEnergyTextTextMeshProUGUI;
            string s = t != null ? t.text : null;
            if (s == null || s.Length <= ENERGY_HEAD.Length + ENERGY_TAIL.Length || !s.StartsWith(ENERGY_HEAD, StringComparison.Ordinal)
                || !s.EndsWith(ENERGY_TAIL, StringComparison.Ordinal))
                return;
            string want = EnergyText(s.Substring(ENERGY_HEAD.Length, s.Length - ENERGY_HEAD.Length - ENERGY_TAIL.Length));
            if (!t.enableAutoSizing)
            {
                float size = t.fontSize;                    // the prefab's 15: the most it grows to
                t.enableWordWrapping = false;
                t.fontSizeMax = size;
                t.fontSizeMin = Math.Max(1f, size * 0.6f);
                t.enableAutoSizing = true;
            }
            t.text = want;
            if (energyLabels++ < 2)
                Say($"energy button '{s}' -> '{want}'");
        }
        catch (Exception e)
        {
            if (energySaidLabel++ < 3)
                Log?.LogWarning("gate 12: energy label: " + e.Message);
        }
    }

    // "Энергия (0 URI)", "Energy (10,000 U.)": the client's words of its Galaxy Gates texts (its English ones when a text is missing)
    internal static string EnergyText(string cost)
    {
        string word = GgText("label_produce"), tag = GgText("pricetag_uridium_compact");
        if (word.Length == 0)
            word = "Energy";
        if (tag.IndexOf("%VALUE%", StringComparison.Ordinal) < 0)
            tag = "%VALUE% U.";
        return word + " (" + tag.Replace("%VALUE%", cost) + ")";
    }

    static string GgText(string key)
    {
        try
        {
            return (LocalizationManager.GetTextById(key, Category.Resource_galaxyGates) ?? "").Trim();
        }
        catch (Exception)
        {
            return "";
        }
    }

    // Freeze on opening and closing the Galaxy Gates window (player screenshot 2026-12-20, "открытие и закрытие межгалактических врат
    // вызывает большие лаги"). RefDoorImage (1.1.121 disassembly) draws an unfinished gate's door as one pooled copy of _doorPre per part:
    // for i in 1..GateVo.PartsCount (whenever PartsCount != PartsTotal) GetImageFromPool (a scan of the whole pool for a free copy, else a
    // new Instantiate), String.Format "gate_{id}_{i}" and IconHelper.LoadIconSprite("GalaxyGate", ...) (an atlas lookup). The window calls
    // it on every opening (ShowWindow -> RefreshSelect -> OnClickGate) for the gate on show, and the copies are destroyed with the window
    // when it closes. Hermes has no part pictures (every copy was empty, made transparent by NoWhiteParts) and its parts go past 264 (the
    // world's part total, 999 in the user's world: "406 / 264" on the screenshot), so every opening built hundreds of invisible Images
    // (pool scan quadratic in the count, hundreds of failed atlas lookups, a canvas of hundreds of quads over the door) and every closing
    // destroyed them; NoWhiteParts walked them all 4 times a second. Now RefDoorImage for gate 20 runs with PartsCount 0: the client still
    // puts its pooled copies away, hides the door effect and turns the door off as for any unfinished gate, draws no copy, and Door (the
    // postfix) gives the count back and shows the whole Hermes picture as before (ShowDoor). The window looks the same.
    static GateVo held;                             // the gate whose part count is lent to RefDoorImage (given back in Door / Update)
    static int heldCount;

    static void NoDoorParts(GateVo __1)
    {
        try
        {
            Restore();
            if (__1 == null || __1.GateId != ID)
                return;
            int n = __1.PartsCount;
            if (n == 0 || n == __1.PartsTotal)              // nothing to draw, or the client's own "finished" door (no part copies)
                return;
            held = __1;
            heldCount = n;
            __1.PartsCount = 0;
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: door parts: " + e.Message);
        }
    }

    static void Restore()
    {
        var v = held;
        if (v == null)
            return;
        held = null;
        try
        {
            if (v.PartsCount == 0)
                v.PartsCount = heldCount;
        }
        catch (Exception)
        {
        }
    }

    static void Door(UIGalaxyGates __0, GateVo __1)
    {
        Restore();
        try
        {
            if (__1 == null)
                return;
            if (__1.GateId != ID)
            {
                // the door image is the window's own for every gate: another gate gets it back without this gate's transparency
                var img = __0?.View?.DoorImage;
                if (tinted && img != null)
                {
                    img.color = Color.white;
                    tinted = false;
                }
                GiveBack(__0?.View);
                return;
            }
            ShowDoor(__0?.View, __1);
            NoWhiteParts(__0?.View);                // once per RefDoorImage (copies left from an older client path), not 4 times a second
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: door: " + e.Message);
        }
    }

    // the whole Hermes Gate picture on the door. The client turns the door image off (Image.enabled) while a gate is unfinished and draws
    // the parts found so far instead (live 2026-11-28: enabled False for gate 20); this gate has no part pictures, so its picture stays on
    // and appears with the parts: 30% at 0 parts, 100% when all are found
    static bool tinted;                             // the door image carries this gate's transparency
    static Sprite origDoor, origSpace;              // the pictures Hermes replaced: the client does not load them again for the gate shown
                                                    // before Hermes (live check 2026-12-20: Alpha kept Hermes' door and space after a switch)

    static void GiveBack(UIGalaxyGatesViewComponent v)
    {
        try
        {
            var img = v?.DoorImage;
            if (img != null && door != null && origDoor != null && img.sprite != null && img.sprite.Pointer == door.Pointer)
                img.sprite = origDoor;
            var bg = v?.SpaceBgImage;
            if (bg != null && space != null && origSpace != null && bg.sprite != null && bg.sprite.Pointer == space.Pointer)
                bg.sprite = origSpace;
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: give back: " + e.Message);
        }
    }

    static void ShowDoor(UIGalaxyGatesViewComponent v, GateVo vo)
    {
        var d = Picture(ref door, Path.Combine("gates", "hermes.png"));
        var img = v?.DoorImage;
        if (img == null || d == null)
            return;
        int total = Need;
        float shown = vo == null ? 1f : vo.FinishState ? 1f : 0.85f + 0.15f * Mathf.Clamp01(vo.PartsCount / (float)total);   // bright (user 2026-12-19 "Делай ярче")
        if (img.sprite == null || img.sprite.Pointer != d.Pointer)
        {
            if (img.sprite != null)
                origDoor = img.sprite;                      // the gate shown before: given back when another gate is selected (Door)
            img.sprite = d;
        }
        if (!img.enabled)
            img.enabled = true;
        if (!img.preserveAspect)
            img.preserveAspect = true;
        if (Math.Abs(img.color.a - shown) > 0.004f || img.color.r < 0.99f || img.color.g < 0.99f || img.color.b < 0.99f)
            img.color = new Color(1f, 1f, 1f, shown);
        tinted = shown < 0.999f;
        if (!img.gameObject.activeSelf)
            img.gameObject.SetActive(true);
        if (v.DoorPreImage != null && v.DoorPreImage.gameObject.activeSelf)
            v.DoorPreImage.gameObject.SetActive(false);
        // the Hermes tab shows no bonus rewards box: the client leaves Alpha's "Бонусные награды" there (user 2026-12-19)
        var bonus = v.BonusRewardTransform;
        if (bonus != null && bonus.gameObject.activeSelf)
            bonus.gameObject.SetActive(false);
    }

    // the part copies on the door (siblings of _doorPre named "_doorPre(Clone)") that have no picture: a transparent one instead of white
    static int whiteSaid;

    static void NoWhiteParts(UIGalaxyGatesViewComponent v)
    {
        var pre = v?.DoorPreImage;
        var parent = pre != null ? pre.transform.parent : null;
        if (parent == null)
            return;
        int n = 0;
        var prePtr = pre.transform.Pointer;
        for (int i = 0, count = parent.childCount; i < count; i++)
        {
            var c = parent.GetChild(i);
            if (c == null || c.Pointer == prePtr || !c.gameObject.activeSelf || !c.name.StartsWith("_doorPre", StringComparison.Ordinal))
                continue;                           // an inactive copy is not drawn (the client puts them away at each RefDoorImage)
            var img = c.GetComponent<Image>();
            if (img == null || img.sprite != null)
                continue;
            img.sprite = Clear();
            n++;
        }
        if (n > 0 && whiteSaid++ < 3)
            Say($"door: {n} part copies without a picture made transparent");
    }

    static Sprite clear;

    static Sprite Clear()
    {
        if (clear != null)
            return clear;
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "openorbit_clear" };
        t.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
        t.Apply();
        t.hideFlags = HideFlags.DontUnloadUnusedAsset;
        clear = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
        clear.name = "openorbit_clear";
        clear.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return clear;
    }

    // the space behind the door: the Hermes map's background without its planet (the planet, in the middle of the picture, read as the gate's
    // own picture: user 2026-12-19). The picture's left part (to 29% of its width: the planet's edge is at 30%), at the window image's shape
    static Sprite spaceFull;

    static Sprite Space(Rect shown)
    {
        if (space != null)
            return space;
        var full = Picture(ref spaceFull, Path.Combine("backgrounds", "hermes_gate.jpg"));
        if (full == null)
            return null;
        var t = full.texture;
        float aspect = shown.width > 1f && shown.height > 1f ? shown.width / shown.height : 1f;
        float h = t.height * 0.7f, w = h * aspect, maxW = t.width * 0.29f;
        if (w > maxW)
        {
            w = maxW;
            h = Mathf.Min(t.height, w / aspect);
        }
        space = Sprite.Create(t, new Rect(0f, (t.height - h) * 0.5f, w, h), new Vector2(0.5f, 0.5f), 100f);
        space.name = "openorbit_hermes_space";
        space.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Say($"space: {t.width}x{t.height} picture, left part {w:0}x{h:0} for an image of {shown.width:0}x{shown.height:0}");
        return space;
    }

    // ---- the portal's tooltip in space: "ttip_jumpgate" with the design's ToolTip (303: "GG Orb", the client's unused gate map) -> the
    // Hermes Gate in the client's language. Only the Hermes Gate's portal has design 303 (server data/gates.json)
    const string PORTAL_DESIGN = "303";
    static int tipSaid;

    static void PortalTip(BuildInfo __instance, ref string __result)
    {
        try
        {
            var p = __instance?.GetJumpPattern();
            if (p == null || p.ID != PORTAL_DESIGN)
                return;
            string was = __result;
            __result = TipText();
            if (tipSaid++ < 2)
                Say($"portal tooltip '{was}' -> '{__result}'");
        }
        catch (Exception e)
        {
            if (tipSaid++ < 3)
                Log?.LogWarning("gate 12: portal tooltip: " + e.Message);
        }
    }

    internal static string TipText() => Lang.L("This portal takes you to the Hermes Gate.", "Этот телепорт ведёт к вратам «Гермес».");

    static Sprite Picture(ref Sprite cache, string rel)
    {
        if (cache != null)
            return cache;
        string p = Path.Combine(Paths.BepInExRootPath, "openorbit", rel);
        if (!File.Exists(p))
            return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(t, (Il2CppStructArray<byte>)File.ReadAllBytes(p), true))
            return null;
        t.name = "openorbit_" + Path.GetFileNameWithoutExtension(rel);
        t.hideFlags = HideFlags.DontUnloadUnusedAsset;
        cache = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        cache.name = "openorbit_" + Path.GetFileNameWithoutExtension(rel);
        cache.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return cache;
    }

    // LiveCheck: the Hermes gate data as the client keeps it (read from Gates, not through GetGateVo, which would name it while asking)
    internal static string Report(GalaxyGateComponent com)
    {
        try
        {
            var gates = com?.Gates;
            if (gates == null)
                return "no gate data";
            string N(int key) => gates.TryGetValue(key, out var v) && v != null ? "'" + (v.Name ?? "(none)") + "'" : "-";
            return $"gate data: the client's (Gates[{ID - 1}]) name {N(ID - 1)}, the plugin's (Gates[{ID}]) name {N(ID)}, named {namedSaid}x; " +
                   $"energy label rewritten {energyLabels}x, for a price of 0 '{EnergyText("0")}'; portal tooltip '{TipText()}' given {tipSaid}x; " +
                   $"door picture {(door != null ? door.texture.width + "x" + door.texture.height : "-")}, space {(space != null ? space.rect.width.ToString("0") + "x" + space.rect.height.ToString("0") : "-")}";
        }
        catch (Exception e)
        {
            return "gate data error " + e.Message.Split('\n')[0];
        }
    }

    // ---- the server: "the window has a 12th button" (once per connection, after the login data)
    static void Tell()
    {
        if (told)
            return;
        try
        {
            var parts = new Il2CppSystem.Collections.Generic.List<string>();
            parts.Add("GG12");
            parts.Add("1");
            NetConnectionHelper.SendLegacyModule(parts);
            told = true;
            Say("server told: GG12|1");
        }
        catch (Exception e)
        {
            Log?.LogWarning("gate 12: tell: " + e.Message);
        }
    }

    float nextParts;

    void Update()
    {
        if (held != null)                                   // RefDoorImage threw before its postfix: the part count back
            Restore();
        // the client may turn the door off after RefDoorImage (a spin, the server's reply): checked 4 times a second while the window shows
        // this gate (the part copies come only from RefDoorImage, which draws none for this gate since 2026-12-20: NoDoorParts)
        if (win != null && Time.unscaledTime >= nextParts)
        {
            nextParts = Time.unscaledTime + 0.25f;
            try
            {
                if (GateTokens.Gone(win))
                    win = null;                             // closed (the client disposed it): the next window comes with its InitGateBtn
                else if (Selected(win) == ID && win.View != null && win.View.UITransform != null && win.View.UITransform.gameObject.activeInHierarchy)
                    ShowDoor(win.View, win.GateCom != null ? GalaxyGateComponentSystem.GetGateVo(win.GateCom, ID) : null);
            }
            catch (Exception)
            {
                win = null;                                 // the window was destroyed
            }
        }
        if (told || Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + 3f;
        if (Hero.Level > 0 && !string.IsNullOrEmpty(Hero.ShipType))
            Tell();
    }
}
