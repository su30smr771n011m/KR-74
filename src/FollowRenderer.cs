using UnityEngine;

namespace KR74 {

/// Draws a few more objects whenever the renderer next to it is drawn.
/// On tip_bay_R and tip_bay_L: the game switches one renderer per loaded store (Hardpoint.pylonOptions),
/// the bay doors are objects of their own and follow here. "also" holds empty stand-ins for further stores in the same bay.
public class FollowRenderer : MonoBehaviour
{
    public Renderer[] follow;
    public Renderer[] also;
    Renderer lead;
    bool mine;

    void Awake() { lead = GetComponent<Renderer>(); }

    void LateUpdate()
    {
        if (lead == null || follow == null) return;
        if (also != null && also.Length > 0)
        {
            bool any = false;
            foreach (var r in also) if (r != null && r.enabled) any = true;
            if (any) { if (!lead.enabled) { lead.enabled = true; mine = true; } }
            else if (mine) { lead.enabled = false; mine = false; }
        }
        for (int i = 0; i < follow.Length; i++)
            if (follow[i] != null && follow[i].enabled != lead.enabled) follow[i].enabled = lead.enabled;
    }
}
}
