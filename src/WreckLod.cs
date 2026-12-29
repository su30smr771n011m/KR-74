using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KR74 {

/// The game has one LODGroup for the whole jet, and it sits on the cockpit. When the cockpit breaks off and lies far away,
/// the hull next to the camera is drawn as the far away model: grey collision shapes without paint. The KR-67 has the same.
/// At the first part that breaks off, every part gets a LODGroup of its own that switches at the same distance as before.
public class WreckLod : MonoBehaviour
{
    readonly List<UnitPart> heard = new List<UnitPart>();
    bool broken;

    // Awake, not Start: in full physics the parts stop being children of the jet right after it appears
    void Awake()
    {
        var unit = GetComponentInParent<Unit>(true);
        var part = GetComponentInParent<UnitPart>(true);
        if (unit == null && part != null) unit = part.parentUnit;
        if (unit == null) { enabled = false; return; }
        foreach (var p in unit.GetComponentsInChildren<UnitPart>(true).Concat(unit.partLookup ?? new List<UnitPart>()).Where(p => p != null).Distinct())
        { p.OnDetach += Heard; heard.Add(p); }
    }
    void Heard(UnitPart p) { broken = true; }
    void OnDestroy() { foreach (var p in heard) if (!ReferenceEquals(p, null)) p.OnDetach -= Heard; heard.Clear(); }

    void LateUpdate()
    {
        if (!broken) return;
        enabled = false;
        var whole = GetComponent<LODGroup>();
        if (whole != null) Split(whole);
    }

    public static int Split(LODGroup whole)
    {
        var levels = whole.GetLODs();
        float reach = World(whole);
        if (reach <= 0) return 0;
        var parts = new Dictionary<UnitPart, List<Renderer>[]>();
        var rest = levels.Select(l => new List<Renderer>()).ToArray();
        for (int i = 0; i < levels.Length; i++)
            foreach (var r in levels[i].renderers)
            {
                if (r == null) continue;
                var part = r.GetComponentInParent<UnitPart>(true);
                // a part whose object has a LODGroup already, other than the cockpit, keeps it
                if (part == null || part.gameObject == whole.gameObject || part.GetComponent<LODGroup>() != null) { rest[i].Add(r); continue; }
                if (!parts.TryGetValue(part, out var own)) parts[part] = own = levels.Select(l => new List<Renderer>()).ToArray();
                own[i].Add(r);
            }
        // first out of the old group, then into the new ones: a renderer may only be in one
        Fill(whole, levels, rest, reach);
        foreach (var p in parts)
        {
            var g = p.Key.gameObject.AddComponent<LODGroup>();
            g.fadeMode = whole.fadeMode;
            g.animateCrossFading = whole.animateCrossFading;
            Fill(g, levels, p.Value, reach);
        }
        return parts.Count;
    }

    static float World(LODGroup g) { var s = g.transform.lossyScale; return g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); }

    static void Fill(LODGroup g, LOD[] was, List<Renderer>[] mine, float reach)
    {
        var l = new LOD[was.Length];
        for (int i = 0; i < l.Length; i++) l[i] = new LOD(was[i].screenRelativeTransitionHeight, mine[i].ToArray()) { fadeTransitionWidth = was[i].fadeTransitionWidth };
        g.SetLODs(l);
        g.RecalculateBounds();
        // a smaller part fills less of the screen, so its limits shrink with it: the distance stays the same
        float f = World(g) / reach;
        if (f <= 0) return;
        for (int i = 0; i < l.Length; i++) l[i].screenRelativeTransitionHeight *= f;
        g.SetLODs(l);
    }
}
}
