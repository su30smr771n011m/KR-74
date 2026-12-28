using UnityEngine;

namespace KR74 {

/// Moves the one-piece canopy of the KR-74 like on the big Sukhois: it comes down on the hinge at the back
/// and then pushes forward to seat. Opening runs the other way round.
/// On the object canopyHinge. The game's own Canopy component keeps the timing: its list canopyHinges stays empty
/// and openSpeed is 0.6 (closing runs at a third of that).
public class CanopySeat : MonoBehaviour
{
    public Canopy canopy;                                        // on canopyFrame_R
    public Vector3 slide = new Vector3(0f, 0.034f, -0.036f);     // up and back, out of the seat
    public float openAngle = -33f;                               // about local x
    public float seatShare = 0.1f;                               // this part of the way is the slide

    Vector3 rest;
    float shown = -1f;

    /// Body (on the cockpit) and rod (on the canopy) of the actuator, always in line with each other.
    class Strut { public Transform body, rod; public Quaternion bodyRest, rodRest; public Vector3 bodyDir, rodDir; }
    readonly System.Collections.Generic.List<Strut> struts = new System.Collections.Generic.List<Strut>();

    void Awake()
    {
        rest = transform.localPosition;
        var all = transform.root.GetComponentsInChildren<Transform>(true);
        var body = System.Array.Find(all, t => t.name == "strut_body");
        var rod = System.Array.Find(all, t => t.name == "strut_rod");
        if (body && rod) AddStrut(body, rod);
    }

    void AddStrut(Transform body, Transform rod)
    {
        var d = rod.position - body.position;
        struts.Add(new Strut { body = body, rod = rod, bodyRest = body.localRotation, rodRest = rod.localRotation,
            bodyDir = body.parent.InverseTransformDirection(d), rodDir = rod.parent.InverseTransformDirection(-d) });
    }

    void LateUpdate()
    {
        if (canopy == null) return;
        float a = canopy.OpenAmount;
        if (a == shown) return;
        shown = a;
        transform.localPosition = rest + slide * Mathf.Clamp01(a / seatShare);
        transform.localEulerAngles = new Vector3(openAngle * Mathf.Clamp01((a - seatShare) / (1f - seatShare)), 0f, 0f);
        foreach (var s in struts)
        {
            if (!s.body || !s.rod || !s.rod.IsChildOf(transform)) continue;      // the canopy has been thrown off
            var d = s.rod.position - s.body.position;
            s.body.localRotation = Quaternion.FromToRotation(s.bodyDir, s.body.parent.InverseTransformDirection(d)) * s.bodyRest;
            s.rod.localRotation = Quaternion.FromToRotation(s.rodDir, s.rod.parent.InverseTransformDirection(-d)) * s.rodRest;
        }
    }
}
}
