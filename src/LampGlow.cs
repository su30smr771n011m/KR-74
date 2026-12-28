using UnityEngine;
using UnityEngine.Rendering;

namespace KR74 {

/// The glow of the landing light comes from the whole white square, evenly. The square itself, its brightness and the beam stay as they are.
/// In the game the glow is one round picture that fades out from its middle, a hand ahead of the glass: seen from the side only a dot shines.
/// Here the same picture is cut in four and pulled apart: its bright middle lies evenly over the square as the viewer sees it, its soft rim runs all round. Nine patches, one small mesh.
/// It is spread thinner by as much as it got larger, so all in all it is as bright as the game's glow. From far away the rim is much larger than the square, and what is left is the game's own star.
/// The mesh lies on the square and comes a little towards the viewer along the line of sight, or the door would cut it in half. From behind it stays on the glass, where the door hides it.
/// The light stays where the game has it, or the door throws its shadow into the beam.
public class LampGlow : MonoBehaviour
{
    public Transform lamp;          // light and glow, switched on and off by the game
    public Vector3 glass;           // middle of the square, in this object's frame
    public Vector3 right, up;       // from the middle to its edges
    public float reach;             // how far the glow comes towards the viewer
    public float strength = 1;      // 1 = as much light as the game's glow

    // the game's picture "starburst": brightness of its middle, along a line from the middle to the rim, and over the whole picture (for a picture 1 wide)
    const float Middle = .653f, Line = .0664f, Whole = .0383f;
    static readonly int Base = Shader.PropertyToID("_BaseColor");
    static readonly int[] Faces = Patches();

    Transform glow;
    Mesh mesh;
    Material paint;
    float size, least;
    Color tint;
    readonly Vector3[] points = new Vector3[16];

    static int[] Patches()
    {
        var t = new int[54];
        for (int y = 0, k = 0; y < 3; y++) for (int x = 0; x < 3; x++)
        {
            int a = y * 4 + x;
            foreach (int q in new[] { a, a + 4, a + 5, a, a + 5, a + 1 }) t[k++] = q;
        }
        return t;
    }

    void Awake()
    {
        var old = lamp.GetComponent<ParticleSystem>();
        var look = lamp.GetComponent<ParticleSystemRenderer>();
        if (old == null || look == null || look.sharedMaterial == null || !look.sharedMaterial.HasProperty(Base)) return;
        size = old.main.startSize.constant * lamp.localScale.x;
        least = look.minParticleSize;
        paint = new Material(look.sharedMaterial) { name = "KR74_lampglow" };
        if (paint.HasProperty("_Cull")) paint.SetFloat("_Cull", 0);
        tint = paint.GetColor(Base);
        var uv = new Vector2[16]; var white = new Color[16];
        for (int i = 0; i < 16; i++) { uv[i] = new Vector2(i % 4 == 0 ? 0 : i % 4 == 3 ? 1 : .5f, i / 4 == 0 ? 0 : i / 4 == 3 ? 1 : .5f); white[i] = Color.white; }
        mesh = new Mesh { name = "KR74_lampglow" };
        mesh.MarkDynamic();
        mesh.vertices = points; mesh.uv = uv; mesh.colors = white; mesh.triangles = Faces;
        var o = new GameObject(lamp.name + "_glow") { layer = lamp.gameObject.layer };
        glow = o.transform;
        glow.SetParent(lamp, false);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterial = paint;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.sortingLayerID = look.sortingLayerID; r.sortingOrder = look.sortingOrder;
        look.enabled = false;
    }

    void OnDestroy() { if (paint != null) Destroy(paint); if (mesh != null) Destroy(mesh); }

    void LateUpdate()
    {
        if (glow == null || !glow.gameObject.activeInHierarchy) return;
        var c = Camera.main;
        if (c == null) return;
        var on = transform.TransformPoint(glass);
        var way = c.transform.position - on;
        float far = way.magnitude;
        if (far < .01f) return;
        var eye = way / far;
        if (Vector3.Dot(eye, lamp.forward) > .05f) on += eye * Mathf.Min(reach, far * .3f);

        // the square as the viewer sees it
        Vector3 a = transform.TransformVector(right), b = transform.TransformVector(up);
        Vector3 fa = Vector3.ProjectOnPlane(a, eye), fb = Vector3.ProjectOnPlane(b, eye);
        float la = fa.magnitude, lb = fb.magnitude;
        Vector3 u, v;
        if (lb > .02f) { v = fb / lb; u = Vector3.Cross(v, eye); if (Vector3.Dot(u, fa) < 0) u = -u; }
        else if (la > .02f) { u = fa / la; v = Vector3.Cross(eye, u); if (Vector3.Dot(v, fb) < 0) v = -v; }
        else return;

        // rim: as wide as the game's glow, and from afar never smaller on the screen than the game allows
        float wide = Mathf.Max(size, least * 2 * far * Mathf.Tan(c.fieldOfView * .5f * Mathf.Deg2Rad) * Mathf.Max(1, c.aspect));
        float rim = wide * .5f;
        float area = 4 * Vector3.Cross(fa, fb).magnitude;
        float spread = Middle * area + Line * wide * 4 * (la + lb) + Whole * wide * wide;
        var t = tint; t.a = Mathf.Clamp01(tint.a * strength * Whole * wide * wide / spread);
        paint.SetColor(Base, t);

        for (int i = 0; i < 16; i++)
        {
            int x = i % 4, y = i / 4;
            var p = on + a * (x < 2 ? -1 : 1) + b * (y < 2 ? -1 : 1);
            if (x == 0) p -= u * rim; else if (x == 3) p += u * rim;
            if (y == 0) p -= v * rim; else if (y == 3) p += v * rim;
            points[i] = glow.InverseTransformPoint(p);
        }
        mesh.vertices = points;
        mesh.RecalculateBounds();
    }
}
}
