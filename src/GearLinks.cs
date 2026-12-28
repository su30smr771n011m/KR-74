using UnityEngine;

namespace KR74 {

/// Joins the links of a landing gear leg.
/// The game slides one object, the wheel part, along the leg and turns it when steering. Here the parts between it and the leg follow, so that every pin stays in its hole.
/// Nose leg: the wheels sit on an arm that turns on the foot of the piston. The link from the steering collar holds the front end of that arm. So for each height of the wheels there is one angle of the arm and one place of the piston.
/// Main leg: two links with a knee between them.
/// All points are in the frame of the leg, as modelled: y along the leg, z along the plane the links move in.
public class GearLinks : MonoBehaviour
{
    public Transform unsprung;      // moved by the game
    public float rest;              // its height as modelled
    public Transform collar;        // nose: turns with the wheels
    public Transform link;          // hangs on the leg at H
    public Transform piston;        // nose: slides
    public Transform lower;         // nose: the arm, turns at P on the piston. main: the lower link, turns at P on the wheel part
    public Transform wheel;         // nose: sits on the arm at A
    public Vector3 H, E, P, F, A;   // E: lower end of the link, the knee. F: fork of the arm

    Vector2 h, e, p, f, a;
    Vector3 pistonHome, wheelHome;
    Transform chocks;
    Vector3 chocksHome;
    float done = float.NaN, turned = float.NaN;

    static Vector2 Flat(Vector3 v) { return new Vector2(v.z, v.y); }
    // turn about x by so many degrees, the way Unity does
    static Vector2 Turn(Vector2 v, float d) { float c = Mathf.Cos(d * Mathf.Deg2Rad), s = Mathf.Sin(d * Mathf.Deg2Rad); return new Vector2(v.x * c + v.y * s, v.y * c - v.x * s); }
    static float From(Vector2 a, Vector2 b) { return -Vector2.SignedAngle(a, b); }

    void Awake()
    {
        h = Flat(H); e = Flat(E); p = Flat(P); f = Flat(F); a = Flat(A);
        if (piston != null) pistonHome = piston.localPosition;
        if (wheel != null) wheelHome = wheel.localPosition;
        if (wheel != null) foreach (Transform t in unsprung) if (t.name.StartsWith("axle") && t.childCount > 0) { chocks = t.GetChild(0); chocksHome = chocks.localPosition; }
    }

    void LateUpdate()
    {
        float up = unsprung.localPosition.y - rest, yaw = unsprung.localEulerAngles.y;
        if (collar != null && yaw != turned) { turned = yaw; collar.localRotation = Quaternion.Euler(0, yaw, 0); }
        if (Mathf.Abs(up - done) < .0002f) return;
        done = up;
        if (piston != null) Arm(up); else Knee(up);
    }

    // where the piston has to stand when the arm has turned by d and the wheel is at its height
    float Slide(float up, float d) { return up - Turn(a - p, d).y + (a - p).y; }

    void Arm(float up)
    {
        float l = (e - h).magnitude, lo = 0, hi = 60;
        for (int i = 0; i < 18; i++)
        {
            float m = (lo + hi) / 2;
            if ((p + new Vector2(0, Slide(up, m)) + Turn(f - p, m) - h).magnitude < l) lo = m; else hi = m;
        }
        float d = (lo + hi) / 2, s = Slide(up, d);
        lower.localRotation = Quaternion.Euler(d, 0, 0);
        piston.localPosition = pistonHome + new Vector3(0, s - up, 0);
        link.localRotation = Quaternion.Euler(From(e - h, p + new Vector2(0, s) + Turn(f - p, d) - h), 0, 0);
        var back = new Vector3(0, 0, Turn(a - p, d).x - (a - p).x);
        wheel.localPosition = wheelHome + back;
        if (chocks != null) chocks.localPosition = chocksHome + chocks.parent.InverseTransformVector(unsprung.TransformVector(back));
    }

    void Knee(float up)
    {
        float r = (e - h).magnitude, s = (e - p).magnitude;
        Vector2 q = p + new Vector2(0, up), w = q - h;
        float d = Mathf.Clamp(w.magnitude, Mathf.Abs(r - s) + .001f, r + s - .0005f), k = (r * r - s * s + d * d) / (2 * d), o = Mathf.Sqrt(Mathf.Max(0, r * r - k * k));
        Vector2 n = w.normalized, side = new Vector2(-n.y, n.x);
        if (Vector2.Dot(side, e - h) < 0) side = -side;
        Vector2 knee = h + n * k + side * o;
        link.localRotation = Quaternion.Euler(From(e - h, knee - h), 0, 0);
        lower.localRotation = Quaternion.Euler(From(e - p, knee - q), 0, 0);
    }
}
}
