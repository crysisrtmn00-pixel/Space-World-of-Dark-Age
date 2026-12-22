// Client fixes: a BepInEx 6 (IL2CPP) plugin, Harmony patches. The panel installs BepInEx into the client folder, puts the compiled
// OpenOrbitPatch.dll from this folder into BepInEx/plugins and enables Doorstop only in the client it opened itself
// (panel/client_patch.py). The client's own files do not change, the patches are in memory. Written for 1.1.115: if one of a patch's targets
// is not found that patch is not applied at all; the log is BepInEx/LogOutput.log. A user-approved exception to the README's "the client is not patched" rule
// (2026-10-24; the move to BepInEx 2026-10-25).
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using DarkOrbit;
using DG.Tweening;
using DG.Tweening.Core;
using HarmonyLib;
using Il2CppInterop.Runtime;
using net.bigpoint.darkorbit.com.module.porting.halloffame;
using UnityEngine;
using UnityEngine.Events;

namespace OpenOrbit;

[BepInPlugin("openorbit.patch", "OpenOrbit istemci yamaları", "1.0.0")]
public class Plugin : BasePlugin
{
    public override void Load()
    {
        var h = new Harmony("openorbit.patch");
        // (2026-12-13, crash review) stores of IL2CPP references go through the GC's write barrier (GcSafe.cs); its record: the client's GC
        // mode and the array layout check
        GcSafe.Log = Log;
        Apply("gc-safe stores", () => Log.LogInfo("gc-safe stores: " + GcSafe.Report()));
        // (2026-12-13, freezes of 80-165 ms after .NET collections) the interop wrappers' IL2CPP handles freed on the main thread instead of
        // the .NET finalizer thread, off the game's GC-handle lock while the game runs (GcHandles.cs)
        Apply("interop wrapper handles freed on the main thread (no lock convoy after .NET collections)", () =>
        {
            GcHandles.Log = Log;
            GcHandles.Apply(h);
            AddComponent<GcHandles>();
        });
        Apply("müzayede sayacı", () => Auction.Apply(h));
        Apply("rütbe penceresi", () => RankWindow.Apply(h));
        Apply("mağaza tutarı", () => ShopAmount.Apply(h));
        Apply("otomatik pilot kaçışı", () => AutopilotEscape.Apply(h));
        // (2026-12-19 "бить мобов кругом") Omega flies round its target instead of fleeing (OmegaOrbit.cs; Game Setting omega_orbit, 0 = the escape above)
        Apply("Omega circles its target", () => { OmegaOrbit.Log = Log; OmegaOrbit.Apply(h); });
        Apply("sohbet moderatörü rengi", () => ModeratorColor.Apply(h));
        Apply("otomatik kuşanma ayarı", () => AutoEquip.Apply(h));
        Apply("gemi motor izi", () => ShipTrail.Apply(h));
        Apply("görev metinleri", () => QuestTexts.Apply(h));
        Lang.Log = Log;                                   // the plugin's own texts in the client's language (plugin_texts.json, 2026-12-06)
        Apply("the shop's Buy / Quantity / Level labels in the client's language (ClientTexts.cs)", () =>
        {
            ClientTexts.Log = Log;
            ClientTexts.Apply(h);
        });
        Apply("özel harita adları ve arka planları", () =>
        {
            MapLooks.Log = Log;
            MapLooks.Apply(h);
            AddComponent<MapLooksWatcher>();
        });
        Apply("eşya yuvaları (gemi, drone)", () =>
        {
            ItemSlots.Log = Log;
            ItemSlots.Apply(h);
            AddComponent<ItemSlotsWatcher>();
            DroneDesignSlots.Log = Log;
            DroneDesignSlots.Apply(h);
            AddComponent<DroneDesignSlots>();
            DroneItemSlots.Log = Log;                         // item cells 3..4 of Apis / Zeus (player report 2026-12-08)
            DroneItemSlots.Apply(h);
            HangarMoveGuard.Log = Log;                        // the hangar's loading picture never stays on forever (2026-12-20)
            AddComponent<HangarMoveGuard>();
        });
        Apply("yıldız haritasında özel haritalar", () =>
        {
            SpaceMap.Log = Log;
            SpaceMap.Apply(h);
        });
        Apply("eski yükseltme sistemi", () =>
        {
            OldUpgrade.Apply(h);
            AddComponent<OldUpgradeWatcher>();
        });
        Apply("the Upgrade tab's hit points line (UGS-HP01)", () =>
        {
            UpgradeHpBuff.Log = Log;
            UpgradeHpBuff.Apply(h);
        });
        Apply("yakınlaştırma (+ / -)", () =>
        {
            Zoom.Log = Log;
            Zoom.Apply(h);
            AddComponent<ZoomKeys>();
        });
        Apply("GM konsolu (Ctrl+Shift)", () =>
        {
            GmHotkey.Log = Log;
            GmHotkey.Apply(h);                              // the old client's GM window (gm_window_ui.bundle)
            AddComponent<GmHotkey>();
        });
        Apply("bonus kutusu süpürgesi (Z / X)", () =>
        {
            VacuumKeys.Log = Log;
            AddComponent<VacuumKeys>();
        });
        Apply("the target's HP / shield line on I", () =>      // player request 2026-12-08 (TargetInfoKey.cs)
        {
            TargetInfoKey.Log = Log;
            AddComponent<TargetInfoKey>();
        });
        Apply("otomatik hedef (Q)", () =>
        {
            AutolockKeys.Log = Log;
            QOnly.Apply(h);                                 // nothing but the auto-lock on Q
            AddComponent<AutolockKeys>();
            AutolockSwitch.Log = Log;                       // 2026-12-20: the auto-lock on / off key (' by default, Autolock.cs)
            AddComponent<AutolockSwitch>();
        });
        Apply("kullanıcı penceresinde euro jackpot", () =>
        {
            JackpotRow.Log = Log;
            JackpotRow.Apply(h);
            AddComponent<JackpotRow>();
        });
        Apply("the pilot's Shop Discount as a row of the in-game Boosters window", () =>      // user report 2026-12-19 (BoosterDiscountRow.cs)
        {
            BoosterDiscountRow.Log = Log;
            BoosterDiscountRow.Apply(h);
            AddComponent<BoosterDiscountRow>();
        });
        Apply("Monthly Deluxe window: its euro jackpot price on the Buy button (panel setting monthly_deluxe_price)", () =>      // 2026-12-18 (MonthlyDeluxe.cs)
        {
            MonthlyDeluxePrice.Log = Log;
            MonthlyDeluxePrice.Apply(h);
        });
        Apply("eksik eşya resimleri (kırmızı / mavi anahtar)", () =>
        {
            MissingIcons.Log = Log;
            MissingIcons.Apply(h);
        });
        Apply("sohbetten isim kopyalama", () =>
        {
            ChatCopyName.Log = Log;
            ChatCopyName.Apply(h);
        });
        Apply("pilot dossier: editable profile fields, translated contact label, avatars up to 4096 x 4096 from the local server", () =>
        {                                                   // user report 2026-12-17 (PilotProfile.cs, server/pilot_bio.py)
            PilotProfile.Log = Log;
            PilotProfile.Apply(h);
            AddComponent<PilotProfile>();
        });
        Apply("pilot dossier: the PROFILE page's labels on one line in every language (wider columns)", () => { DossierLayout.Log = Log; DossierLayout.Apply(h); AddComponent<DossierLayout>(); });      // 2026-12-19 (DossierLayout.cs)
        Apply("a pilot's name clicked in the chat goes into the chat input", () =>      // 2026-12-18 (ChatNameClick.cs)
        {
            ChatNameClick.Log = Log;
            AddComponent<ChatNameClick>();
        });
        Apply("cephane adlarında dünyanın hasarı", () =>
        {
            AmmoNames.Log = Log;
            AmmoNames.Apply(h);
        });
        Apply("ship, drone and P.E.T. descriptions with the world's numbers", () =>
        {
            ItemDescriptions.Log = Log;
            ItemDescriptions.Apply(h);
        });
        Apply("klan penceresi (panelin görünümü)", () =>
        {
            ClanWindow.Log = Log;
            ClanWindow.Apply(h);
            AddComponent<ClanWindow>();
        });
        Apply("galaksi kapısı jetonları (GG penceresi)", () =>
        {
            GateTokens.Log = Log;
            GateTokens.Apply(h);
            AddComponent<GateTokens>();
        });
        Apply("dünyanın montaj tarifleri", () =>
        {
            AssemblyRecipes.Log = Log;
            AssemblyRecipes.Read();
            AddComponent<AssemblyRecipes>();
        });
        Apply("the Assembly window's big picture for results without a video (AssemblyPicture.cs)", () =>
        {
            AssemblyPicture.Log = Log;
            AssemblyPicture.Apply(h);
        });
        Apply("the Hellstorm salvo flies twice as fast (HellstormSpeed.cs)", () =>
        {
            HellstormSpeed.Log = Log;
            HellstormSpeed.Apply(h);
        });
        Apply("the shop's P.E.T. gear / protocol text with the world's values (PetStats.cs)", () =>
        {
            PetStats.Log = Log;
            PetStats.Apply(h);
        });
        Apply("a quantity for the shop's P.E.T. gears and protocols (ShopLevelAmount.cs)", () =>
        {
            ShopLevelAmount.Log = Log;
            ShopLevelAmount.Apply(h);
        });
        Apply("the hangar tooltip with the item's description (HangarItemInfo.cs)", () =>
        {
            HangarItemInfo.Log = Log;
            HangarItemInfo.Apply(h);
        });
        Apply("the client's version line hidden (VersionLabel.cs)", () =>
        {
            VersionLabel.Log = Log;
            AddComponent<VersionLabel>();
        });
        Apply("görsel dökümü", () =>
        {
            ImageDump.Log = Log;
            AddComponent<ImageDump>();
        });
        Apply("başlat düğmesine bir kez basma (start_once.txt)", () =>
        {
            StartOnce.Log = Log;
            AddComponent<StartOnce>();
        });
        Apply("Xeno Resonator live check (live_check.json)", () =>
        {
            LiveCheck.Log = Log;
            AddComponent<LiveCheck>();
            HealSeen.Log = Log;
            HealSeen.Apply(h);                  // LiveCheck counts the "+amount" numbers the client drew (it changes nothing)
        });
        Apply("a hit that did no damage shows 0, not MISS (shielded aliens)", () =>      // 2026-12-18: the Zeta Devourer report (ZeroHits.cs)
        {
            ZeroHits.Log = Log;
            ZeroHits.Apply(h);
        });
        Apply("reaktörler haritada", () =>
        {
            ReactorVisual.Log = Log;
            AddComponent<ReactorVisual>();
        });
        Apply("ships far off the screen inactive in a big crowd", () =>      // 2026-12-09: 500 bot ships at Spaceball (CrowdCull.cs)
        {
            CrowdCull.Log = Log;
            AddComponent<CrowdCull>();
        });
        Apply("name labels of ships far off the screen laid out when they near it", () =>      // 2026-12-20: freezes when bots fly in (LabelDefer.cs)
        {
            LabelDefer.Log = Log;
            LabelDefer.Apply(h);
        });
        Apply("new letters of ship names put into the font atlases in batches, ahead of the label", () =>      // 2026-12-20: freezes when bots fly in, round 2 (GlyphWarm.cs)
        {
            GlyphWarm.Log = Log;
            GlyphWarm.Apply(h);
        });
        Apply("the client's own debug lines off (panel: client_debug_log)", () =>      // 2026-12-13: freezes in crowds (ClientLog.cs)
        {
            ClientLog.Log = Log;
            AddComponent<ClientLog>();
        });
        Apply("background ships and battles (panel: bg_ships, bg_battles, bg_density)", () =>      // 2026-12-12 (BgAmbience.cs)
        {
            BgAmbience.Log = Log;
            AddComponent<BgAmbience>();
        });
        Apply("reaktör penceresi (menü öğesi)", () =>
        {
            ReactorWindow.Log = Log;
            ReactorWindow.Apply(h);
            AddComponent<ReactorWindow>();
        });
        Apply("dispatch window without the GATE tab", () =>
        {
            DispatchNoGate.Log = Log;
            DispatchNoGate.Apply(h);
            AddComponent<DispatchNoGate>();
        });
        Apply("dispatch chance popup: amounts as numbers, tooltip in the client's language", () =>     // 2026-12-20 (DispatchChances.cs)
        {
            DispatchChances.Log = Log;
            DispatchChances.Apply(h);
        });
        Apply("hangar tooltip: cannons' exact base damage (baseDamageExact)", () =>      // 2026-12-20 (CannonExactDamage.cs)
        {
            CannonExactDamage.Log = Log;
            CannonExactDamage.Apply(h);
        });
        Apply("lab upgrade without the 1,000,000 cap", () =>
        {
            LabNoCap.Log = Log;
            LabNoCap.Apply(h);
        });
        Apply("Assembly keeps the chosen amount", () =>
        {
            AssemblyKeepAmount.Log = Log;
            AssemblyKeepAmount.Apply(h);
        });
        Apply("Assembly's build time and limit inside their cells", () =>      // 2026-12-20 (AssemblyValueCells.cs)
        {
            AssemblyValueCells.Log = Log;
            AssemblyValueCells.Apply(h);
        });
        Apply("Assembly's Disassembly tab: never-upgraded items and the server's returns (disassembly.json)", () =>      // 2026-12-18 (Disassembly.cs)
        {
            DisassemblyTab.Log = Log;
            DisassemblyTab.Apply(h);
            AddComponent<DisassemblyAllWatcher>();          // «Разобрать все (N)» (2026-12-20)
        });
        Apply("Event Center window (H.I.T.A.C. Generator, Spaceball Fanshop)", () =>
        {
            EventWindow.Log = Log;
            EventWindow.Apply(h);
            AddComponent<EventWindow>();
        });
        Apply("mode and event windows in a column at the left edge (top menu)", () =>      // 2026-12-13, user: «поставь их тут» (MenuColumn.cs)
        {
            MenuColumn.Log = Log;
            MenuColumn.Apply(h);
            AddComponent<MenuColumn>();
        });
        Apply("clickable ships with clickRadius 0 (EM Freighter, IceMinos)", () =>
        {
            ClickableShips.Log = Log;
            ClickableShips.Apply(h);
        });
        Apply("bot ships in a crowd clickable (a pooled ship root keeps only the marker of its current kind; its top object too, again at each click)", () =>      // 2026-12-20, user: «НЕ КЛИКАБЕЛЬНЫЙ БОТ»; 2026-12-21 the top object (ShipClickObject.cs)
        {
            ShipClickObject.Log = Log;
            ShipClickObject.Apply(h);
        });
        Apply("ship clicks in a crowd: a ship before a P.E.T. over it, the nearest circle centre among overlaps", () =>      // 2026-12-20, user: «НЕ КЛИКАБЕЛЬНЫЙ БОТ» next to the target (ShipClickOrder.cs)
        {
            ShipClickOrder.Log = Log;
            ShipClickOrder.Apply(h);
        });
        Apply("battle station modules: Ctrl attack and HP bars", () =>
        {
            AssetTarget.Log = Log;
            AssetTarget.Apply(h);
            AddComponent<AssetTarget>();
        });
        Apply("no red warning frame (RedAlert)", () =>
        {
            NoRedAlert.Log = Log;
            NoRedAlert.Apply(h);
        });
        Apply("Russian letters missing from client fonts (fallback font) and letters no client font has (look-alike font)", () =>
        {
            FontFallback.Log = Log;
            FontFallback.Apply(h);
            AddComponent<FontFallback>();
        });
        Apply("Hermes Gate as the 12th gate of the Galaxy Gates window", () =>
        {
            GateTwelve.Log = Log;
            GateTwelve.Apply(h);
            AddComponent<GateTwelve>();
        });
        Apply("Galaxy Gates window: the server's parts needed (0|OO|GGPARTS|), 1,000 energy, Kronos's list in the client's language", () =>
        {                                                   // user reports 2026-12-20 (GateParts.cs; server galaxy_gates.parts_line)
            GateParts.Log = Log;
            GateParts.Apply(h);
        });
        Apply("Pilot dossier skill tree: the world's most pilot points (0|OO|SKILLS|) instead of the client's 50", () =>
        {                                                   // user report 2026-12-20 (SkillPoints.cs; server skill_tree.max_line)
            SkillPoints.Log = Log;
            SkillPoints.Apply(h);
        });
        Apply("have / need cells: whole numbers fit, 999.999.999 grouping, real amounts above 2,147,483,647", () =>
        {
            CostCells.Log = Log;
            CostCells.Apply(h);
        });
        Apply("shields, hit points and Skylab storage above 2,147,483,647: the real numbers in the windows", () =>
        {
            BigNumbers.Log = Log;
            BigNumbers.Apply(h);
        });
        Apply("buff timers (Asmodeus Fervor, IDB-125, company bonuses, effects on the ship)", () =>
        {
            BuffPanel.Log = Log;
            AddComponent<BuffPanel>();
        });
        Apply("Astral Ascension BOUNTY tab: what a run, the rift being fought or the gates on offer can give (server line 0|OO|ASTRAL|)", () =>
        {                                                   // user report 2026-12-17 (AstralBounty.cs; the line comes through BigNumbers.Line)
            AstralBounty.Log = Log;
            AstralBounty.Apply(h);
        });
        Apply("Omega AutoTactic PREPARATION tab: every laser ammo and rocket the shop sells (server line 0|OO|OMEGA|)", () =>
        {                                                   // user request 2026-12-19 (OmegaAmmo.cs; server autopilot.ammo_msgs)
            OmegaAmmo.Log = Log;
            OmegaAmmo.Apply(h);
        });
        Apply("Target window: the selected unit's portrait, hit points, shield and nano hull (panel setting target_window)", () =>
        {                                                   // user request 2026-12-12 (TargetWindow.cs, HudKit.cs)
            HudKit.Log = Log;
            HudKit.Apply(h);
            TargetWindow.Log = Log;
            TargetWindow.Apply(h);
            AddComponent<TargetWindow>();
        });
        Apply("Log tab with the gains strip at the top centre (panel setting log_window)", () =>
        {                                                   // user request 2026-12-12 (LogWindow.cs, HudKit.cs)
            HudKit.Log = Log;
            HudKit.Apply(h);
            LogWindow.Log = Log;
            LogWindow.Apply(h);
            AddComponent<LogWindow>();
        });
        Apply("P.E.T. kamikaze key (the panel's choice, F by default: F then leaves the performance monitor alone)", () =>
        {
            PetKamikazeKey.Log = Log;
            PetKamikazeKey.Apply(h);
            AddComponent<PetKamikazeKey>();
        });
        Apply("EMP, Smart Bomb and Insta-Shield effects: old (2D) or new (3D) as the panel says (old Smart Bomb with its blast wave)", () =>
        {
            EffectStyle.Log = Log;
            SmartBombWave.Log = Log;
            EffectStyle.Apply(h);
            AddComponent<SmartBombWave>();
        });
        Apply("Omega AutoTactic window only on the player's click", () =>
        {
            OmegaWindowGuard.Log = Log;
            OmegaWindowGuard.Apply(h);
            AddComponent<OmegaWindowGuard>();
        });
        Apply("Omega AutoTactic through every gate: the server's gate maps, kept on into a gate (server line 0|OO|OMEGA|)", () =>
        {
            OmegaGate.Log = Log;      // 2026-12-19, screenshot 37 «и возможность проходить все GG» (OmegaGate.cs)
            OmegaGate.Apply(h);
        });
        Apply("event score box (Infiltration …) folds on a click on its title", () =>
        {
            ScoreCollapse.Log = Log;
            ScoreCollapse.Apply(h);
        });
        Apply("group window in columns (the panel's choice, two by default)", () =>
        {
            GroupColumns.Log = Log;
            GroupColumns.Apply(h);
            AddComponent<GroupColumns>();
        });
    }

    void Apply(string name, Action patch)
    {
        try
        {
            patch();
            Log.LogInfo("istemci yaması: " + name);
        }
        catch (Exception e)
        {
            Log.LogError("istemci yaması uygulanmadı (" + name + "): " + e);
        }
    }

    // If the targets are not found, an error without patching anything
    internal static void Find(params MethodBase[] targets)
    {
        if (Array.IndexOf(targets, null) >= 0)
            throw new MissingMethodException("istemcide beklenen metot yok (1.1.115 değil mi?)");
    }
}

// Auction counter (CANLI_TEST H175; the client's own bug, the server sends the right time in every list):
//   UIAuctionSystem.StartCountdown sets up a new DOTween counter on every call and does not stop the old one; the counters' writer (b__1) writes to the selected tab's field
//   at that moment and to the single time text. The counter is set up only on the window's first list and on a tab click (later lists,
//   refresh and the list the counter asks for when it ends are not set up). Result: when the hourly period ends the daily counter shows on the hourly tab (22:57:22), if no
//   tab was browsed it stays at 00:00:00; a tab click uses the last list's stale time.
//   P1 SetAuctionInfo: in every list the selected tab's counter is set up again with the list's time (OnChickBTN; the tab does not change)
//   P2 DOTween.To: the last counter StartCountdown set up (the closing object) is recorded
//   P3, P4 the counter's writer and its end: if it is not the last counter it does nothing (old counters do not write, do not ask for a list when they end)
//   P5 OnChickBTN: on a tab click, instead of setting up with a stale time it asks for a list (RefreshUI); P1 sets up on the reply
static class Auction
{
    static IntPtr last;                  // the closing object of the last counter set up
    static bool inTab, fromList;      // OnChickBTN is running; P1 called it

    internal static void Apply(Harmony h)
    {
        Type s = typeof(UIAuctionSystem), k = typeof(UIAuctionSystem.__c__DisplayClass26_0);
        MethodBase info = AccessTools.Method(s, nameof(UIAuctionSystem.SetAuctionInfo)),
            tab = AccessTools.Method(s, nameof(UIAuctionSystem.OnChickBTN)),
            counter = AccessTools.Method(s, nameof(UIAuctionSystem.StartCountdown)),
            to = AccessTools.Method(typeof(DOTween), nameof(DOTween.To),
                new[] { typeof(DOGetter<int>), typeof(DOSetter<int>), typeof(int), typeof(float) }),
            writer = AccessTools.Method(k, nameof(UIAuctionSystem.__c__DisplayClass26_0._StartCountdown_b__1)),
            end_time = AccessTools.Method(k, nameof(UIAuctionSystem.__c__DisplayClass26_0._StartCountdown_b__2));
        Plugin.Find(info, tab, counter, to, writer, end_time);
        h.Patch(info, prefix: Y(nameof(InfoBefore)), postfix: Y(nameof(InfoAfter)));
        h.Patch(tab, prefix: Y(nameof(TabBefore)), finalizer: Y(nameof(TabAfter)));
        h.Patch(counter, prefix: Y(nameof(CounterBefore)));
        h.Patch(to, prefix: Y(nameof(CounterInstalled)));
        h.Patch(writer, prefix: Y(nameof(OnlyLast)));
        h.Patch(end_time, prefix: Y(nameof(OnlyLast)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(Auction), name);

    // P1: if there is no TabType (first list) the client's own path (first tab; P5 asks for a list); if there is, the tab's order (0 hour, 1 day, 2 week)
    static void InfoBefore(UIAuction self, out string __state) => __state = self.TabType;

    static void InfoAfter(UIAuction self, string __state)
    {
        if (__state == null)
            return;
        fromList = true;
        try
        {
            UIAuctionSystem.OnChickBTN(self, true, __state == "day" ? 1 : __state == "week" ? 2 : 0);
        }
        finally
        {
            fromList = false;
        }
    }

    static void TabBefore() => inTab = true;

    static void TabAfter() => inTab = false;

    // P5: if the counter inside OnChickBTN comes from P1 it is set up, if it is a tab click a list is asked for (ShowEndTime's does not change)
    static bool CounterBefore(UIAuction self)
    {
        if (!inTab || fromList)
            return true;
        UIAuctionSystem.RefreshUI(self);
        return false;
    }

    static void CounterInstalled(DOGetter<int> getter)
    {
        var k = getter.Target?.TryCast<UIAuctionSystem.__c__DisplayClass26_0>();
        if (k != null)
            last = k.Pointer;
    }

    static bool OnlyLast(UIAuctionSystem.__c__DisplayClass26_0 __instance) => __instance.Pointer == last;
}

// Rank window (Hall of Fame "Your Rank"; user report 2026-10-24: even when becoming Sergeant it said "You currently have the lowest rank."):
//   UIHallOfFameSystem.UpdateDailyRankForServer builds the bottom line according to yourRanking ("hof_your_rank_below" rank 2-20, "hof_rank_lowest" 1,
//   "hof_rank_highest" 21) but throws the result away and always puts GetTextById("hof_rank_lowest") in the text array. The array is joined and written to MiddleDesc
//   (hint, empty line, upper rank line, line break, bottom line, empty line, ...): R1 makes the "hof_rank_lowest" line in the text the line that was built.
static class RankWindow
{
    internal static void Apply(Harmony h)
    {
        MethodBase target = AccessTools.Method(typeof(UIHallOfFameSystem), nameof(UIHallOfFameSystem.UpdateDailyRankForServer));
        Plugin.Find(target);
        h.Patch(target, postfix: new HarmonyMethod(typeof(RankWindow), nameof(After)));
    }

    static void After(UIHallOfFame self, HallOfFameTopDataListCommand info)
    {
        var p = info.myRankingPoints;
        if (p.yourRanking <= 1)
            return;
        string row = p.yourRanking >= 21 ? LocalizationManager.GetTextById("hof_rank_highest", Category.Resource)
            : LocalizationManager.GetTextById("hof_your_rank_below", Category.Resource)
                .Replace("%RANK_BELOW%", LocalizationManager.GetTextById("rang_" + (p.yourRanking - 1), Category.Resource_system_inc))
                .Replace("%RANKPOINTS_BELOW%", p.belowPoints.ToString());
        var text = self.View.MiddleDescTextMeshProUGUI;
        string old = "\r\n" + LocalizationManager.GetTextById("hof_rank_lowest", Category.Resource) + "\r\n\r\n", t = text.text;
        int i = t.IndexOf(old, StringComparison.Ordinal);
        if (i >= 0)
            text.text = t.Substring(0, i) + "\r\n" + row + "\r\n\r\n" + t.Substring(i + old.Length);
    }
}

// Shop amount (user report 2026-10-25, CANLI_TEST H233): for a free item the server sends price[0] as 1e-9 (shop.FREE_PRICE;
//   with 0 the client disables Buy on an item with a quantity selector). When an item is clicked the total box comes from UIShopSystem.ReturnPriceName and formats the price
//   without rounding ("0.000000001 U."); when the quantity changes the client rounds the amount to 2 digits (CalculatePurchaseCost: Decimal.Round(x,
//   2, AwayFromZero)). M1: ReturnPriceName's ReturnCostStr call goes through the same rounding ("0 U."). The shop's other prices have no more than 2
//   decimals: unchanged.
//   Euro products (World Editor currency E, paid from the bonus-box euro jackpot; user report 2026-11-27: "ЭМГВ" for 10 € showed
//   "10 URI" in the total): ReturnCostStr names the total by the product's currency ('real' = pricetag_uridium_compact "URI", otherwise
//   CRE) and the client knows no euro. The server writes € in such a product's cost text (shop.py world_price), so the total of a product
//   whose cost has € gets € in place of URI.
//   Booster subscription button (user request 2026-11-27: "удали полностью кнопку" on "Отменить подписку"): RefreshBooster shows the
//   Subscribe / Cancel subscription button by canBeSubscribedTo; the server no longer offers subscriptions (shop.py) and here the button
//   stays hidden even for a list the client still holds.
static class ShopAmount
{
    static bool inPrice;                // ReturnPriceName is running
    static string uri;                  // the uridium word of pricetag_uridium_compact ("%VALUE% URI")

    internal static void Apply(Harmony h)
    {
        MethodBase price = AccessTools.Method(typeof(UIShopSystem), nameof(UIShopSystem.ReturnPriceName)),
            amount = AccessTools.Method(typeof(UIShopSystem), nameof(UIShopSystem.ReturnCostStr)),
            booster = AccessTools.Method(typeof(UIShopSystem), nameof(UIShopSystem.RefreshBooster));
        Plugin.Find(price, amount, booster);
        h.Patch(price, prefix: Y(nameof(PriceBefore)), finalizer: Y(nameof(PriceAfter)));
        h.Patch(amount, prefix: Y(nameof(AmountBefore)), postfix: Y(nameof(AmountAfter)));
        h.Patch(booster, prefix: Y(nameof(NoSubscription)));
    }

    static HarmonyMethod Y(string name) => new HarmonyMethod(typeof(ShopAmount), name);

    static void PriceBefore() => inPrice = true;

    static void PriceAfter() => inPrice = false;

    static void AmountBefore(ref Il2CppSystem.Decimal cost)
    {
        if (inPrice)
            cost = Il2CppSystem.Decimal.Round(cost, 2, Il2CppSystem.MidpointRounding.AwayFromZero);
    }

    static void AmountAfter(UIShop self, ref string __result)
    {
        try
        {
            var info = self?.ShopItemInfo;
            string cost = info?.cost;
            if (string.IsNullOrEmpty(__result) || cost == null || cost.IndexOf('€') < 0)
                return;
            string word = Uri();
            int i = __result.LastIndexOf(word, StringComparison.Ordinal);
            __result = i >= 0 ? __result.Substring(0, i) + "€" + __result.Substring(i + word.Length) : __result + " €";
        }
        catch (Exception)
        {
        }
    }

    static string Uri()
    {
        if (uri != null)
            return uri;
        string t = null;
        try
        {
            t = LocalizationManager.GetTextById("pricetag_uridium_compact", Category.All);
        }
        catch (Exception)
        {
        }
        t = t != null && t.Contains("%VALUE%") ? t.Replace("%VALUE%", "").Trim() : "";
        return uri = t.Length > 0 ? t : "URI";
    }

    static void NoSubscription(ref bool __1, ref bool __2, ref bool __3)
    {
        __1 = false;                    // canBeSubscribedTo
        __2 = false;                    // isSubscriptionPaused
        __3 = false;                    // isSubscriptionRunning
    }
}

// Clickable ships (user report 2026-11-27: "не кликабельный моб" -=[ Command Freighter ]=- on 7-2): a ship is selected by a 2D raycast on the
//   CircleCollider2D of its ShipBase, whose radius AfterUnitCreateCreateUnitView.RunAsync takes from the ship pattern's clickRadius (game.xml
//   <ship ... clickRadius>). Two patterns have 0 there: type 277 "EM Freighter" (the Deep Space Echoes ally the server's Command Freighter
//   uses) and 322 "IceMinos (Winter Event)"; on a map of the World Editor they are aliens to shoot. A pattern with 0 gets the radius the
//   client gives such a ship (EM Freighter's moveRadius, Charopos' clickRadius: 70). Whether one may be attacked stays the server's rule.
//   (2026-12-13, freeze audit) Set once when the client has read its XML, no longer on every lookup: the postfix sat on
//   XMLComponentSystem.GetShipPatternByTypeId, which the client calls from Unit.GetResKey / ShipPattern.get_ResKey (every 2D direction
//   frame of every ship), GetCannons, GetSalvos, set_TypeID, RepairRobotEffect2D.UpdateTimer and AfterUnitCreateCreateUnitView.RunAsync:
//   each call crossed into managed code and back only to fix two patterns (thousands a second in a turning crowd). The lookup returns
//   the pattern stored in XMLComponent.ShipPatternsByTypeId (checked in 1.1.120's code: no copy), which XMLComponentSystem.Init fills
//   (ShipPattern.Parse, then RefreshUnit adds more) inside the client's InitStaticXml; so a postfix on Init gives every stored pattern
//   with clickRadius 0 the radius once, exactly the patterns the old postfix fixed on their first lookup. The lookup itself is not
//   patched at all (an unpatched Il2CppInterop method keeps its native-to-managed detour: Il2CppDetourMethodPatcher.DetourTo re-creates
//   it even with no patches left), unless Init is missing in a client: then the old per-lookup fix.
static class ClickableShips
{
    internal static BepInEx.Logging.ManualLogSource Log;
    const int RADIUS = 70;
    const int SAY = 12;                 // patterns named in the log (one line each); the rest counted

    internal static void Apply(Harmony h)
    {
        MethodBase init = AccessTools.Method(typeof(XMLComponentSystem), nameof(XMLComponentSystem.Init),
            new[] { typeof(XMLComponent), typeof(Il2CppSystem.Collections.Generic.Dictionary<string, TextAsset>) });
        if (init != null)
        {
            h.Patch(init, postfix: new HarmonyMethod(typeof(ClickableShips), nameof(Loaded)));
            return;
        }
        MethodBase m = AccessTools.Method(typeof(XMLComponentSystem), nameof(XMLComponentSystem.GetShipPatternByTypeId));
        Plugin.Find(m);
        h.Patch(m, postfix: new HarmonyMethod(typeof(ClickableShips), nameof(After)));
        Log?.LogWarning("clickable ships: XMLComponentSystem.Init not found: the radius is set on every lookup");
    }

    // the client's XML is read (at the start, again at a new read): every stored ship pattern with clickRadius 0 gets the radius
    static void Loaded(XMLComponent __0)
    {
        try
        {
            var d = __0?.ShipPatternsByTypeId;
            if (d == null)
                return;
            int n = 0;
            foreach (var kv in d)
            {
                var p = kv.Value;
                if (p == null || p.ClickRadius > 0)
                    continue;
                p.ClickRadius = RADIUS;
                if (n++ < SAY)
                    Log?.LogInfo($"clickable ships: pattern {p.TypeId} ({p.Name}) clickRadius 0 -> {RADIUS}");
            }
            if (n > SAY)
                Log?.LogInfo($"clickable ships: {n} patterns in all got clickRadius {RADIUS}");
        }
        catch (Exception e)
        {
            Log?.LogWarning("clickable ships: " + e.Message);
        }
    }

    static void After(ShipPattern __result)
    {
        try
        {
            if (__result == null || __result.ClickRadius > 0)
                return;
            __result.ClickRadius = RADIUS;
            Log?.LogInfo($"clickable ships: pattern {__result.TypeId} ({__result.Name}) clickRadius 0 -> {RADIUS}");
        }
        catch (Exception)
        {
        }
    }
}

// No red warning frame (user report 2026-11-27: "через 30 мин игры появились красные полосы с лево и на верху"): on a warning of the server's
//   BeaconCommand (low hull, radiation) BeaconCommandHandler.UpdateWarnings calls MapViewComponentSystem.OnWarning -> PlayWarningPulse, which
//   builds a "RedAlert" overlay canvas with a red picture, a fade loop and a scale tween; RemoveWarning ends it. The frame stayed on the screen
//   as two red stripes along the left and the top edge. The pulse is not drawn any more (the hull and radiation still show in the HUD).
static class NoRedAlert
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static int said;

    internal static void Apply(Harmony h)
    {
        MethodBase m = AccessTools.Method(typeof(MapViewComponentSystem), nameof(MapViewComponentSystem.PlayWarningPulse));
        Plugin.Find(m);
        h.Patch(m, prefix: new HarmonyMethod(typeof(NoRedAlert), nameof(Before)));
    }

    static bool Before(MapViewComponent __0)
    {
        try
        {
            var old = __0?.RedAlert;
            if (old != null)
                UnityEngine.Object.Destroy(old);
            if (said++ < 3)
                Log?.LogInfo("red warning frame not drawn");
        }
        catch (Exception)
        {
        }
        return false;
    }
}

// Autopilot escape (Omega AutoTactic; user report 2026-10-28: a ship faster than the alien fled endlessly without being able to fire):
//   HangUpAI.ExecuteAttackAction fires when the target is within attackRange and then calls UpdateCloseRangeEscapeMovement. If the nearest
//   threat is closer than attackRange - 5 (+ 45 with multiple threats) it makes the ship flee from the threat (range - distance) + 120 (250 with multiple threats)
//   units, at least that much, at most 650 away: the escape ends each time at range + 115 / + 290, the target falls out of range, is chased,
//   and when it comes close again it flees. O1: when computing the escape attackRange is KACIS_PAYI lower: the escape starts only when the threat is really close and leaves the ship
//   within range (range - 10 with multiple threats); firing and chasing use their own range (the finalizer puts it back).
//   (2026-12-19) Used only with Game Setting omega_orbit 0 (or when OmegaOrbit.cs leaves the move to the client): by default Omega flies round
//   its target instead and skips this method.
static class AutopilotEscape
{
    const float ESCAPE_MARGIN = 300f;      // 250 escape + 45 group gap + 5 margin
    static float reach = -1f;

    internal static void Apply(Harmony h)
    {
        MethodBase target = AccessTools.Method(typeof(HangUpAI), nameof(HangUpAI.UpdateCloseRangeEscapeMovement));
        Plugin.Find(target);
        h.Patch(target, prefix: new HarmonyMethod(typeof(AutopilotEscape), nameof(Once)),
            finalizer: new HarmonyMethod(typeof(AutopilotEscape), nameof(Last)));
    }

    static void Once(HangUpAI __instance)
    {
        reach = __instance.attackRange;
        __instance.attackRange = Math.Max(0f, reach - ESCAPE_MARGIN);
    }

    static void Last(HangUpAI __instance)
    {
        if (reach >= 0f)
            __instance.attackRange = reach;
        reach = -1f;
    }
}

// Chat moderator color (user request 2026-10-31): the server's moderator bots write in chat with the "mod" role and the [CM] tag
// (server/bot/moderation.py). The client's UIChatSystem.BuildMessageText chooses the color by role: admin #FF0000 (hides the tag, writes "Yönetici"
// instead of the channel), system gray, chatter the company color, other roles (mod included) #FFFFFF. R1: the line of a sender with the "mod" role
// is drawn with COLOR; the tag and channel name stay as they are ("[Global] [CM] Name").
static class ModeratorColor
{
    const string ROLE = "mod", COLOR = "#FFC83D", WHITE = "<color=#FFFFFF>";

    internal static void Apply(Harmony h)
    {
        MethodBase target = AccessTools.Method(typeof(UIChatSystem), nameof(UIChatSystem.BuildMessageText));
        Plugin.Find(target);
        h.Patch(target, postfix: new HarmonyMethod(typeof(ModeratorColor), nameof(Last)));
    }

    static void Last(ChatMessageVo message, ref string __result)
    {
        var u = message?.User;
        if (u == null || u.Usertype != ROLE || __result == null)
            return;
        int i = __result.IndexOf(WHITE, StringComparison.Ordinal);
        if (i >= 0)
            __result = __result.Substring(0, i) + "<color=" + COLOR + ">" + __result.Substring(i + WHITE.Length);
    }
}

// Auto-equip setting (user report 2026-10-31: even with "Auto-equip new items" off, reward items were being fitted): the box in Settings >
//   Gameplay (Tog9GameplayToggle) is set up on the client only with its label (UISettingsSystem.InitGameplay; no listener, not saved,
//   no field in GameplaySettingsRequest), and the server always fitted reward equipment into an empty slot (shop._reward). K1: after InitGameplay
//   the box is set up with the value in PlayerPrefs (default on); it is saved when it changes. When set up and when changed it sends the server a LegacyModule
//   "AEQ|1" / "AEQ|0" (game.py -> player profile auto_equip).
static class AutoEquip
{
    const string KEY = "openorbit_autoEquip";

    internal static void Apply(Harmony h)
    {
        MethodBase target = AccessTools.Method(typeof(UISettingsSystem), nameof(UISettingsSystem.InitGameplay));
        Plugin.Find(target);
        h.Patch(target, postfix: new HarmonyMethod(typeof(AutoEquip), nameof(After)));
    }

    static void After(UISettings self)
    {
        var box = self?.View?.Tog9GameplayToggle;
        if (box == null)
            return;
        bool is_open = PlayerPrefs.GetInt(KEY, 1) != 0;
        box.onValueChanged.RemoveAllListeners();
        box.SetIsOnWithoutNotify(is_open);
        box.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(Changed)));
        Send(is_open);
    }

    static void Changed(bool is_open)
    {
        PlayerPrefs.SetInt(KEY, is_open ? 1 : 0);
        PlayerPrefs.Save();
        Send(is_open);
    }

    static void Send(bool is_open)
    {
        var parts = new Il2CppSystem.Collections.Generic.List<string>();
        parts.Add("AEQ");
        parts.Add(is_open ? "1" : "0");
        NetConnectionHelper.SendLegacyModule(parts);
    }
}

// Engine trail streak (player report 2026-11-03): ship models come from an object pool (AAObjectPoolComponentSystem) and keep the position
//   they were released at; their TrailRenderer is cleared only in EnableClearTrail.OnEnable, before AfterUnitCreateCreateUnitView.RunAsync
//   moves the model to the new ship (ShipComponent.set_RealPosition). A ship that appeared drew one long trail from where the last ship of the
//   same model had left (bots log out at their station and jump at portals: a line towards the base or a portal; reproduced live by
//   removing a Piranha on the left of the screen and creating another one on the right). T1: after ResetShipTrail (the end of the
//   creation, after the move) the ship's trails are cleared.
static class ShipTrail
{
    internal static void Apply(Harmony h)
    {
        MethodBase target = AccessTools.Method(typeof(ShipComponentSystem), nameof(ShipComponentSystem.ResetShipTrail));
        Plugin.Find(target);
        h.Patch(target, postfix: new HarmonyMethod(typeof(ShipTrail), nameof(After)));
    }

    static void After(ShipComponent self)
    {
        var go = self?.GameObject;
        if (go == null)
            return;
        foreach (var trail in go.GetComponentsInChildren<TrailRenderer>(true))
            trail.Clear();
    }
}
