// The client's own on-screen message lines under the Log tab (fix 2026-12-13 after the live dry run of 2026-12-12: the tab and its gains
// strip at the top centre covered them, and at y 132 the tab sat in the middle of a kill's burst, which reaches y 200 with a cargo box).
//   * The lines: InstantLogComponent (UINotice; InstantLogViewConfiguration DisplayTime 5, MaxEntries 4, Width 300), newest on top, all of
//     them when more than 4 come in one frame. Each message is a 'Notice_InstantMessage' clone under Global/NoticeInfoRoot, made at once by
//     InstantMessageItem's constructor (InstantLogComponentSystem.AddMessage: MessageBuffer) and destroyed by its Dispose /
//     HandleFadeOutComplete (no pool: a clone never comes back with an old place). A frame later (Update's 0.01 s tween, then Draw) it moves
//     to DisplayBuffer and LayoutDisplayBuffer (also after every faded entry) moves each entry's 'Text' child only (MoveTo: y -(the heights
//     + 6 of the entries above it)); the entry's root stays anchored at the top centre where it was made, so a y given to the root stays
//     and adds to the client's layout.
//   * NoticeInfoRoot and WindowRoot (the Log tab's parent) are both screen-space-camera canvases on the UI camera without a CanvasScaler:
//     one unit is one screen pixel in both, from the same top edge and centre, at every resolution: the tab's numbers place the lines.
//   * LogWindow says every frame where they go (Follow, from its own managed numbers): nothing is touched unless that place moved. Postfixes
//     on AddMessage (a new message's object, not laid out yet: no frame at the old place) and LayoutDisplayBuffer put new entries there.
//   * Back at their own place (0) on every way out: the tab dragged away or low on the screen, hidden, out of space, the setting off, the
//     window not built or failing (LogWindow.Update's finally); both buffers, so a message still waiting for its layout comes back too.
//   * Nothing the client released is used: a disposed InstantLogComponent is dropped (the client's next call hands the live one), an entry
//     whose object was destroyed is skipped; the postfixes never throw into the client's own calls.
using System;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;

namespace OpenOrbit;

static class ClientLines
{
    internal static BepInEx.Logging.ManualLogSource Log;
    internal const float HALF_W = 150f;              // InstantLogViewConfiguration.Width 300, centred on the screen
    internal const float REACH = 240f;               // a tab whose top is within this many units of the screen's top takes them below it
    static InstantLogComponent lines;                // the client's component, from its own last call
    static float at;                                 // how far below their own place the entries are put now (0: not moved)
    static bool displaced;                           // entries may still stand at a place of ours (a way back that could not reach them yet)
    static bool hooked;
    static int count, moves, said;

    internal static float At => at;

    internal static bool Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(InstantLogComponentSystem), nameof(InstantLogComponentSystem.LayoutDisplayBuffer));
        if (m == null)
        {
            Log?.LogWarning("log window: InstantLogComponentSystem.LayoutDisplayBuffer not found (the client's message lines stay where they are)");
            return false;
        }
        h.Patch(m, postfix: new HarmonyMethod(typeof(ClientLines), nameof(LaidOut)));
        hooked = true;
        var add = AccessTools.Method(typeof(InstantLogComponentSystem), nameof(InstantLogComponentSystem.AddMessage));
        if (add != null)
            h.Patch(add, postfix: new HarmonyMethod(typeof(ClientLines), nameof(Added)));
        else
            Log?.LogWarning("log window: InstantLogComponentSystem.AddMessage not found (a new client line shows a frame at its own place)");
        return true;
    }

    // the client laid its entries out again (a new batch, a faded entry); also the way back for entries a restore could not reach (no
    // component at hand then)
    static void LaidOut(InstantLogComponent __0)
    {
        lines = __0;
        if (at != 0f || displaced)
            Put(at);
    }

    // the client made a message: its object stands at the top until its layout a frame later; only the waiting ones are put (the shown
    // entries stand where they are)
    static void Added(InstantLogComponent __0)
    {
        lines = __0;
        if (at == 0f || __0 == null)
            return;
        try
        {
            if (__0.IsDisposed)
                return;
            displaced = true;
            Place(__0.MessageBuffer, HudKit.V2(0f, -at));
        }
        catch (Exception e)
        {
            lines = null;
            if (said++ < 4)
                Log?.LogWarning("log window: client lines: " + e.Message);
        }
    }

    // every frame from LogWindow: the place the entries should have (units below their own); a Unity call only when it moved
    internal static void Follow(float y)
    {
        if (y != at)
            Put(y);
    }

    static void Put(float y)
    {
        at = y;
        var l = lines;
        if (l == null)
            return;                                  // no call seen yet: the client's next one puts them there
        try
        {
            if (l.IsDisposed)
            {
                lines = null;                        // released (a rebuilt scene): the client's next call hands the live one
                return;
            }
            if (y != 0f)
                displaced = true;
            var p = HudKit.V2(0f, -y);
            int n = Place(l.DisplayBuffer, p);
            Place(l.MessageBuffer, p);               // made, not laid out yet
            if (y == 0f)
                displaced = false;                   // every entry is back at its own place
            count = n;
            moves++;
        }
        catch (Exception e)
        {
            lines = null;                            // taken again from the client's next call
            if (said++ < 4)
                Log?.LogWarning("log window: client lines: " + e.Message);
        }
    }

    // each entry's root at p (anchored at the top centre, as the client made it); the number of entries
    static int Place(Il2CppSystem.Collections.Generic.List<InstantMessageItem> list, Vector2 p)
    {
        if (list == null)
            return 0;
        int n = list.Count;
        for (int i = 0; i < n; i++)
        {
            var item = list[i];
            var go = item != null ? item._gameObject : null;
            if (go == null)                          // (Unity's check: an object destroyed with its scene is skipped)
                continue;
            var rt = go.transform.TryCast<RectTransform>();
            if (rt != null)
                rt.anchoredPosition = p;
        }
        return n;
    }

    // LiveCheck (LogWindow.Report): the wanted place and, read back, where the client's entries stand now
    internal static string Report()
    {
        if (!hooked)
            return "client lines not followed (LayoutDisplayBuffer not found)";
        string now = lines == null ? ", no client call seen yet" : "";
        try
        {
            var l = lines;
            var list = l != null && !l.IsDisposed ? l.DisplayBuffer : null;
            if (list != null)
            {
                var b = new System.Text.StringBuilder();
                for (int i = 0; i < list.Count; i++)
                {
                    var go = list[i] != null ? list[i]._gameObject : null;
                    var rt = go != null ? go.transform.TryCast<RectTransform>() : null;
                    b.Append(i == 0 ? "" : " ").Append(rt != null ? FormattableString.Invariant($"{-rt.anchoredPosition.y:0}") : "-");
                }
                now = $", {list.Count} shown now, their roots at y [{b}]";
            }
        }
        catch (Exception e)
        {
            now = ", not read: " + e.Message;
        }
        return FormattableString.Invariant($"client lines put {at:0} below their place ({moves} moves, {count} entries at the last){now}{(at == 0f && displaced ? ", a way back still to reach them" : "")}");
    }
}
