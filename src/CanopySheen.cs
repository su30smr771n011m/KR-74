using UnityEngine;

namespace KR74 {

/// Lets the purple, green and yellow rings on the canopy glass move with the viewer.
/// On the object canopy_sheen, a copy of the outer glass with 464 triangles. The colour strip
/// KR74_canopy_sheen.png runs from the edge of the glass (0) to the point that faces the viewer (1).
/// The second texture channel of the mesh holds a small fixed unevenness for every point, so the rings are not perfect.
/// Under and inside a closed cloud layer the rings get weaker. The game's reflections always show the clear blue sky, so in
/// grey cloud the glass kept a blue shine and at night it glowed. In any other weather nothing is touched.
public class CanopySheen : MonoBehaviour
{
    public float range = 250f;       // metres, further away the rings stand still
    public float closedDay = .5f, closedNight = 0f;    // what is left of the rings under a closed layer. 1 = no change, 0 = the plain glass of the game
    public float sight = 600f;       // metres after which a third is left when looking through closed cloud

    Mesh mesh;
    Vector3[] points, normals;
    Vector2[] uv;
    float[] uneven;
    Renderer glass;
    Vector3 last;
    MaterialPropertyBlock block;
    float smooth, metal, shown = 1f, weather = 1f, thick, nextLook;
    Color tint;
    bool hidden;

    static readonly int Smoothness = Shader.PropertyToID("_Smoothness"), Metallic = Shader.PropertyToID("_Metallic"), BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly System.Reflection.FieldInfo Daylight = HarmonyLib.AccessTools.Field(typeof(LevelInfo), "ambientIntensity");

    void Awake()
    {
        glass = GetComponent<Renderer>();
        var filter = GetComponent<MeshFilter>();
        mesh = Instantiate(filter.sharedMesh);
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        points = mesh.vertices;
        normals = mesh.normals;
        uv = mesh.uv;
        var second = mesh.uv2;
        uneven = new float[points.Length];
        for (int i = 0; i < uneven.Length && i < second.Length; i++) uneven[i] = second[i].x;
        var m = glass.sharedMaterial;
        smooth = m.GetFloat(Smoothness);
        metal = m.GetFloat(Metallic);
        tint = m.GetColor(BaseColor);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = transform.InverseTransformPoint(cam.transform.position);
        Fade(eye.magnitude);
        if (hidden || !glass.isVisible) return;
        if (eye.sqrMagnitude > range * range || (eye - last).sqrMagnitude < 1e-6f) return;
        last = eye;
        for (int i = 0; i < points.Length; i++)
            uv[i].x = Mathf.Clamp01(Vector3.Dot(normals[i], (eye - points[i]).normalized) + uneven[i]);
        mesh.uv = uv;
    }

    void Fade(float distance)
    {
        if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + .5f; Weather(); }
        float k = thick > 0f ? weather * Mathf.Exp(-distance * thick / sight) : weather;
        if (Mathf.Abs(k - shown) < .01f && (k < 1f || shown == 1f)) return;
        shown = k;
        // glass mirrors the sky a little even without any colour of its own, so the last bit can only be switched off
        if (hidden != k < .03f) glass.forceRenderingOff = hidden = k < .03f;
        if (k >= 1f) { glass.SetPropertyBlock(null); return; }
        if (block == null) block = new MaterialPropertyBlock();
        var c = tint * k;
        c.a = tint.a;
        block.SetFloat(Smoothness, smooth * k);
        block.SetFloat(Metallic, metal * k);
        block.SetColor(BaseColor, c);
        glass.SetPropertyBlock(block);
    }

    // closed: 0 up to broken cloud (.75 in the game's weather), 1 from overcast (.9) on. It counts below and inside the layer, not above it.
    void Weather()
    {
        weather = 1f;
        thick = 0f;
        var sky = NetworkSceneSingleton<LevelInfo>.i;
        if (!sky) return;
        float closed = Mathf.InverseLerp(.75f, .9f, sky.conditions);
        if (closed <= 0f) return;
        float deep = Mathf.Max(500f, sky.GetVolumetricCloudWeather().thickness), floor = sky.cloudHeight - 250f;
        float up = transform.position.ToGlobalPosition().y;
        float under = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sky.cloudHeight, sky.cloudHeight + deep, up));
        float night = Mathf.InverseLerp(.35f, .25f, (float)Daylight.GetValue(sky));
        weather = 1f - closed * under * (1f - Mathf.Lerp(closedDay, closedNight, night));
        if (sky.useVolumetricClouds) thick = closed * Mathf.Clamp01((up - floor) / (.15f * deep)) * Mathf.Clamp01((floor + deep - up) / (.1f * deep));
    }

    void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
}
