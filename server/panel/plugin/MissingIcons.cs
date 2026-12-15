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
    };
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
