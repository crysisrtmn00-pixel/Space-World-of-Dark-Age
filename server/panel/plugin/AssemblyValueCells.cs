// The Assembly tab's "Build time:" and "Crafting limit:" values inside the window (player report 2026-12-20, screenshot 54: "Время на
// строительство:" and "Лимит создания:" had empty cells, "0:05" stood far to the right over the space background and "0/1" below-right outside
// the window). Not a plugin regression: the client's own layout (UIAssembly prefab, dumped with tools/uatree) puts each value as a child of its
// label, anchored at the label's right edge, 38.9 / 35.2 px further right, in a 67 px box with the text RIGHT-aligned. The label grows with
// its text (ContentSizeFitter), so the English "Time to Build:" (71 px) fits, but the Russian "Время на строительство:" (~135 px) pushes the
// value's box past the window's right edge, and the right alignment puts the number at the far end of that box.
// Now each value starts a few pixels after its label, LEFT-aligned (it still follows the label, whatever the language), its box is as wide
// as the room left to the window's edge, and a long value ("12:00:00", "999/999") shrinks to fit instead of running out of the window.
// Applied after the client writes the values (UpdateBuildTime, UpdateBuildLimit, ShowBuild); only changed fields are written.
using System;
using System.Collections.Generic;
using DarkOrbit;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

static class AssemblyValueCells
{
    internal static BepInEx.Logging.ManualLogSource Log;
    const float GAP = 6f;                                   // px between a label and its value
    const float EDGE = 8f;                                  // px kept free before the window's right edge
    static readonly Dictionary<IntPtr, float> own = new();   // a value text -> its own font size
    static int said;

    internal static void Apply(Harmony h)
    {
        int n = 0;
        foreach (var name in new[] { "UpdateBuildTime", "UpdateBuildLimit", "ShowBuild" })
        {
            var m = AccessTools.Method(typeof(AssemblyViewSystem), name);
            if (m == null)
                continue;
            h.Patch(m, postfix: new HarmonyMethod(typeof(AssemblyValueCells), nameof(After)));
            n++;
        }
        if (n == 0)
            throw new MissingMethodException("AssemblyViewSystem.UpdateBuildTime / UpdateBuildLimit / ShowBuild");
    }

    static void After(AssemblyView __0)
    {
        try
        {
            var v = __0?.View;
            if (v == null)
                return;
            Place(v.AssemblyTimeTextMeshProUGUI);
            Place(v.AssemblyLimitTextMeshProUGUI);
        }
        catch (Exception e)
        {
            if (said++ < 3)
                Log?.LogWarning("assembly value cells: " + e.Message);
        }
    }

    // the window part the value must stay in: the Assembly tab's background (_assemblyBG), else the window body
    static RectTransform Room(Transform t)
    {
        RectTransform body = null;
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (p.name == "_assemblyBG")
                return p.GetComponent<RectTransform>();
            if (body == null && p.name == "body")
                body = p.GetComponent<RectTransform>();
        }
        return body;
    }

    static Il2CppStructArray<Vector3> a, b;

    static void Place(TextMeshProUGUI t)
    {
        if (t == null)
            return;
        var rt = t.rectTransform;
        // right after the label (the value is the label's child, anchored at its right edge), left-aligned
        if (Math.Abs(rt.anchoredPosition.x - GAP) > 0.01f)
            rt.anchoredPosition = new Vector2(GAP, rt.anchoredPosition.y);
        var al = (TextAlignmentOptions)(((int)t.alignment & ~0xFF) | 1 /* HorizontalAlignmentOptions.Left */);
        if (t.alignment != al)
            t.alignment = al;
        if (!own.ContainsKey(t.Pointer))
        {
            float size = t.fontSize;
            own[t.Pointer] = size;
            t.enableWordWrapping = false;
            t.fontSizeMax = size;
            t.fontSizeMin = Math.Max(6f, size * 0.6f);
            t.enableAutoSizing = true;
            if (said == 0)
                Log?.LogInfo($"assembly value cells: '{rt.parent?.name}' value placed {GAP} px after its label, left-aligned");
        }
        // as wide as the room left to the window's edge (the label's width follows its text: measured after its layout)
        var room = Room(rt);
        var label = rt.parent != null ? rt.parent.TryCast<RectTransform>() : null;
        if (room == null || label == null)
            return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(label);
        a ??= new Il2CppStructArray<Vector3>(4);
        b ??= new Il2CppStructArray<Vector3>(4);
        room.GetWorldCorners(a);
        rt.GetWorldCorners(b);
        float scale = rt.lossyScale.x;
        if (!(scale > 0))
            return;
        float w = Mathf.Clamp((a[2].x - b[0].x) / scale - EDGE, 30f, 200f);
        if (Math.Abs(rt.sizeDelta.x - w) > 0.5f)
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
    }
}
