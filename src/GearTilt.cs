using HarmonyLib;
using UnityEngine;

namespace KR74 {

/// The two wheels of a main leg sit one behind the other on a beam. In the air the beam hangs with its front end up, so the rear wheel touches the runway first. Then the beam rolls flat while the leg comes down.
/// On the ground both wheels stay on the ground, also while the nose is still up.
/// Only the look: the game carries the jet on one ray per leg, and that ray is not touched. So she lands, brakes and rolls as before.
/// The beam turns about its own pin. Turning about x by a positive angle puts the front end down.
public class GearTilt : MonoBehaviour
{
    public Transform beam, front, rear, hinge, cast;
    public float radius = .44f;   // of the tyres
    public float reach;           // from the pin to each wheel, measured below
    public float hang = 20;       // degrees the front end is up in the air
    public float fold = 97.82f;   // the beam turns by this much while the leg folds
    public float squash = .024f;  // so much the tyres sink in when standing, as before

    const float Look = 1.6f;      // how far below the pin the ground is searched
    float line, angle, speed, folded;
    Vector3 hinge0;
    LandingGear gear;

    void Start()
    {
        var d = beam.InverseTransformPoint(front.position) - beam.InverseTransformPoint(rear.position);
        reach = d.magnitude / 2;
        line = Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg;   // how far the line through both wheels points up in the frame of the beam
        angle = -hang;
        gear = GetComponent<LandingGear>();
        hinge0 = (Vector3)AccessTools.Field(typeof(LandingGear), "hingeBaseAngles").GetValue(gear);
    }

    void LateUpdate()
    {
        if (beam == null || gear == null) return;   // a leg that was torn off keeps the angle it had
        // folding: the tilt is gone after the first bit of the way, from then on the beam moves as the game moves it
        folded = Mathf.Clamp01(Quaternion.Angle(hinge.localRotation, Quaternion.Euler(hinge0)) / fold);
        float free = Mathf.SmoothStep(1, 0, folded / .15f), dt = Mathf.Min(Time.deltaTime, .05f);
        // the beam hangs on a soft spring with a damper
        float want = -hang;
        speed += ((want - angle) * 40 - speed * 11) * dt;
        angle += speed * dt;
        if (folded < .01f && Ground(out var level, out var room))
        {
            // the lower wheel must not go into the ground: the beam may differ from the slope of the ground only by what the height of the pin leaves
            float most = room >= reach ? 90 : Mathf.Asin(room / reach) * Mathf.Rad2Deg, was = angle;
            angle = Mathf.Clamp(angle, level - most, level + most);
            if (angle != was) speed = 0;
        }
        angle = Mathf.Clamp(angle, -35, 35);
        beam.localRotation = Quaternion.Euler(fold * folded + angle * free, 0, 0);
    }

    // level: the angle of the beam at which both wheels stand on the ground. room: how far the pin is above the height it has then
    bool Ground(out float level, out float room)
    {
        level = 0; room = 0;
        var up = cast.up;
        if (!Physics.Linecast(cast.position, beam.position - up * Look, out var hit, PhysicsLayers.OnlySolid)) return false;
        var n = beam.parent.InverseTransformDirection(hit.normal);
        if (n.y < .5f) return false;
        level = line + Mathf.Atan2(n.z, n.y) * Mathf.Rad2Deg;
        room = Mathf.Max(0, Vector3.Dot(beam.position - hit.point, hit.normal) - radius + squash);
        return true;
    }

    public float Angle => angle;
}
}
