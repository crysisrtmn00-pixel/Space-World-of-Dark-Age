// LiveCheck part of the galaxy map's alien tooltips (2026-12-20, SpaceMap.cs: user request 2026-12-19 «в звёздной системе на новые карты
// сделай, если нажать, то можно увидеть состав NPC на картах»; only when named, like every part since 2026-11-27):
//   starmap  the Star system window opened the player's way (its top-menu icon), the custom hexagons' state (raycast target, the client's
//            EventTriggerListener with its pointer enter / exit), then for each map of "maps" (default: the first two custom maps with a
//            hexagon, 4-5 and 1-1) the pointer on its hexagon: with "real" (default 1) the real cursor through WinInput (Unity's event system
//            gives the hexagon its pointer enter, as a player's mouse does), else or when that showed nothing the hexagon's own listener;
//            then the tooltip as shown: its map, name, level row, NPC rows, picture, size and whether it is all on the screen, and a
//            screenshot ("shots", default 1). At the end the pointer leaves (pointer exit hides the tooltip) and the cursor goes back.
using System;
using System.Collections.Generic;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Starmap1220(HashSet<string> only)
    {
        if (!only.Contains("starmap"))
            return;
        bool real = Arg("real", "1") != "0", shots = Arg("shots", "1") != "0";
        var ids = new List<int>();
        string list = Arg("maps");
        if (!string.IsNullOrEmpty(list))
            foreach (var s in list.Split(','))
                if (int.TryParse(s.Trim(), out int v))
                    ids.Add(v);
        if (ids.Count == 0)
        {
            int k = 0;
            foreach (var c in SpaceMap.CustomIds())
                if (k++ < 2)
                    ids.Add(c);
            ids.Add(29);
            ids.Add(1);
        }
        steps.Add(() =>
        {
            if (!IsOpen(WindowId.WindowIDSpaceMap))
                MenuClick(WindowId.WindowIDSpaceMap);
            return 2.5f;
        });
        steps.Add(() =>
        {
            StarmapReport();
            if (real)
                Log?.LogInfo("live check: starmap: game window " + WinInput.Front() + "; " + WinInput.State());
            return 0.5f;
        });
        foreach (int id in ids)
        {
            int m = id;
            steps.Add(() => { StarmapPoint(m, real); return 1.2f; });
            steps.Add(() =>
            {
                if (SpaceMap.LastTipMap != m || !StarmapTipShown())
                {
                    Log?.LogInfo($"live check: starmap {m}: no tooltip from the pointer (last {SpaceMap.LastTipMap}); the hexagon's own listener");
                    StarmapPoint(m, false);
                }
                return 0.6f;
            });
            steps.Add(() =>
            {
                StarmapTip(m);
                if (shots)
                    Shot($"starmap_{m}");
                return 0.4f;
            });
        }
        steps.Add(() =>
        {
            if (real)
                Log?.LogInfo("live check: starmap: pointer away " + WinInput.Move(new Vector2(Screen.width * 0.5f, Screen.height * 0.08f)));
            return 0.8f;
        });
        steps.Add(() =>
        {
            Log?.LogInfo($"live check: starmap: tooltip after the pointer left: shown {StarmapTipShown()}" + (real ? "; " + WinInput.RestoreCursor() : ""));
            return 0.2f;
        });
    }

    static Transform StarmapDiagram() => Window<UISpaceMap>(WindowId.WindowIDSpaceMap)?.View?.ConnectionDiagramTransform;

    static Transform StarmapHex(int id)
    {
        var d = StarmapDiagram();
        return d == null ? null : d.Find("openorbit_custom/hexes/map_" + id) ?? d.Find(id.ToString());
    }

    static bool StarmapTipShown()
    {
        var go = SpaceMap.LastTip?.GameObject;
        return go != null && go.activeInHierarchy;
    }

    static void StarmapReport()
    {
        var w = Window<UISpaceMap>(WindowId.WindowIDSpaceMap);
        var d = StarmapDiagram();
        var b = new System.Text.StringBuilder($"live check: starmap: window open {IsOpen(WindowId.WindowIDSpaceMap)}, entity {w != null}, " +
                                              $"ToolCom {w?.ToolCom != null}, diagram {d != null}");
        var hexes = d?.Find("openorbit_custom/hexes");
        b.Append($", custom hexagons {(hexes != null ? hexes.childCount : -1)}");
        if (hexes != null)
            for (int i = 0; i < hexes.childCount; i++)
            {
                var h = hexes.GetChild(i);
                var img = h.GetComponent<Image>();
                var l = h.GetComponent<EventTriggerListener>();
                b.Append($"\n  {h.name}: raycast {img != null && img.raycastTarget}, listener {l != null}, enter {l?.PointerEnterDelegate != null}, " +
                         $"exit {l?.PointerExitDelegate != null}, screen {WinInput.Middle(h)}");
            }
        Log?.LogInfo(b.ToString());
    }

    static void StarmapPoint(int id, bool real)
    {
        var h = StarmapHex(id);
        if (h == null)
        {
            Log?.LogWarning($"live check: starmap {id}: no hexagon");
            return;
        }
        if (real)
        {
            var p = WinInput.Middle(h);
            Log?.LogInfo($"live check: starmap {id}: pointer on {h.name}: " + (p == null ? "no screen point" : WinInput.Move(p.Value)));
            return;
        }
        var l = h.GetComponent<EventTriggerListener>();
        if (l?.PointerEnterDelegate == null)
        {
            Log?.LogWarning($"live check: starmap {id}: {h.name} has no pointer enter listener");
            return;
        }
        l.PointerEnterDelegate.Invoke(h.gameObject);
        Log?.LogInfo($"live check: starmap {id}: {h.name}'s pointer enter invoked");
    }

    static void StarmapTip(int id)
    {
        var t = SpaceMap.LastTip;
        if (t == null)
        {
            Log?.LogWarning($"live check: starmap {id}: no tooltip yet");
            return;
        }
        string Txt(TMPro.TMP_Text x) => x == null ? "-" : (x.text ?? "").Replace("\n", " | ");
        var lv = t._levelLimit;
        var rt = t.MyTransform;
        string place = "?";
        if (rt != null)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), c = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            bool inside = a.x >= -1 && a.y >= -1 && c.x <= Screen.width + 1 && c.y <= Screen.height + 1;
            place = $"screen ({a.x:0},{a.y:0})-({c.x:0},{c.y:0}) of {Screen.width}x{Screen.height}, all on the screen {inside}, size {rt.rect.width:0}x{rt.rect.height:0}";
        }
        Log?.LogInfo($"live check: starmap {id}: tooltip of map {SpaceMap.LastTipMap}, shown {StarmapTipShown()}, picture {t._mapImg?.sprite?.name ?? "-"}, " +
                     $"name \"{Txt(t._mapName)}\", level row {(lv != null && lv.gameObject.activeSelf ? "\"" + Txt(lv) + "\"" : "hidden")}, Hero.Level {Hero.Level}, " +
                     $"{place}\n  NPC text: \"{Txt(t._npcText)}\"");
    }
}
