// Item pictures the client's atlas lacks (user report 2026-11-15: the red and blue booty keys were white squares in the shop): the atlas has
// only their 30x30 pictures (booty-key-red_30x30, booty-key-blue_30x30) while the shop asks for the 100x100 ones; the same keys' big pictures
// are there under the "overhaul-march" deal names. A prefix on the client's picture loaders changes the missing name to the existing one.
// Pictures the client has none of at all (user request 2026-12-05: the UGS-HP01 shield generator, whose data the client has, had no icon):
// the panel copies its own on PLAY to BepInEx/openorbit/item_icons/<sprite name>.png (ugs-hp01_100x100.png ...). Every icon of the client
// ends in SpriteAtlas.GetSprite (IconHelper.LoadIconSprite -> ResourcesComponentSystem.LoadSpriteAtlas -> GetSprite; UIItemSystem.
// SplitIconIdToSprite goes the same way): when the atlas answers "no such picture" for one of those names, a postfix gives the plugin's
// own sprite; ResourcesComponentSystem.LoadSprite (by path) the same.
// Auction lots shown as white squares (user report 2026-12-15: Shop Discount for 1 week, Voyagers VIP Badge and VoG Vanguard in the weekly
// list): an auction row asks for "<the lootId's last '_' part>_30x30" (UIAuctionSystem.SetBidItemInfo), the lot's info box for its _100x100
// (ItemVo.GetLoot100X100), the history and the inventory the same names. The client has some of these pictures only in the other size and
// others only under the shop deal that holds exactly one of the item (event-deal-vog-vanguard_30x30); SAME gives them those. Whole names only:
// an alias is a part of the deal's own picture name ("vog-vanguard_30x30" in "event-deal-vog-vanguard_30x30"), and replacing a part of a
// name would break the shop tiles of those deals.
// Achievement pictures (user report 2026-12-18: white squares in the pilot dossier's ДОСТИЖЕНИЯ): the AchievementIcon atlas goes through
// the same loader; see ACHIEVEMENTS.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.U2D;

namespace OpenOrbit;

static class MissingIcons
{
    internal static BepInEx.Logging.ManualLogSource Log;
    // a missing picture -> the client's own one, whole sprite names only (see Fix). The panel's auction pages draw the same lots: a change
    // here belongs in panel.js too
    static readonly Dictionary<string, string> SAME = new(StringComparer.Ordinal)
    {
        ["booty-key-red_100x100"] = "booty-key-overhaul-march-red_100x100",
        ["booty-key-blue_100x100"] = "booty-key-overhaul-march-blue_100x100",
        // the Extra Gold Pass has no picture at all in 1.1.119 (user report 2026-11-27): the Gold Pass's
        ["ext-gold-pass_100x100"] = "gold-pass_100x100",
        ["ext-gold-pass_30x30"] = "gold-pass_30x30",
        // auction lots (2026-12-15). Shop Discount and Ice Portal: their own picture in the other size; the two VIP badges and the Vanguard:
        // the picture of the shop deal that holds exactly one of them; Cubi Portal: the Chaos Cubikon CPU's (the client's item that also
        // summons a Cubikon); the Apis and Zeus blueprint parts' info box: their 30x30 (the client has no 100x100)
        ["shop-discount-week-1_30x30"] = "shop-discount-week-1_100x100",
        ["voyagers-vip-badge_30x30"] = "event-deal-voyagers-vip-badge_30x30",
        ["voyagers-vip-badge_100x100"] = "event-deal-voyagers-vip-badge_100x100",
        ["vog-vanguard_30x30"] = "event-deal-vog-vanguard_30x30",
        ["vog-vanguard_100x100"] = "event-deal-vog-vanguard_100x100",
        ["recall-pass-vip-badge_30x30"] = "event-deal-return-pass-vip-badge_30x30",
        ["recall-pass-vip-badge_100x100"] = "event-deal-return-pass-vip-badge_100x100",
        ["frozen-portal_30x30"] = "frozen-portal_100x100",
        ["cubi-portal_30x30"] = "alien-cpu-cubikon_30x30",
        ["cubi-portal_100x100"] = "alien-cpu-cubikon_100x100",
        ["apis-part_100x100"] = "apis-part_30x30",
        ["zeus-part_100x100"] = "zeus-part_30x30",
        // the Doppler lot the user kept (2026-12-15: "Оставить, дать картинки"): the Bonus Box Loot Booster's picture. The two gate keys of the
        // same answer have no client picture to borrow: the panel ships its own drawn ones (ui/images/items/access-scg / access-hsg, item_icons)
        ["bonusbox-doppler-week-1_30x30"] = "bb-01_30x30",
        ["bonusbox-doppler-week-1_100x100"] = "bb-01_100x100",
        // Assembly ammunition the client has no picture of at all (user screenshot 2026-12-21: a white square in the recipe list): the
        // Curcubitor mine the pumpkin's, the ice mine the slowdown mine's, TB-01 the IM-01 mine's, the Frozen Claw rocket the R-IC3 ice rocket's
        ["cc-01_30x30"] = "pumpkin-smile_30x30",
        ["cc-01_100x100"] = "pumpkin-smile_100x100",
        ["ice-01_30x30"] = "slm-01_30x30",
        ["ice-01_100x100"] = "slm-01_100x100",
        ["tb-01_30x30"] = "im-01_30x30",
        ["tb-01_100x100"] = "im-01_100x100",
        ["frozen-claw-rocket_30x30"] = "r-ic3_30x30",
        ["frozen-claw-rocket_100x100"] = "r-ic3_100x100",
        ["fwx-com_100x100"] = "fwx-com-eic_100x100",
        // achievement pictures (2026-12-18, see ACHIEVEMENTS): the Summer Mutation's first grade has no small picture (the completion
        // popup's): its own list picture, drawn smaller in the popup's place
        ["achievement_event_summer-mutation_1_30x30"] = "achievement_event_summer-mutation_1_63x63",
    };

    // Achievement pictures (user report 2026-12-18: white squares in the pilot dossier's ДОСТИЖЕНИЯ, "Хомяк" among them). The client names a
    // level's picture <achievement>_<grade>_63x63 (the lists), _150x150 (the tip) and _30x30 (the completion popup) after the level number
    // the server sends, and keys an achievement's levels by the XML's grade (AchievementPattern.Parse: Levels[grade]); the server sent the
    // level's place instead (Hamster: one level, grade 2, sent as 1), fixed in achievement.py. Every grade of an enabled achievement has its
    // three pictures in the AchievementIcon atlas, but the one in SAME. The achievements the client's own XML switches off (enabled="false";
    // the server never sends them) have none at all: each gets the pictures of a fitting other achievement (exact names, all three sizes),
    // so switching one on later brings no white square either.
    static readonly (string id, int grade, string donor)[] ACHIEVEMENTS =
    {
        ("achievement_collect_ammunition-shop", 2, "achievement_collect_ammunition-box_2"),             // ammunition
        ("achievement_discover_equip-generator-shield", 1, "achievement_ability_shield-recharge_1"),    // a shield
        ("achievement_discover_equip-generator-speed", 1, "achievement_ability_travel-mode_1"),        // speed
        ("achievement_discover_equip-laser", 1, "achievement_lasershots_1"),                           // lasers
        ("achievement_discover_equip-shipdesign", 1, "achievement_misc_destroy-shiptype_2"),           // ships
        ("achievement_discover_equip-shipdesigns", 1, "achievement_misc_destroy-player-shiptype_2"),
        ("achievement_discover_extras", 1, "achievement_discover_homemaps_1"),                         // discovery
        ("achievement_discover_shipdesigns", 1, "achievement_misc_destroy-shiptype_2"),
        ("achievement_factory_build-techs", 1, "achievement_factory_chaindestroyer_1"),                // techs
        ("achievement_factory_tech-usage", 2, "achievement_factory_chaindestroyer_1"),
        ("achievement_misc_booster", 1, "achievement_misc_lasershow_1"),                               // power
        ("achievement_misc_booster-event", 1, "achievement_misc_whizzed_1"),
        ("achievement_misc_destroy-admin", 2, "achievement_pvp_destroy-player_2"),                     // a player destroyed
        ("achievement_misc_destroy-player-mines", 2, "achievement_mines_2"),                           // mines
        ("achievement_misc_destroyed-by-radiation", 1, "achievement_misc_destroy-npc-radiation_1"),    // radiation
        ("achievement_misc_destroyed-by-streuner", 1, "achievement_misc_galaxy-gate-streuner_1"),      // Streuner
        ("achievement_misc_one-hit-wonder", 3, "achievement_player-cloaked_3"),                        // while cloaked
        ("achievement_misc_petkiller", 1, "achievement_petlevel_1"),                                   // the P.E.T.
        ("achievement_misc_skill-harmony", 2, "achievement_experience_2"),                             // skills
        ("achievement_misc_softie", 1, "achievement_pet_playtime_1"),                                  // the P.E.T.'s heart
        ("achievement_pet_equip-aiprotocol", 1, "achievement_petlevel_1"),
        ("achievement_pet_equip-gear", 1, "achievement_petlevel_1"),
        ("achievement_pet_equip-pet", 1, "achievement_petlevel_1"),
        ("achievement_pet_kamikaze", 1, "achievement_pvp_destroy-player_1"),
        ("achievement_pet_prometium", 1, "achievement_pet_bonusboxes_1"),                              // the P.E.T. collecting
        ("achievement_pvp_destroy-player-timed", 2, "achievement_pvp_destroy-player_2"),
        ("achievement_pvp_destroy-player-timed", 3, "achievement_pvp_destroy-player_3"),
        ("achievement_skylab_maxout", 1, "achievement_playerlevel_1"),                                 // levels
        ("achievement_skylab_robot-boost", 1, "achievement_drone_formation-drones_1"),                 // robots
        ("achievement_skylab_seprom", 1, "achievement_collect_uridium_1"),                             // a resource
        ("achievement_skylab_transport", 1, "achievement_dispatch_retriever_1"),                       // transport
        ("achievement_social_clan-create", 1, "achievement_social_group-founder_1"),                   // a group
        ("achievement_social_clan-join", 1, "achievement_social_group-friend_2"),
        ("achievement_social_clan-member", 1, "achievement_social_group-founder_1"),
        ("achievement_social_clan-member", 2, "achievement_social_group-playtime_2"),
        ("achievement_social_clan-member", 3, "achievement_social_group-playtime_3"),
        ("achievement_social_dailylogin", 1, "achievement_playtime_1"),                                // time
        ("achievement_social_friend-invites", 1, "achievement_social_friendinvites_1"),                // friends
        ("achievement_social_friend-invites", 2, "achievement_social_friendinvites_2"),
        ("achievement_social_friendlist", 1, "achievement_social_friendinvites_1"),
        ("achievement_social_friendlist", 2, "achievement_social_group-friend_2"),
        ("achievement_social_friendlist-member", 1, "achievement_social_group-friend_2"),
        ("achievement_social_profile-likes", 1, "achievement_pet_playtime_1"),                         // a heart: a like
        ("achievement_social_profile-views", 1, "achievement_honor_1"),                                // renown
        ("achievement_social_profile-views", 2, "achievement_honor_2"),
        ("achievement_test-dummy", 1, "event_title_icon"),             // the client's own picture of an achievement it does not know
    };
    static readonly string[] ACHIEVEMENT_SIZES = { "63x63", "150x150", "30x30" };

    static MissingIcons()
    {
        foreach (var (id, grade, donor) in ACHIEVEMENTS)
            foreach (var size in ACHIEVEMENT_SIZES)
                SAME[$"{id}_{grade}_{size}"] = $"{donor}_{size}";
    }

    static readonly HashSet<string> said = new(StringComparer.Ordinal);       // aliases already in the log (each once)
    static readonly char[] SLASHES = { '/', '\\' };

    internal static void Apply(Harmony h)
    {
        int n = 0;
        // (type, method, parameter types, prefix): the exact overload (a name alone was ambiguous: AmbiguousMatchException, live log
        // 2026-11-15) and the prefix that names its string parameters
        foreach (var (type, name, args, pre) in new[] {
                     (typeof(IconHelper), "LoadIconSprite", new[] { typeof(string), typeof(string) }, nameof(Two)),
                     (typeof(IconHelper), "LoadIconSpriteAsync", new[] { typeof(string), typeof(string) }, nameof(Two)),
                     // the callback overload (2026-12-20): the hangar's P.E.T. tab loads its big picture with it (see PET_TOP)
                     (typeof(IconHelper), "LoadIconSpriteAsync", new[] { typeof(string), typeof(string), typeof(Il2CppSystem.Action<Sprite>) }, nameof(Two)),
                     (typeof(UIItemSystem), "SplitIconIdToSprite", new[] { typeof(string) }, nameof(First)),
                     (typeof(ResourcesComponentSystem), "LoadSprite", new[] { typeof(ResourcesComponent), typeof(string) }, nameof(Second)) })
        {
            try
            {
                var m = AccessTools.Method(type, name, args);
                if (m == null)
                    continue;
                h.Patch(m, prefix: new HarmonyMethod(typeof(MissingIcons), pre));
                n++;
            }
            catch (Exception e)
            {
                Log?.LogWarning($"missing pictures: {type.Name}.{name} not patched: {e.Message}");
            }
        }
        if (n == 0)
            throw new MissingMethodException("no picture loader found");
        try
        {
            ApplyOwn(h);
        }
        catch (Exception e)
        {
            Log?.LogWarning("own item pictures not patched: " + e.Message);
        }
        try
        {
            var lv = AccessTools.Method(typeof(ItemLevels), nameof(ItemLevels.GetItemByLevelName), new[] { typeof(string) });
            if (lv == null)
                throw new MissingMethodException("ItemLevels.GetItemByLevelName");
            h.Patch(lv, prefix: new HarmonyMethod(typeof(MissingIcons), nameof(PetLevelItem)));
            // the shop's P.E.T. item text must never abort the level click (ClickToggle would stop before the title, price and description)
            var attrs = AccessTools.Method(typeof(UIShopSystem), "ReturnPetEquipmentAttributes");
            if (attrs != null)
                h.Patch(attrs, finalizer: new HarmonyMethod(typeof(MissingIcons), nameof(PetAttrsSafe)));
        }
        catch (Exception e)
        {
            Log?.LogWarning("P.E.T. level items not patched: " + e.Message);
        }
    }

    // The hangar's P.E.T. tab lost its equipment and every slot (user 2026-12-20: «пропало снаряжение пета и ячейки», P.E.T. level 37).
    // Not the picture fix: UINewHangarSystem.CreateTabSlot (1.1.121 disassembly 2026-12-20) loads the pet10-<level>_top picture with a
    // callback, then (synchronously, untouched by that) takes ItemDataProvider.GetItem("pet_pet10").levels.GetItemByLevelName("pet_pet10" +
    // <level>) for the 'slotable' trait that sizes the lasers / generators / gears / protocols rows. The client's item code Puts the levels
    // pet_pet100 .. pet_pet1020 only, and GetItemByLevelName is a bare Dictionary indexer: "pet_pet1037" threw KeyNotFoundException, which
    // aborted the tab build after the picture (so: picture, no slots). The server's P.E.T. goes to level 50 (as the pictures, see PET_LOOK_MAX):
    // a missing P.E.T. level reads the highest level the client has (20); the world's slot counts still come from item_slots.json (ItemSlots).
    const string PET_ITEM = "pet_pet10";
    static int petItemShown;

    static void PetLevelItem(ItemLevels __instance, ref string __0)
    {
        try
        {
            string s = __0;
            if (s == null)
                return;
            var levels = __instance._levels;
            if (levels == null || levels.ContainsKey(s))
                return;
            if (s.Length > PET_ITEM.Length && s.StartsWith(PET_ITEM, StringComparison.Ordinal)
                && int.TryParse(s.Substring(PET_ITEM.Length), out int lv) && lv > 0)
            {
                for (int i = Math.Min(lv - 1, 200); i >= 0; i--)
                    if (levels.ContainsKey(PET_ITEM + i))
                    {
                        if (petItemShown++ < 3)
                            Log?.LogInfo($"P.E.T. level item: {s} -> {PET_ITEM}{i}");
                        __0 = PET_ITEM + i;
                        return;
                    }
                return;
            }
            // the shop's "3X" button (ClickToggle -> ReturnPetEquipmentAttributes(lootId + "3X"), 2026-12-21: G-KK1 3X threw a
            // NullReferenceException and the window kept level 1's text): level 4 if the client has it, else the highest lower one
            if (s.Length > 2 && s.EndsWith("3X", StringComparison.OrdinalIgnoreCase))
            {
                string b = s.Substring(0, s.Length - 2);
                foreach (var c in new[] { b + "4", b + "3", b + "2", b + "1", b + "0" })
                    if (levels.ContainsKey(c))
                    {
                        if (petItemShown++ < 6)
                            Log?.LogInfo($"level item: {s} -> {c}");
                        __0 = c;
                        return;
                    }
                return;
            }
            // (2026-12-21) any other item with a level the client's data lacks (the P.E.T. gears' new 4th level "3X": G-KK1, G-TRA1 ...;
            // the server's pet._gear_level4): the name is <lootId><level>; the highest lower level the client has stands in
            for (int k = 1; k <= 2 && k < s.Length; k++)
            {
                if (!int.TryParse(s.Substring(s.Length - k), out int l) || l <= 0)
                    continue;
                string b = s.Substring(0, s.Length - k);
                for (int i = Math.Min(l - 1, 99); i >= 0; i--)
                    if (levels.ContainsKey(b + i))
                    {
                        if (petItemShown++ < 6)
                            Log?.LogInfo($"level item: {s} -> {b}{i}");
                        __0 = b + i;
                        return;
                    }
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning("P.E.T. level item: " + e.Message);
        }
    }

    static Exception PetAttrsSafe(Exception __exception, ref string __result)
    {
        if (__exception != null)
        {
            if (petItemShown++ < 6)
                Log?.LogWarning("shop P.E.T. item text: " + __exception.GetType().Name + " (shown without its attributes)");
            __result = "";
        }
        return null;
    }

    // ---- the plugin's own pictures (item_icons)
    static readonly Dictionary<string, string> ownFiles = new(StringComparer.OrdinalIgnoreCase);     // sprite name -> file
    static readonly Dictionary<string, Sprite> ownSprites = new(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> ownBases = new(StringComparer.OrdinalIgnoreCase);                 // ugs-hp01 (a size the folder lacks is logged)
    static readonly HashSet<string> missed = new(StringComparer.OrdinalIgnoreCase);
    static int ownShown;

    static void ApplyOwn(Harmony h)
    {
        string dir = Path.Combine(Paths.BepInExRootPath, "openorbit", "item_icons");
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                ownFiles[name] = f;
                int cut = name.LastIndexOf('_');
                ownBases.Add(cut > 0 ? name.Substring(0, cut) : name);
            }
        if (ownFiles.Count == 0)
            return;
        var get = AccessTools.Method(typeof(SpriteAtlas), nameof(SpriteAtlas.GetSprite), new[] { typeof(string) });
        if (get == null)
            throw new MissingMethodException("SpriteAtlas.GetSprite");
        h.Patch(get, postfix: new HarmonyMethod(typeof(MissingIcons), nameof(AtlasAfter)));
        var load = AccessTools.Method(typeof(ResourcesComponentSystem), "LoadSprite", new[] { typeof(ResourcesComponent), typeof(string) });
        if (load != null)
            h.Patch(load, postfix: new HarmonyMethod(typeof(MissingIcons), nameof(PathAfter)));
        Log?.LogInfo($"own item pictures: {ownFiles.Count} ({string.Join(", ", ownFiles.Keys)})");
    }

    static void AtlasAfter(string __0, ref Sprite __result)
    {
        if (__result != null || string.IsNullOrEmpty(__0))
            return;
        var s = Own(__0);
        if (s != null)
            __result = s;
    }

    static void PathAfter(string __1, ref Sprite __result)
    {
        if (__result != null || string.IsNullOrEmpty(__1))
            return;
        var s = Own(Path.GetFileNameWithoutExtension(__1));
        if (s != null)
            __result = s;
    }

    // the sprite of an own picture (made once, kept for the session) or null
    static Sprite Own(string name)
    {
        if (!ownFiles.TryGetValue(name, out var file))
        {
            foreach (var b in ownBases)                   // one of ours in a size the folder lacks: said once (live checks name the size)
                if (name.StartsWith(b, StringComparison.OrdinalIgnoreCase) && missed.Add(name))
                    Log?.LogInfo($"own item picture: the client asked for {name}, no such file");
            return null;
        }
        if (ownSprites.TryGetValue(name, out var s) && s != null)
            return s;
        try
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(t, (Il2CppStructArray<byte>)File.ReadAllBytes(file), true))
                return null;
            t.name = "openorbit_" + name;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            ownSprites[name] = s;
            if (ownShown++ < 8)
                Log?.LogInfo($"own item picture: {name} ({t.width}x{t.height}) given to the client");
            return s;
        }
        catch (Exception e)
        {
            Log?.LogWarning($"own item picture {name}: {e.Message}");
            return null;
        }
    }

    // LiveCheck: the own pictures and what was asked
    internal static string Report() => $"own pictures {ownFiles.Count}, made {ownSprites.Count} ({string.Join(", ", ownSprites.Keys)}), asked without a file: {string.Join(", ", missed)}";

    static void Two(ref string __0, ref string __1)
    {
        __0 = Fix(__0);
        __1 = Fix(__1);
    }

    static void First(ref string __0) => __0 = Fix(__0);

    static void Second(ref string __1) => __1 = Fix(__1);

    // the P.E.T. window's picture of the P.E.T. at its level (UIPetSystem.LevelUpdate: LoadIconSprite("Items", "pet_level_<level>")): the
    // client has them for levels 0-20, the server's P.E.T. goes up to 50 (player report 2026-12-08: "Pet level 50 isn't displayed"); a higher
    // level shows the level-20 look
    internal const int PET_LOOK_MAX = 20;
    const string PET_LEVEL = "pet_level_";
    static int petShown;

    // The hangar's P.E.T. tab (player screenshot 2026-12-20: "a big white rectangle" above ПЕРЕИМЕНОВАТЬ, P.E.T. level 37): UINewHangarSystem.
    // CreateTabSlot loads LoadIconSpriteAsync("Items", "<last '_' part of the P.E.T. lootId>-<level>_top", callback) = "pet10-37_top"; the
    // Items atlas has pet10-0_top .. pet10-20_top only, so a higher level shows the level-20 picture (as pet_level_ above)
    const string PET_TOP = "pet10-", PET_TOP_END = "_top";

    static string PetTop(string s)
    {
        if (!s.EndsWith(PET_TOP_END, StringComparison.Ordinal)
            || !int.TryParse(s.Substring(PET_TOP.Length, s.Length - PET_TOP.Length - PET_TOP_END.Length), out int lv) || lv <= PET_LOOK_MAX)
            return s;
        if (petShown++ < 3)
            Log?.LogInfo($"missing picture: {s} -> {PET_TOP}{PET_LOOK_MAX}{PET_TOP_END}");
        return PET_TOP + PET_LOOK_MAX + PET_TOP_END;
    }

    static string PetLevel(string s)
    {
        if (!s.StartsWith(PET_LEVEL, StringComparison.Ordinal) || !int.TryParse(s.Substring(PET_LEVEL.Length), out int lv) || lv <= PET_LOOK_MAX)
            return s;
        if (petShown++ < 3)
            Log?.LogInfo($"missing picture: {s} -> {PET_LEVEL}{PET_LOOK_MAX}");
        return PET_LEVEL + PET_LOOK_MAX;
    }

    // a missing picture's name, alone or as the file name of a path (ResourcesComponentSystem.LoadSprite), becomes the existing one. Whole
    // names only (2026-12-15; it was a part of the name before): "vog-vanguard_30x30" must not change "event-deal-vog-vanguard_30x30".
    // Every picture load goes through here: one look-up, for a path one more
    static string Fix(string s)
    {
        if (string.IsNullOrEmpty(s))
            return s;
        if (s.Length > 10 && s[0] == 'p' && s.StartsWith(PET_LEVEL, StringComparison.Ordinal))
            return PetLevel(s);
        if (s.Length > 10 && s[0] == 'p' && s.StartsWith(PET_TOP, StringComparison.Ordinal))
            return PetTop(s);
        if (SAME.TryGetValue(s, out var r))
            return Said(s, s, r);
        int slash = s.LastIndexOfAny(SLASHES);
        if (slash < 0)
            return s;
        int dot = s.LastIndexOf('.');
        if (dot <= slash)
            dot = s.Length;                              // no extension
        string name = s.Substring(slash + 1, dot - slash - 1);
        if (!SAME.TryGetValue(name, out r))
            return s;
        return Said(name, s, s.Substring(0, slash + 1) + r + s.Substring(dot));
    }

    // the replacement, written to the log once per alias
    static string Said(string alias, string s, string r)
    {
        lock (said)
            if (said.Add(alias))
                Log?.LogInfo($"missing picture: {s} -> {r}");
        return r;
    }
}
