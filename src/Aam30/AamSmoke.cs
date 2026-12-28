// The PALA IADS Expansion's motor smoke (SmokeWake and SmokeProfile, 0.9.7) for the AAM-30.
// It replaces the smoke adapted from Resolute. Nothing of the stock game is changed or copied to disk.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace KR74.Aam30
{
    // Two layers, both drawn with the stock RAM-45's own smoke: short-lived round puffs that leave the
    // nozzle fast and brake in the air, and a wide soft ribbon that stays behind and fades slowly.
    // The wake hangs on the game's floating origin and outlives its missile.
    [DefaultExecutionOrder(100)]
    internal sealed class AamSmoke : MonoBehaviour
    {
        // Seconds and metres. PALA uses scale .6 and 6 s for its small rounds, 1 and 18 s for the Ward-ER.
        const float Scale = .7f, Life = 12f;
        const float Drag = 3.4f, Step = 2.3f*Scale, Fill = 60f, Segment = 60f, Settled = 2.8f;
        const float Trace = .035f, FadeOut = .9f, TraceSeconds = 6f, PuffRise = .35f, TrailRise = .5f;
        // Speed of the exhaust gas, from the motor itself.
        const float Gas = 9.81f*AamDynamics.GameIsp;

        static ParticleSystemRenderer puffSource, trailSource;
        // smoke_midground has a normal map. Without the tangents its light and shade come out wrong.
        static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream> {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.Tangent
        };

        struct Mark
        {
            internal Vector3 origin, offset, scatter;
            internal float born, life, size, gain, spin;
            internal uint seed;
        }

        Layer puffs, trail;
        Transform source, space;
        Vector3 previous, previousAft;
        uint noise;
        float previousTime, changed, puffsBefore, trailBefore, untilPuff, untilTrail, patchLeft, patchStrength, wide = 1f;
        bool lit = true;

        // True once this wake takes no more smoke. What is in the air still fades.
        internal bool Done { get; private set; }

        internal static AamSmoke Create(Transform owner)
        {
            LoadStock();
            if (!Datum.origin) throw new InvalidOperationException("Game origin unavailable");
            var item = new GameObject("AAM30 smoke wake") { layer = owner.gameObject.layer };
            try
            {
                item.transform.SetParent(Datum.origin, false);
                item.transform.position = owner.TransformPoint(0, 0, AamExhaust.Mouth);
                var wake = item.AddComponent<AamSmoke>();
                wake.source = owner;
                wake.space = item.transform;
                wake.noise = unchecked((uint)owner.GetInstanceID() ^ 0x6559ab27u);
                wake.puffs = new Layer(wake.space, false, 6144);
                wake.trail = new Layer(wake.space, true, 1536);
                wake.previousAft = wake.space.InverseTransformDirection(-owner.forward);
                wake.previousTime = wake.changed = Time.time;
                return wake;
            }
            catch { Destroy(item); throw; }
        }

        // Motor on or off. Off lets the smoke thin out to a faint trace instead of cutting it.
        internal void Burn(bool on)
        {
            if (lit == on) return;
            float now = Time.time;
            puffsBefore = Strength(now, false);
            trailBefore = Strength(now, true);
            changed = now;
            lit = on;
        }

        internal void End()
        {
            Done = true;
            source = null;
        }

        // The first wake of a frame works all of them out. A salvo of 24 has 20,000 puffs in the air, too much
        // for one core. Only the arithmetic is shared, everything of Unity's stays on the main thread.
        static readonly List<AamSmoke> wakes = new List<AamSmoke>();
        static readonly List<Layer> work = new List<Layer>();
        static readonly ParticleSystem.Particle[][] desks = new ParticleSystem.Particle[Math.Max(1, Math.Min(8, Environment.ProcessorCount - 2))][];
        static readonly Action<int> run = i => work[first + i].Fill(ref desks[i], moment);
        static int stepped = -1, first;
        static float moment;

        void OnEnable() => wakes.Add(this);
        void OnDisable() => wakes.Remove(this);

        // The first call of Parallel takes a while. Better while the game loads than in the first salvo.
        internal static void Warm() => Parallel.For(0, desks.Length, i => { });

        void LateUpdate()
        {
            if (stepped == Time.frameCount) return;
            stepped = Time.frameCount;
            float now = Time.time;
            int points = 0;
            work.Clear();
            foreach (var w in wakes)
            {
                if (w.trail == null) continue;
                if (!w.Done) w.Feed(now);
                if (w.puffs.Count > 0) work.Add(w.puffs);
                points += w.puffs.Count;
            }
            foreach (var w in wakes) if (w.trail != null && w.trail.Count > 0) work.Add(w.trail);
            moment = now;
            int many = points < 1500 ? 1 : desks.Length;
            for (first = 0; first < work.Count; first += many)
            {
                int n = Math.Min(many, work.Count - first);
                if (n == 1) run(0); else Parallel.For(0, n, run);
                for (int i = 0; i < n; i++) work[first + i].Show(desks[i]);
            }
            // Backwards: Destroy takes the wake out of the list at once
            for (int i = wakes.Count; i-- > 0;)
            {
                var w = wakes[i];
                if (w.Done && w.trail != null && w.puffs.Count == 0 && w.trail.Count == 0) Destroy(w.gameObject);
            }
        }

        void Feed(float now)
        {
            if (!source || !source.gameObject.activeInHierarchy) { End(); return; }
            float delta = now - previousTime;
            if (delta <= 0f) return;
            var point = space.InverseTransformPoint(source.TransformPoint(0, 0, AamExhaust.Mouth));
            var aft = space.InverseTransformDirection(-source.forward);
            float distance = (point - previous).magnitude;
            // A hole in time or a jump in space ends this wake. The exhaust starts a new one if the motor still burns.
            if (delta > .35f || distance > 60f + 4000f*delta || (!lit && now - changed >= FadeOut + TraceSeconds)) { End(); return; }
            // The gas is thrown back against the flight: the faster the missile, the less of it stays in the air.
            float speed = distance/delta, push = Mathf.Max(40f, .1f*(Gas - speed));
            // The puffs overlap many times over. From 500 m/s on they may lie further apart, a quarter more.
            wide = 1f + .25f*Mathf.Clamp01((speed - 500f)/500f);
            if (lit || previousTime - changed < FadeOut)
                Lay(false, distance + Fill*delta, delta, point, aft, push, ref untilPuff);
            Lay(true, distance, delta, point, aft, push, ref untilTrail);
            previous = point;
            previousAft = aft;
            previousTime = now;
        }

        // Points along the way actually flown, each with its own birth inside the frame.
        void Lay(bool ribbon, float span, float delta, Vector3 point, Vector3 aft, float push, ref float next)
        {
            if (span <= 0f) return;
            while (next <= span)
            {
                float fraction = next/span, born = previousTime + fraction*delta;
                float strength = Strength(born, ribbon);
                Vector3 rear = Vector3.LerpUnclamped(previousAft, aft, fraction).normalized;
                var mark = new Mark {
                    born = born, origin = Vector3.LerpUnclamped(previous, point, fraction),
                    offset = rear*(push/Drag), seed = noise | 1u
                };
                if (ribbon)
                {
                    mark.life = Life;
                    // The stock smoke picture repeats once per segment. Uneven lengths and nearly even widths
                    // keep that from showing as ribs when the trail is seen from behind.
                    mark.gain = strength*(.72f + .16f*Next());
                    mark.size = .8f + .1f*Next();
                    trail.Add(mark);
                    next += Segment*(.55f + .9f*Next());
                    continue;
                }
                // Denser and thinner stretches, so that the trail does not look like a pipe.
                if (patchLeft <= 0f)
                {
                    patchStrength = Next() < .24f ? .45f : 1f;
                    patchLeft = (18f + 78f*Next())*Scale;
                }
                var side = Vector3.Cross(rear, Mathf.Abs(rear.y) < .9f ? Vector3.up : Vector3.right).normalized;
                float angle = Next()*Mathf.PI*2f;
                mark.scatter = (side*Mathf.Cos(angle) + Vector3.Cross(side, rear)*Mathf.Sin(angle))*(.16f*Mathf.Sqrt(Next()));
                mark.life = (2.2f + 3.6f*Next())*Mathf.Clamp(Life/18f, .4f, 1.2f);
                mark.gain = strength*patchStrength*.85f*(.4f + .6f*Next());
                mark.size = Scale*(.65f + .7f*Next());
                mark.spin = 360f*Next();
                if (mark.gain > 0f) puffs.Add(mark);
                float step = Step*wide*(.85f + .3f*Next());
                patchLeft -= step;
                next += step;
            }
            next -= span;
        }

        // Own random numbers, the game's simulation never notices.
        float Next()
        {
            noise = unchecked(1664525u*noise + 1013904223u);
            return (noise >> 8)*(1f/16777216f);
        }

        float Strength(float t, bool ribbon)
        {
            float past = t - changed, before = ribbon ? trailBefore : puffsBefore;
            if (lit) return Mathf.Lerp(before, 1f, Mathf.SmoothStep(0, 1, past/(ribbon ? TrailRise : PuffRise)));
            return Mathf.Lerp(before, ribbon ? Mathf.Min(before, Trace) : 0f, Mathf.SmoothStep(0, 1, past/FadeOut));
        }

        static float Between(float from, float to, float t) => Mathf.Lerp(from, to, t);

        static float PuffSize(float t) =>
            t < .03f ? Between(.6f, 2f, t/.03f) :
            t < .12f ? Between(2f, 3.6f, (t - .03f)/.09f) :
            t < .35f ? Between(3.6f, 5.4f, (t - .12f)/.23f) :
            t < 1.2f ? Between(5.4f, 7.6f, (t - .35f)/.85f) :
            t < 3f ? Between(7.6f, 10f, (t - 1.2f)/1.8f) : Between(10f, 12.5f, (t - 3f)/3.5f);

        static float PuffAlpha(float f) =>
            f < .025f ? Mathf.Clamp01(f/.004f) :
            f < .5f ? Between(1f, .62f, (f - .025f)/.475f) : .62f*(1f - Mathf.SmoothStep(0, 1, (f - .5f)*2f));

        // The curves of the puffs as tables. A salvo has more than ten thousand of them in the air.
        const int Fine = 512;
        const float LongestPuff = 5.8f*1.2f;
        static readonly float[] sizes = Table(f => PuffSize(f*LongestPuff));
        static readonly float[] alphas = Table(PuffAlpha);
        static readonly float[] moving = Table(f => f >= 1f ? 0f : Mathf.Exp(-Drag*Settled*f));

        static float[] Table(Func<float, float> curve)
        {
            var table = new float[Fine + 2];
            for (int i = 0; i < table.Length; i++) table[i] = curve(Mathf.Min(1f, (float)i/Fine));
            return table;
        }

        // For f from 0 to 1.
        static float Look(float[] table, float f)
        {
            f *= Fine;
            int i = (int)f;
            return table[i] + (table[i + 1] - table[i])*(f - i);
        }

        static float TrailWidth(float t) => 24f*Scale*(
            t < .1f ? Between(.04f, .16f, t/.1f) :
            t < .4f ? Between(.16f, .25f, (t - .1f)/.3f) :
            t < 1.5f ? Between(.25f, .42f, (t - .4f)/1.1f) :
            t < 6f ? Between(.42f, .75f, (t - 1.5f)/4.5f) : Between(.75f, 1f, (t - 6f)/(Life - 6f)));

        static float TrailAlpha(float age)
        {
            float f = age/Life;
            return Mathf.Clamp01(age/.15f)*(1f - .3f*Mathf.Clamp01(f/.12f))*Mathf.Pow(1f - Mathf.SmoothStep(0, 1, (f - .12f)/.88f), 1.2f);
        }

        static void LoadStock()
        {
            if (puffSource && trailSource) return;
            foreach (var missile in Encyclopedia.i.missiles)
            {
                if (!missile || missile.jsonKey != "SAM_Radar1" || !missile.unitPrefab) continue;
                var root = missile.unitPrefab.transform;
                puffSource = root.Find("smokeParticles/smokeParticlesStart")?.GetComponent<ParticleSystemRenderer>();
                trailSource = root.Find("smokeParticles/smokeTrail")?.GetComponent<ParticleSystemRenderer>();
                break;
            }
            if (puffSource && puffSource.sharedMaterial && trailSource && trailSource.trailMaterial) return;
            puffSource = trailSource = null;
            throw new InvalidOperationException("Stock RAM-45 smoke unavailable");
        }

        static Color Tint(ParticleSystemRenderer renderer)
        {
            var start = renderer.GetComponent<ParticleSystem>().main.startColor;
            var c = start.mode == ParticleSystemGradientMode.Color ? start.color :
                start.mode == ParticleSystemGradientMode.TwoColors ? Color.Lerp(start.colorMin, start.colorMax, .5f) : Color.white;
            return c.maxColorComponent > .05f ? c : Color.white;
        }

        // One particle system that only draws. Age, size and place of every point are worked out here.
        sealed class Layer
        {
            readonly ParticleSystem system;
            readonly bool ribbon;
            readonly Color32 tint;
            readonly int capacity;
            Mark[] marks = new Mark[256];
            internal int Count { get; private set; }

            internal Layer(Transform parent, bool ribbon, int capacity)
            {
                this.ribbon = ribbon;
                this.capacity = capacity;
                var stock = ribbon ? trailSource : puffSource;
                tint = Tint(stock);
                var item = new GameObject(ribbon ? "Smoke ribbon" : "Smoke puffs") { layer = parent.gameObject.layer };
                item.transform.SetParent(parent, false);
                system = item.AddComponent<ParticleSystem>();
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.playOnAwake = false;
                main.startSpeed = 0f;
                main.maxParticles = capacity;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Local;
                var emission = system.emission; emission.enabled = false;
                var shape = system.shape; shape.enabled = false;
                var renderer = item.GetComponent<ParticleSystemRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = stock.sharedMaterial;
                renderer.normalDirection = stock.normalDirection;
                if (ribbon)
                {
                    var from = stock.GetComponent<ParticleSystem>().trails;
                    var trails = system.trails;
                    trails.enabled = true;
                    trails.mode = ParticleSystemTrailMode.Ribbon;
                    trails.ribbonCount = 1;
                    trails.splitSubEmitterRibbons = false;
                    trails.attachRibbonsToTransform = false;
                    trails.textureMode = ParticleSystemTrailTextureMode.RepeatPerSegment;
                    trails.textureScale = from.textureScale;
                    trails.generateLightingData = from.generateLightingData;
                    trails.inheritParticleColor = true;
                    trails.sizeAffectsWidth = true;
                    trails.widthOverTrail = 1f;
                    trails.colorOverLifetime = Color.white;
                    trails.colorOverTrail = Color.white;
                    renderer.renderMode = ParticleSystemRenderMode.None;
                    renderer.trailMaterial = stock.trailMaterial;
                }
                else
                {
                    // Fresh puffs stretch along their own speed and turn round as they brake.
                    renderer.renderMode = stock.renderMode;
                    renderer.alignment = stock.alignment;
                    renderer.sortMode = stock.sortMode;
                    renderer.lengthScale = stock.lengthScale;
                    renderer.velocityScale = stock.velocityScale;
                    renderer.cameraVelocityScale = stock.cameraVelocityScale;
                    renderer.freeformStretching = stock.freeformStretching;
                    renderer.rotateWithStretchDirection = stock.rotateWithStretchDirection;
                    renderer.pivot = stock.pivot;
                    renderer.minParticleSize = 0f;
                    renderer.maxParticleSize = 2.5f;
                    renderer.allowRoll = true;
                    renderer.SetActiveVertexStreams(Streams);
                }
                // Paused, or Unity would move the points a second time.
                system.Play(false);
                system.Pause(false);
            }

            internal void Add(Mark mark)
            {
                if (Count >= capacity) return;
                if (Count == marks.Length) Array.Resize(ref marks, Math.Min(capacity, marks.Length*2));
                marks[Count++] = mark;
            }

            internal void Show(ParticleSystem.Particle[] buffer) => system.SetParticles(buffer, Count);

            // Where every point is now. Runs on any thread.
            internal void Fill(ref ParticleSystem.Particle[] buffer, float now)
            {
                int room = buffer == null ? 512 : buffer.Length;
                while (room < Count) room *= 2;
                if (buffer == null || room > buffer.Length) buffer = new ParticleSystem.Particle[room];
                int live = 0;
                for (int i = 0; i < Count; i++)
                {
                    ref var m = ref marks[i];
                    float age = Mathf.Max(0f, now - m.born);
                    if (age >= m.life) continue;
                    float size = m.size*(ribbon ? TrailWidth(age) : Look(sizes, age/LongestPuff));
                    float left = age >= Settled ? 0f : Look(moving, age/Settled);
                    var color = tint;
                    color.a = (byte)Mathf.Round(Mathf.Clamp01(m.gain*(ribbon ? TrailAlpha(age) : Look(alphas, age/m.life)))*255f);
                    ref var p = ref buffer[live];
                    float gone = 1f - left, rest = Drag*left;
                    // Fresh puffs are still smaller than the gap between them. Drawn longer, they join into one jet.
                    if (!ribbon && age < .1f) rest *= 1f + 1.6f*(1f - age*10f);
                    p.position = new Vector3(
                        m.origin.x + m.offset.x*gone + m.scatter.x*size,
                        m.origin.y + m.offset.y*gone + m.scatter.y*size,
                        m.origin.z + m.offset.z*gone + m.scatter.z*size);
                    p.velocity = new Vector3(m.offset.x*rest, m.offset.y*rest, m.offset.z*rest);
                    p.startLifetime = m.life;
                    p.remainingLifetime = m.life - age;
                    p.startSize = size;
                    p.rotation = m.spin;
                    p.startColor = color;
                    p.randomSeed = m.seed;
                    // Order of birth stays, a ribbon would fold back on itself otherwise.
                    if (live != i) marks[live] = m;
                    live++;
                }
                Count = live;
            }
        }
    }
}
