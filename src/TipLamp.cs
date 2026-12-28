using UnityEngine;

namespace KR74 {

/// The wing tip light moves with whatever is on the wing tip.
/// The game's own light stays as it is: NavLights switches the glass of navlight_R and navlight_L between dark and lit and its glow off and on.
/// While the jamming pod or the tip bay is drawn, that glass takes the shape made for the unit and the glow sits in front of it. With an empty tip both go back to the wing.
public class TipLamp : MonoBehaviour
{
    public Renderer[] units;        // jamming pod, tip bay: the game draws the one that is loaded
    public MeshFilter[] shapes;     // the glass for each of them, on objects that are never drawn
    public Vector3[] spots;         // where the glow sits then, in this object's own frame
    public Transform glow;
    MeshFilter glass;
    Mesh own;
    Vector3 home;
    int now = -1;

    void Start()
    {
        glass = GetComponent<MeshFilter>(); own = glass.sharedMesh;
        if (glow != null) home = glow.localPosition;
    }

    void LateUpdate()
    {
        int k = -1;
        for (int i = 0; i < units.Length; i++) if (units[i] != null && units[i].enabled) k = i;
        if (k == now) return;
        now = k;
        glass.sharedMesh = k < 0 ? own : shapes[k].sharedMesh;
        if (glow != null) glow.localPosition = k < 0 ? home : spots[k];
    }
}
}
