// The hangar never spins forever (player screenshot 2026-12-20: «завис ангар при снятии щитов» - the Drones tab stayed on "ЗАГРУЗКА..." while
// taking SG3N shields off the drones).
// What the 1.1.121 client does (disassembly 2026-12-20, notes in the t_hangar branch): every item move goes through
// HangarEquipmentMoveExtensions.TrySendEquipmentMove, which starts a HangarEquipmentMoveState on the HangarInventoryInfoComponent
// (TryBegin: Pending = true), sends HangarShipMoveItemsRequest and waits 15 s; HangarShipMoveItemsCommandHandler ends it (CompleteResult:
// Pending = false for every non-resonator move, result 1 or 0) and hides the window's LoadingImage. UINewHangarSystem.OnEndChanged (the drag
// end) shows LoadingImage BEFORE SendMoveItemRequest; while a move is Pending, SendMoveItemRequest sends nothing and leaves LoadingImage
// on (HangarEquipmentMoveState.Matches). So one move whose answer is lost (or a state the 15 s timer cannot clear: RequireRefresh does
// nothing when ShipId is 0) leaves the window spinning and swallows every later drag - with no request reaching the server, which is what
// the server logs show (every HangarShipMoveItemsRequest of the 1.1.120/1.1.121 sessions was answered, the shield removals never arrived;
// the same removals on the server in-process answer correctly, _scratch/t_hangar.py).
// The guard: when LoadingImage has been on for LIMIT seconds (the client's own timeout is 15 s), the stuck move state is written to the log
// (so a next report says which case it was), Pending is cleared and the picture hidden; the next drag is sent normally.
using System;
using DarkOrbit;
using UnityEngine;

namespace OpenOrbit;

public class HangarMoveGuard : MonoBehaviour
{
    public HangarMoveGuard(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const float LIMIT = 6f;                   // 2026-12-21 (user: "зависает при снятии двух лазеров с дрона"): the server answers a move within a frame or two
    float next, since = -1f;
    static int cleared;

    // LiveCheck
    internal static string Report() => $"stuck hangar moves cleared {cleared}";

    void Update()
    {
        if (Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + 0.5f;
        try
        {
            var hangar = DroneDesignSlots.hangar;              // caught from ShowShipManageWindow / OnCallBackHangar
            var img = hangar != null && hangar.IsOpen ? hangar.View?.LoadingImage : null;
            if (img == null || !img.gameObject.activeSelf)
            {
                since = -1f;
                return;
            }
            if (since < 0f)
                since = Time.unscaledTime;
            if (Time.unscaledTime - since < LIMIT)
                return;
            since = -1f;
            var state = MoveState();
            string what = state == null ? "no move state"
                : $"pending {state._Pending_k__BackingField}, needsRefresh {state._NeedsRefresh_k__BackingField}, " +
                  $"ship {state._ShipId_k__BackingField}, hangar {state._HangarId_k__BackingField}, revision {state._Revision_k__BackingField}, " +
                  $"result {state._resultReceived}, equipment {state._equipmentReceived}, timedOut {state._timedOut}";
            if (state != null)
                state._Pending_k__BackingField = false;
            img.gameObject.SetActive(false);
            cleared++;
            Log?.LogWarning($"hangar: loading picture on for {LIMIT:0} s, cleared ({what})");
        }
        catch (Exception e)
        {
            Log?.LogWarning("hangar move guard: " + e.Message);
            next = Time.unscaledTime + 5f;
        }
    }

    static HangarEquipmentMoveState MoveState()
    {
        foreach (var scene in new[] { Game.ZoneScene, Game.Scene })
        {
            var c = scene != null ? scene.GetComponent<HangarInventoryInfoComponent>() : null;
            if (c != null && c.MoveState != null)
                return c.MoveState;
        }
        return null;
    }
}
