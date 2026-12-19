// A hit that did no damage shows 0 (2026-12-18, the Zeta Devourer report: "стреляю в мобов но полоска здоровья не меняется").
// The server sends a hit on an alien that takes no damage (its Insta-Shield: a gate boss while its escort lives, Delta's protected aliens,
// the Devourer under the escort-shield rule, Battleray while its Interceptors live; ammo it is immune to) as AttackHitCommand damage 0.
// 2026-12-19 (live check of the round): the client 1.1.120 draws NO number at all for such a hit: FightHelper.Damage(AttackHitCommand)
// (GameAssembly 0x102c40c0) reads the damage once ([cmd+0x28] -> local) and skips the whole number when it is 0 (0x102c4642: cmp local, 0;
// je 0x102c49f8), so the shots at a shielded alien just showed nothing (the "МИМО!" seen next to the hero are real misses on the hero,
// AttackMissedCommand). The first version cleared replaceZeroWithMiss in a prefix of DamageReceivedEffect's CONSTRUCTOR: never reached
// (no number is built for damage 0) and Il2CppInterop cannot detour IL2CPP constructors here anyway ("Failed to init IL2CPP patch backend
// for void DarkOrbit.DamageReceivedEffect::.ctor(...), using normal patch handlers: Derived classes must provide an implementation.").
// Now, with two hooks the client runs natively (both seen live):
//  1. prefix of FightHelper.Damage: a hit of damage 0 on any unit but the own ship (the own ship keeps the client's look) gets a note
//     (unit id, time) and its command's damage is set to MARK for the call, so the client builds the hit's number
//     (DamageReceivedEffect hitPointDelta = MARK + DamageReceivedParticle, its normal hit colour); the postfix puts 0 back into the command
//     (nothing else reads it: the method copies the fields at its start);
//  2. prefix of DamageReceivedParticle.InitClass (0x10796710, where the number's text is chosen: delta > 0 the number, 0 -> "0" or, with
//     ReplaceZeroWithMiss, "МИМО!"), now or a few frames later when the prefab is ready: an effect of delta MARK whose unit
//     (MapObjectEffect.Source.GetUnitId()) has a note at most KEEP s old gets delta 0 and ReplaceZeroWithMiss off -> "0"; the note is used up.
//     A real hit of exactly MARK damage on that unit in the same moment may swap with it; the count of numbers stays right.
// Called once per drawn number (a few a second: the server sends numbers only for the own ship and the selected target, one per second
// each). Log: "zero hits shown as 0: N" after the first one and every 100th.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using net.bigpoint.darkorbit.com.module;
using UnityEngine;

namespace OpenOrbit;

static class ZeroHits
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal static int Count;                  // zero hits drawn as 0
    const int MARK = 1;                         // the damage FightHelper.Damage sees for a hit of damage 0 (it draws no number for 0)
    const float KEEP = 5f;                      // seconds a note waits for its number
    const int MAX_NOTES = 64;
    static readonly List<(long id, float t)> notes = new();     // hits of damage 0 on another unit whose number is not drawn yet
    static AttackHitCommand marked;             // the command whose damage the prefix set to MARK (the postfix puts 0 back)
    static int warned;

    internal static int Waiting => notes.Count;

    internal static void Apply(Harmony h)
    {
        var hit = AccessTools.Method(typeof(FightHelper), nameof(FightHelper.Damage), new[] { typeof(AttackHitCommand) });
        var init = AccessTools.Method(typeof(DamageReceivedParticle), nameof(DamageReceivedParticle.InitClass), new[] { typeof(GameObject) });
        Plugin.Find(hit, init);
        h.Patch(hit, prefix: new HarmonyMethod(typeof(ZeroHits), nameof(Before)), postfix: new HarmonyMethod(typeof(ZeroHits), nameof(After)));
        h.Patch(init, prefix: new HarmonyMethod(typeof(ZeroHits), nameof(Init)));
    }

    // FightHelper.Damage(AttackHitCommand): a hit of damage 0 on any unit but the own ship gets a note and is drawn (damage MARK for the call)
    static void Before(AttackHitCommand __0)
    {
        marked = null;
        try
        {
            if (__0 == null || __0.damage != 0 || __0.victimId == Hero.UserId)
                return;
            float now = Time.unscaledTime;
            notes.RemoveAll(n => now - n.t > KEEP);
            if (notes.Count >= MAX_NOTES)
                return;
            notes.Add((__0.victimId, now));
            __0.damage = MARK;
            marked = __0;
        }
        catch (Exception e)
        {
            if (warned++ < 5)
                Log?.LogWarning("zero hits (hit): " + e.Message);
        }
    }

    static void After()
    {
        try
        {
            if (marked != null)
                marked.damage = 0;
        }
        catch (Exception e)
        {
            if (warned++ < 5)
                Log?.LogWarning("zero hits (hit, after): " + e.Message);
        }
        marked = null;
    }

    // DamageReceivedParticle.InitClass(GameObject): its effect's HitPointDelta / ReplaceZeroWithMiss decide the text right here
    static void Init(DamageReceivedParticle __instance)
    {
        if (notes.Count == 0)
            return;
        try
        {
            var e = __instance?._damageEffect;
            if (e == null || e.HitPointDelta != MARK)
                return;
            var unit = e.Source;
            if (unit == null)
                return;
            long id = unit.GetUnitId();
            float now = Time.unscaledTime;
            int k = notes.FindIndex(n => n.id == id && now - n.t <= KEEP);
            if (k < 0)
                return;
            notes.RemoveAt(k);
            e.HitPointDelta = 0;
            e.ReplaceZeroWithMiss = false;
            Count++;
            if (Count == 1 || Count % 100 == 0)
                Log?.LogInfo($"zero hits shown as 0: {Count}");
        }
        catch (Exception x)
        {
            if (warned++ < 5)
                Log?.LogWarning("zero hits (number): " + x.Message);
        }
    }
}
