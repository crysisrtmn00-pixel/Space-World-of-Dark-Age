// The client's version line in the bottom right corner ("19:47 21 Dec DarkOrbit:1.1.121" on the connection screen; user screenshot
// 2026-12-21: "скрой надпись"). The client writes it from its login coroutine (<OpenWebLogin>d__46.MoveNext, literal "DarkOrbit:1.1.121")
// through a virtual text setter, so no single method to patch: the TextMeshPro / UI.Text objects showing "DarkOrbit:<version>" are found
// and switched off, and so is the time line beside it ("20:27 21 Dec"). Looked for every 2 s in the first 3 minutes and while the label was seen lately, then every 30 s (a cheap scan).
using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace OpenOrbit;

public class VersionLabel : MonoBehaviour
{
    public VersionLabel(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    const string MARK = "DarkOrbit:";
    float next, lastSeen = -999f;
    int hidden;

    void Update()
    {
        float now = Time.unscaledTime;
        if (now < next)
            return;
        next = now + (now < 180f || now - lastSeen < 120f ? 2f : 30f);
        try
        {
            foreach (var t in UnityEngine.Object.FindObjectsOfType<TMP_Text>())
                if (t != null && Hide(t.text))
                    Off(t.gameObject, t.text);
            foreach (var t in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>())
                if (t != null && Hide(t.text))
                    Off(t.gameObject, t.text);
        }
        catch (Exception e)
        {
            if (hidden++ < 3)
                Log?.LogWarning("version label: " + e.Message);
        }
    }

    // the time line next to it ("20:27 21 Dec", user screenshot 2026-12-21 "удали"): its own text object, written by the same screen
    static readonly Regex CLOCK = new(@"^\s*\d{1,2}:\d{2}\s+\d{1,2}\s+\p{L}{3,4}\.?\s*$", RegexOptions.CultureInvariant);

    static bool Hide(string s) => !string.IsNullOrEmpty(s) && s.Length < 64 && (s.Contains(MARK, StringComparison.Ordinal) || CLOCK.IsMatch(s));

    void Off(GameObject g, string text)
    {
        lastSeen = Time.unscaledTime;
        g.SetActive(false);
        if (hidden++ < 5)
            Log?.LogInfo($"version label hidden: '{text}' ({g.name})");
    }
}
