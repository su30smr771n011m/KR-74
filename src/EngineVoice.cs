using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace KR74 {

/// What the KR-74's engines sound like. The game goes on working out its own sources, but the ones for near the jet stay silent
/// and others take their place, following each engine's speed, thrust and burner:
///   howl, drone           two calculated tones per engine that drift against each other. The howl climbs with the engine and runs on after it has
///                         reached full speed. In the burner it climbs on at one speed and sinks into the roar, a thin rest slips on up out of hearing. It never lands
///   roar                  the jet itself, calculated. Two versions: up to 40 % thrust the rougher one, from 70 % on the smooth one
///   body, dry             what comes in over a second at full dry power and goes when the burner lights: a low calculated roll, and the game's dry exhaust recording, lower and once per engine
///   whine, air, exhaust   the game's recordings, lower and kept behind
///   burner                per engine a thump, a deep calculated roar and the game's burner recording, lower. The second engine lights a moment after the first
/// From the seat all of it comes through the cockpit walls. What is heard from far away is the game's own, unchanged.
/// The calculated loops lie in KR74.sound (Engine sound/bank.py), all numbers come from Engine sound/climb.py and, for the burner, away_low.py (which starts from voice2.py, mix B, and full.py, "a lot fuller").
public sealed class EngineVoice : MonoBehaviour
{
    public float gain = 1f;              // everything together, 1 = as loud at each ear as in the mix
    public float loops = 1f;             // my loops against the game's recordings
    public float top = 13.24f;           // how far the howl climbs from idle to full dry power, in semitones
    public float rise = 2.5f;            // semitones a second in the burner, to the end. 2.5 is the number 3, 1.5 number 2 (Engine sound/away_low.py)
    public float last = 8.5f;            // seconds of climbing after which it is gone for good. It stays silent until the burner goes out
    public float climb = 2.9f;           // semitones a second at most on the way up
    public float lead = .5f;             // seconds from the first fuel in the burner to the thump
    public float gap = .42f;             // seconds between the two engines
    public float carry = 1000f;          // metres after which nothing of this is left

    const int Howl = 0, Drone = 2, Whine = 4, Intake = 6, Deep = 8, Record = 10, Thump = 12, Air = 14, Low = 15, High = 16, Rough = 17, Smooth = 18, Body = 19, Dry = 20, Count = 22;
    const float BurnerLayer = 1.2143f;
    /// What the game's sound engine makes of a clip in space, measured (lab scene voice, layercheck.py): one channel arrives at each ear with .7071, two channels that have nothing to do with each other with 1.4142 of their mean.
    /// The mix that was approved counts both with 1. So my loops, one channel each, get that much more, and the game's recordings that much less.
    const float Ears = 1.4142f;

    sealed class Voice
    {
        public AudioSource s, like;      // like: the game's source at the same place. Mute and doppler follow it
        public AudioClip outside, inside;
        public float boost = 1f, offset; // the samples are that much louder than in the mix, a source ends at volume 1
        public bool same;                // both clips are the same sound, so a change of ear goes on at the same spot
    }

    Voice[] v;
    Aircraft jet;
    readonly Turbojet[] engine = new Turbojet[2];
    readonly JetNozzle[] nozzle = new JetNozzle[2];
    readonly object[] burner = new object[2];
    readonly Spool[] lag = new Spool[2];
    readonly float[] was = new float[2], want = new float[2], light = { -99f, -99f }, end = new float[2], tail = new float[2], level = new float[2], g = new float[2], popped = { -99f, -99f };
    readonly bool[] lit = new bool[2], due = new bool[2], gone = new bool[2];
    readonly float[] speed = new float[2], core = new float[2], aim = new float[2], tone = new float[2], pitch = new float[2];     // the howl of each engine, in semitones above idle
    readonly float[] share = { 1f, 1f };                                                                       // how much of the howl has come back after a burner

    float half, full;                                                                                          // how much of the full dry power is there
    static readonly float[] Step = { 0f, .1f, .35f, .6f, .8f, 1f }, Loud = { .8f, .92f, 1.06f, 1.22f, 1.32f, 1.36f };      // loudness of the howl over its height, 1 = full dry power
    static readonly float[] After = { 0f, .5f, 1f, 1.5f, 2f, 3f, 4.5f, 6f, 7.5f, 9f }, Lost = { 0f, 1.8f, 5f, 8.5f, 11f, 13.5f, 16.5f, 20.5f, 28f, 45f };   // seconds of climbing in the burner, dB lost: half heard from the second second on, then thinner and thinner
    bool seat, heard, broken;
    float luck;

    static readonly AccessTools.FieldRef<Aircraft, bool> AtSeat = AccessTools.FieldRefAccess<Aircraft, bool>("usingCockpitSounds");
    static readonly AccessTools.FieldRef<Aircraft, float> IntakeFacing = AccessTools.FieldRefAccess<Aircraft, float>("intakeFacing");
    static readonly AccessTools.FieldRef<Aircraft, JetNozzle[]> Nozzles = AccessTools.FieldRefAccess<Aircraft, JetNozzle[]>("nozzles");
    static readonly AccessTools.FieldRef<Aircraft, AudioSource> AirSource = AccessTools.FieldRefAccess<Aircraft, AudioSource>("turbineAirAudio");
    static readonly AccessTools.FieldRef<Aircraft, AudioSource> LowSource = AccessTools.FieldRefAccess<Aircraft, AudioSource>("exhaustAirMinAudio");
    static readonly AccessTools.FieldRef<Aircraft, AudioSource> HighSource = AccessTools.FieldRefAccess<Aircraft, AudioSource>("exhaustAirMaxAudio");
    static readonly AccessTools.FieldRef<Aircraft, AudioClip> AirInside = AccessTools.FieldRefAccess<Aircraft, AudioClip>("turbineAirInteriorSound");
    static readonly AccessTools.FieldRef<Aircraft, AudioClip> AirOutside = AccessTools.FieldRefAccess<Aircraft, AudioClip>("turbineAirExteriorSound");
    static readonly AccessTools.FieldRef<Turbojet, AudioSource> SpoolSource = AccessTools.FieldRefAccess<Turbojet, AudioSource>("turbineSpoolAudio");
    static readonly AccessTools.FieldRef<Turbojet, AudioSource> IntakeSource = AccessTools.FieldRefAccess<Turbojet, AudioSource>("turbineIntakeAudio");
    static readonly AccessTools.FieldRef<Turbojet, AudioClip> SpoolInside = AccessTools.FieldRefAccess<Turbojet, AudioClip>("interiorSpoolSound");
    static readonly AccessTools.FieldRef<Turbojet, AudioClip> SpoolOutside = AccessTools.FieldRefAccess<Turbojet, AudioClip>("exteriorSpoolSound");
    static readonly AccessTools.FieldRef<Turbojet, float> Rpm = AccessTools.FieldRefAccess<Turbojet, float>("rpm");
    static readonly AccessTools.FieldRef<Turbojet, float> MaxRpm = AccessTools.FieldRefAccess<Turbojet, float>("maxRPM");
    static readonly AccessTools.FieldRef<Turbojet, float> MinRpm = AccessTools.FieldRefAccess<Turbojet, float>("minRPM");
    static readonly AccessTools.FieldRef<Turbojet, bool> Operable = AccessTools.FieldRefAccess<Turbojet, bool>("operable");
    static readonly AccessTools.FieldRef<Turbojet, bool> HasFuel = AccessTools.FieldRefAccess<Turbojet, bool>("hasFuel");
    static readonly AccessTools.FieldRef<Turbojet, float> Condition = AccessTools.FieldRefAccess<Turbojet, float>("condition");
    static readonly AccessTools.FieldRef<Turbojet, Vector2> Lever = AccessTools.FieldRefAccess<Turbojet, Vector2>("throttleRemap");
    static readonly AccessTools.FieldRef<JetNozzle, Turbojet> EngineOf = AccessTools.FieldRefAccess<JetNozzle, Turbojet>("turbojet");
    static readonly AccessTools.FieldRef<JetNozzle, float> Thrust = AccessTools.FieldRefAccess<JetNozzle, float>("thrustRatio");
    static readonly AccessTools.FieldRef<JetNozzle, float> Facing = AccessTools.FieldRefAccess<JetNozzle, float>("camFacing");
    // the burner is a class inside JetNozzle that other code cannot name
    static readonly System.Reflection.FieldInfo burners = AccessTools.Field(typeof(JetNozzle), "afterburners");
    static readonly AccessTools.FieldRef<object, AudioSource> BurnerSource = OfBurner<AudioSource>("source");
    static readonly AccessTools.FieldRef<object, AudioClip> BurnerOutside = OfBurner<AudioClip>("exteriorSound");
    static readonly AccessTools.FieldRef<object, float> Amount = OfBurner<float>("afterburnerAmount");
    static readonly AccessTools.FieldRef<object, float> Smoothing = OfBurner<float>("smoothing");
    static AccessTools.FieldRef<object, T> OfBurner<T>(string field) { return AccessTools.FieldRefAccess<object, T>(AccessTools.Field(burners.FieldType.GetElementType(), field)); }
    static object[] Burners(JetNozzle n) { return (object[])burners.GetValue(n); }

    static IEnumerable<AudioSource> Near(Aircraft a)
    {
        yield return AirSource(a);
        yield return LowSource(a);
        yield return HighSource(a);
        foreach (var n in Nozzles(a))
        {
            yield return SpoolSource(EngineOf(n));
            yield return IntakeSource(EngineOf(n));
            foreach (var b in Burners(n)) yield return BurnerSource(b);
        }
    }

    /// On the prefab: the game's sources for near the jet never start. The game still sets their volume, pitch and doppler.
    public static void Hush(Aircraft a)
    {
        foreach (var s in Near(a)) if (s) s.playOnAwake = false;
    }

    /// The game's recordings of this aircraft's burner and of its exhaust at full dry power, for the bank to make its own versions of.
    public static AudioClip[] Recordings(Aircraft a)
    {
        return new[] { BurnerOutside(Burners(Nozzles(a)[1])[0]), HighSource(a).clip };
    }

    bool Build()
    {
        if (broken) return false;
        if (Bank.Error != null)
        {
            // without the file the KR-67's sounds are better than none
            broken = true;
            jet = GetComponent<Aircraft>();
            if (jet) foreach (var s in Near(jet)) if (s && s.clip) { s.playOnAwake = true; if (s.isActiveAndEnabled) s.Play(); }
            return false;
        }
        if (!Bank.Ready) { Bank.Step(); return false; }
        jet = GetComponent<Aircraft>();
        var n = Nozzles(jet);
        var list = new Voice[Count];
        luck = UnityEngine.Random.value;
        for (int e = 0; e < 2; e++)
        {
            nozzle[e] = n[e];
            engine[e] = EngineOf(n[e]);
            lag[e] = engine[e].GetComponent<Spool>();
            burner[e] = Burners(n[e])[0];
            var spool = SpoolSource(engine[e]);
            var fire = BurnerSource(burner[e]);
            float other = e;
            list[Howl + e] = Own("howl", spool, 7.3f * other, carry);
            list[Drone + e] = Own("drone", spool, 5.1f * other);
            list[Whine + e] = Theirs(spool, SpoolOutside(engine[e]), SpoolInside(engine[e]), .37f * other);
            var intake = IntakeSource(engine[e]);
            list[Intake + e] = Theirs(intake, intake.clip, null, .37f * other);
            list[Deep + e] = Own("deep", fire, 9.2f * other);
            list[Record + e] = Own("burner", fire, 9.7f * other);
            list[Thump + e] = Own("light2", fire, 0f);
            list[Thump + e].s.loop = false;
            list[Dry + e] = Own("dry", HighSource(jet), 9.7f * other);
            list[Dry + e].s.transform.position = nozzle[e].transform.position;
        }
        list[Air] = Theirs(AirSource(jet), AirOutside(jet), AirInside(jet), 0f);
        list[Low] = Theirs(LowSource(jet), LowSource(jet).clip, null, 0f);
        list[High] = Theirs(HighSource(jet), HighSource(jet).clip, null, 0f);
        // the whine needs no change: there are two of it, which the mix simply counted double
        list[Air].boost = list[Low].boost = list[High].boost = Ears;
        list[Rough] = Own("roar", HighSource(jet), 0f);
        list[Smooth] = Own("roar2", HighSource(jet), 0f);
        list[Body] = Own("body", HighSource(jet), 0f);
        // the jet's roar comes from between the nozzles
        foreach (int i in new[] { Low, High, Rough, Smooth, Body }) list[i].s.transform.position = (nozzle[0].transform.position + nozzle[1].transform.position) * .5f;
        v = list;
        seat = AtSeat(jet);
        foreach (var x in v) x.s.clip = seat && x.inside ? x.inside : x.outside;
        return true;
    }

    Voice Make(AudioSource like, string name, float offset)
    {
        var o = new GameObject("voice_" + name);
        o.transform.SetParent(like.transform, false);
        var s = o.AddComponent<AudioSource>();
        Jet.Sound(like, s);
        s.playOnAwake = false;
        s.loop = true;
        s.volume = 0f;
        return new Voice { s = s, like = like, offset = offset };
    }

    Voice Own(string name, AudioSource like, float seconds, float range = 0f)
    {
        var x = Make(like, name, 0f);
        x.outside = Bank.Clip(name);
        x.inside = Bank.Clip(name + "_in");
        x.boost = Bank.Boost[name] / loops;
        x.offset = seconds / x.outside.length;
        x.same = true;
        if (range > 0f) x.s.maxDistance = range;
        return x;
    }

    Voice Theirs(AudioSource like, AudioClip outside, AudioClip inside, float offset)
    {
        var x = Make(like, outside.name, offset);
        x.outside = outside;
        x.inside = inside;
        return x;
    }

    /// The burner's fuel as the throttle has just asked for it. Without Spool the game only keeps the smoothed value, and one step backwards gives the target.
    void FixedUpdate()
    {
        if (v == null) return;
        for (int e = 0; e < 2; e++)
        {
            if (lag[e]) { want[e] = lag[e].Fuel; continue; }
            float a = Amount(burner[e]), k = Mathf.Clamp01(Smoothing(burner[e]) * Time.deltaTime);
            want[e] = k > 0f ? Mathf.Clamp01(was[e] + (a - was[e]) / k) : a;
            was[e] = a;
        }
    }

    static float Soft(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    /// The cockpit walls take more from a high tone than from a low one. The loop for the seat has their damping in it as it is at idle, this adds what is missing further up (Engine sound/wallgain.py).
    float Behind(float semitones)
    {
        return (1f - .08f * Mathf.Clamp01(semitones / top)) * Mathf.Pow(2f, -.045f * Mathf.Max(0f, semitones - top));
    }

    static float Between(float x, float a, float ya, float b, float yb)
    {
        return Mathf.Lerp(ya, yb, (x - a) / (b - a));
    }

    /// The speed the throttle asks this engine for, as a share of full speed. The same sum as in Turbojet.FixedUpdate.
    float Asked(Turbojet t)
    {
        var l = Lever(t);
        float idle = MinRpm(t), all = MaxRpm(t);
        return Mathf.Lerp(idle, idle + (all - idle) * (Condition(t) * .5f + .5f), (jet.GetInputs().throttle - l.x) / (l.y - l.x)) / all;
    }

    /// The speed the sound goes by, as a share of full speed. In the run that was approved it moves by 700 rpm a second, and the howl and the full roar follow at their own pace.
    /// The engine itself is slower now (Spool), its push arrives together with the howl. So the sound goes by what the throttle asks for, as the small core of a real engine comes up before its big fan.
    /// An engine that starts, dies or runs dry is heard as it is.
    float Core(int e, bool there, float step, out bool on)
    {
        on = false;
        if (!there) return core[e] = 0f;
        var t = engine[e];
        float r = Mathf.Clamp01(Rpm(t) / MaxRpm(t));
        on = jet.Ignition && Operable(t) && HasFuel(t) && r > .99f * MinRpm(t) / MaxRpm(t);
        if (!heard) return core[e] = r;
        return core[e] += Mathf.Clamp((on ? Asked(t) : r) - core[e], -.23333f * step, .23333f * step);
    }

    /// How much of the way something that needs this many seconds goes in one step.
    static float Part(float step, float seconds)
    {
        return 1f - Mathf.Exp(-step / seconds);
    }

    static float Loudness(float x)
    {
        for (int i = 1; i < Step.Length; i++) if (x < Step[i]) return Between(x, Step[i - 1], Loud[i - 1], Step[i], Loud[i]);
        return Loud[Loud.Length - 1];
    }

    /// The height of one engine's howl. A slow throttle is followed exactly. With a fast one the howl climbs at its own speed, goes on when the engine
    /// has long reached full speed, and lands softly. In the burner it doesn't land: it climbs on at one speed and fades from the height of full dry power on,
    /// until it is gone. Then it waits, silent, at that height, and comes back in from there when the burner goes out. A rest that is all but lost far up is let go, so nothing whistles down from there.
    void Climb(int e, float k, float step)
    {
        float goal = top * Mathf.Max(k, 0f), way = goal - tone[e], v = step > 0f ? (goal - aim[e]) / step : 0f;
        if (!heard)
        {
            gone[e] = lit[e];
            tone[e] = pitch[e] = lit[e] ? top : goal;
            aim[e] = goal;
            return;
        }
        if (step <= 0f) return;
        aim[e] = goal;
        if (lit[e])
        {
            if (!gone[e])
            {
                tone[e] += rise * step;
                gone[e] = tone[e] - top >= last * rise;
            }
            if (gone[e])
            {
                tone[e] = pitch[e] = top;
                return;
            }
        }
        else
        {
            if (!gone[e] && Weaker((tone[e] - top) / rise) > 8f)
            {
                tone[e] = pitch[e] = top;
                share[e] = 0f;
                way = goal - top;
            }
            gone[e] = false;
            if (way > 0f) tone[e] += Mathf.Min(way, step * Mathf.Min(Mathf.Max(v, 0f) + Mathf.Sqrt(10f * way), climb));
            else tone[e] -= Mathf.Min(-way, step * Mathf.Min(Mathf.Max(-v, 0f) + Mathf.Sqrt(-10f * way), 8f));
        }
        pitch[e] += (tone[e] - pitch[e]) * Part(step, .05f);
    }

    static float Weaker(float x)
    {
        for (int i = 1; i < After.Length; i++) if (x < After[i]) return x <= 0f ? 0f : Between(x, After[i - 1], Lost[i - 1], After[i], Lost[i]);
        return Lost[Lost.Length - 1];
    }

    /// What is left of the howl of one engine on its way out. Only its volume: a treble cut of the game's sound engine on top of it made the upper partials louder instead of softer (Engine sound/solo.py).
    float Away(int e)
    {
        if (gone[e]) return 0f;
        float x = (pitch[e] - top) / rise;
        return x > 0f ? Mathf.Pow(10f, -.05f * Weaker(x)) * Soft((last - x) / .4f) : 1f;
    }

    void LateUpdate()
    {
        if (v == null && !Build()) return;
        var eye = SceneSingleton<CameraStateManager>.i;
        if (!eye || !jet) return;
        if ((eye.transform.position - transform.position).sqrMagnitude > carry * carry)
        {
            if (heard) foreach (var x in v) if (x.s && x.s.isPlaying) x.s.Stop();
            heard = false;
            return;
        }
        bool inside = AtSeat(jet);
        if (inside != seat) Ear(inside);

        float now = Time.time, step = Time.deltaTime, all = gain * Plugin.EngineVolume.Value;
        float rm = 0f, tm = 0f, power = 0f, face = 0f, dip = 1f;
        for (int e = 0; e < 2; e++)
        {
            bool there = engine[e] && nozzle[e];
            float r = Core(e, there, step, out bool on), t = !there ? 0f : on ? Mathf.Clamp01((r * MaxRpm(engine[e]) - .85f * MinRpm(engine[e])) / (MaxRpm(engine[e]) - MinRpm(engine[e]))) : Mathf.Clamp01(Thrust(nozzle[e]));
            speed[e] = r;
            rm += .5f * r;
            tm += .5f * t;
            power += .5f * Mathf.Pow(t, 1.6f);
            face += there ? .5f * Facing(nozzle[e]) : 0f;
            Flame(e, there, now, step);
            if (due[e] || now - light[e] < .3f) dip = Mathf.Min(dip, 1f - .35f * Mathf.Exp(-Mathf.Pow((now - light[e] + .1f) / .07f, 2f)));
            Climb(e, (r - 1f / 3f) * 1.5f, step);
        }
        // the burners take the place of the full dry power, and the howl comes back in as they go out
        float fire = Mathf.Clamp01((g[0] + g[1]) * .5f), open = Soft((rm - .93f) / .05f);
        if (!heard) half = full = open;
        for (int e = 0; e < 2; e++)
        {
            float back = gone[e] ? 0f : lit[e] ? 1f : 1f - fire;
            share[e] = gone[e] || !heard ? back : share[e] + (back - share[e]) * Part(step, .3f);
        }
        heard = true;
        half += (open - half) * Part(step, open > half ? .42f : .1f);
        full += (half - full) * Part(step, half > full ? .42f : .1f);
        for (int e = 0; e < 2; e++)
        {
            // the voice of the engine. k: 0 at idle, 1 at full speed. Below idle it comes up from nothing
            float r = speed[e], k = (r - 1f / 3f) * 1.5f, up = Soft(r * 3f), low = k < 0f ? .4f + .6f * r * 3f : 1f, kk = Mathf.Max(k, 0f);
            float x = pitch[e] / top, high = Mathf.Pow(2f, pitch[e] / 12f), under = Mathf.Pow(2f, Mathf.Min(pitch[e], top) / 12f), walls = inside ? .62f : 1f;
            float hv = Loudness(x) * share[e] * Away(e) * (inside ? (1f + .35f * Soft((x - .3f) / .4f)) * Behind(pitch[e]) : 1f);
            float dv = k < .5f ? Between(k, 0f, 1f, .5f, .9f) : Between(k, .5f, .9f, 1f, .62f);
            Play(Howl + e, .65f * hv * up * walls * all, .92f * high * low * (e == 0 ? 1f : 1.0065f));
            Play(Drone + e, .21f * dv * up * walls * all, (.84f + .44f * kk) * under / (1f + .4348f * kk) * low * (e == 0 ? 1f : 1.0095f));
            float whine = Mathf.Max(0f, 1f - Mathf.Pow(1f - r, 4f) - .95f * r) * .902f, whinePitch = .88f * (.9f + .5f * (r - .3f) / .7f);
            Play(Whine + e, whine * all, whinePitch);
            Play(Intake + e, inside ? 0f : whine * IntakeFacing(jet) * all, whinePitch);
        }
        float exhaust = inside ? 1f : Mathf.Clamp01(.5f + .5f * face), km = Mathf.Clamp01((rm - 1f / 3f) * 1.5f);
        if (inside) Play(Air, rm * rm * .72f * all, .88f * (.5f + .5f * rm));
        else Play(Air, rm * rm * .6f * (1f - .45f * km) * all, .86f * (.5f + .5f * tm));
        Play(Low, inside ? 0f : Mathf.Max(0f, 1f - Mathf.Pow(1f - tm, 4f) - tm) * 1.785f * exhaust * all, .84f);
        Play(High, inside ? 0f : tm * .176f * exhaust * all, .84f);

        float place = dip * exhaust * (inside ? .7225f : 1f) * all, opened = full * (1f - fire) * (1f - fire) * place;
        float roar = power * 1.75f * Mathf.Clamp(1f - .45f * (g[0] + g[1]) / 2.1f, .3f, 1f) * place, turn = Soft((tm - .4f) / .3f) * Mathf.PI * .5f;
        Play(Rough, roar * Mathf.Cos(turn), 1f);
        Play(Smooth, Mathf.Max(0f, roar * Mathf.Sin(turn) - .595f * opened), 1f);
        if (inside) opened *= 1.2f;
        Play(Body, 1.85f * opened, 1f);
        for (int e = 0; e < 2; e++) Play(Dry + e, .68f * opened, e == 0 ? .8f : .7616f);
        for (int e = 0; e < 2; e++)
        {
            float f = g[e] * exhaust * BurnerLayer * (inside ? .81f : 1f) * all;
            Play(Deep + e, 1.3f * f, e == 0 ? 1f : .957f);
            Play(Record + e, 1.15f * f, e == 0 ? .84f : .80f);
            var b = v[Thump + e];
            if (!b.s) continue;
            Follow(b);
            b.s.volume = Mathf.Min(1f, 1.35f * exhaust * (inside ? .7871f : 1f) * all / b.boost);
            if (due[e] && now >= light[e] - .015f)
            {
                due[e] = false;
                if (now - popped[e] > .6f) { popped[e] = now; b.s.pitch = e == 0 ? 1f : .93f; b.s.Play(); }
            }
        }
    }

    /// How strongly the burner of one engine sounds, 1 = steady at full fuel. It comes with a kick and goes within a moment.
    void Flame(int e, bool there, float now, float step)
    {
        bool on = there && want[e] > .02f;
        if (on && !lit[e])
        {
            int o = 1 - e;
            light[e] = lag[e] ? lag[e].LightAt : lit[o] && now - light[o] < .1f ? light[o] + gap : now + lead;
            lit[e] = due[e] = true;
            level[e] = want[e];
        }
        else if (!on && lit[e])
        {
            lit[e] = due[e] = false;
            tail[e] = g[e];
            end[e] = now + .12f * e;
        }
        float x = tail[e] * Mathf.Exp(-Mathf.Max(0f, now - end[e]) / .16f);
        if (lit[e])
        {
            level[e] = Mathf.Lerp(level[e], want[e], 1f - Mathf.Exp(-step / .15f));
            float t = now - light[e];
            if (t > 0f) x = Mathf.Max(x, Soft(t / .09f) * (1f + .35f * Mathf.Exp(-t / .4f)) * Mathf.Lerp(.6f, 1f, level[e]));
        }
        g[e] = x < .001f ? 0f : x;
    }

    void Play(int i, float volume, float pitch)
    {
        var x = v[i];
        if (!x.s) return;                       // went away with a part that was shot off
        volume /= x.boost;
        if (volume < .0008f)
        {
            if (x.s.isPlaying) x.s.Stop();
            return;
        }
        x.s.volume = volume > 1f ? 1f : volume;
        x.s.pitch = pitch;
        Follow(x);
        if (x.s.isPlaying || !x.s.isActiveAndEnabled) return;
        x.s.timeSamples = Mathf.Min((int)(Mathf.Repeat(luck + x.offset, 1f) * x.s.clip.samples), x.s.clip.samples - 1);
        x.s.Play();
    }

    static void Follow(Voice x)
    {
        if (!x.like) return;
        if (x.s.mute != x.like.mute) x.s.mute = x.like.mute;
        float d = x.like.dopplerLevel;
        if (x.s.dopplerLevel != d) x.s.dopplerLevel = d;
    }

    /// From outside into the seat or back.
    void Ear(bool inside)
    {
        seat = inside;
        foreach (var x in v)
        {
            if (!x.s) continue;
            var c = inside && x.inside ? x.inside : x.outside;
            if (x.s.clip == c) continue;
            bool on = x.s.isPlaying;
            float at = x.same && x.s.clip ? x.s.timeSamples / (float)x.s.clip.samples : UnityEngine.Random.value;
            if (on) x.s.Stop();
            x.s.clip = c;
            if (!on || !x.s.loop) continue;
            x.s.timeSamples = Mathf.Min((int)(at * c.samples), c.samples - 1);
            x.s.Play();
        }
    }

    /// The calculated loops and my two versions of the game's burner recording, once for all jets.
    public static class Bank
    {
        sealed class Raw { public int hz; public float[] x; }
        static Dictionary<string, Raw> raw;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioClip[] source;
        static readonly string[] called = { "burner", "dry" };
        static volatile int stage;               // 0 not started, 1 reading the file, 2 waiting for the recording, 3 working on it, 4 ready to become clips, 5 done
        public static volatile Exception Error;
        /// How much louder the samples are than in the mix: a source can be turned up to 1 and no further, and a clip made by hand may hold more than 1.
        public static readonly Dictionary<string, float> Boost = new Dictionary<string, float> { { "howl", 3.2f }, { "drone", 1.5f }, { "roar", 3.8f }, { "roar2", 3.8f }, { "body", 4f }, { "dry", 1.6f }, { "deep", 4.5f }, { "burner", 4f }, { "light2", 2.6f } };
        public static bool Ready { get { return stage == 5; } }

        public static void Start(string file, AudioClip[] recordings)
        {
            if (stage != 0) return;
            source = recordings;
            stage = 1;
            Work(() => { raw = Read(file); stage = 2; });
        }

        static void Work(Action a)
        {
            new Thread(() => { try { a(); } catch (Exception e) { Error = e; } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "KR-74 engine sound" }.Start();
        }

        static Dictionary<string, Raw> Read(string file)
        {
            var d = new Dictionary<string, Raw>();
            using (var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(file))))
            {
                if (new string(r.ReadChars(4)) != "KRSN" || r.ReadInt32() != 1) throw new InvalidDataException("KR74.sound is not readable");
                for (int left = r.ReadInt32(); left > 0; left--)
                {
                    string name = System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                    int hz = r.ReadInt32(), n = r.ReadInt32();
                    float f = r.ReadSingle() / 32768f;
                    var b = r.ReadBytes(n * 2);
                    if (b.Length != n * 2) throw new EndOfStreamException(name);
                    var x = new float[n];
                    for (int i = 0; i < n; i++) x[i] = (short)(b[2 * i] | b[2 * i + 1] << 8) * f;
                    d[name] = new Raw { hz = hz, x = x };
                }
            }
            return d;
        }

        /// Once a frame until everything is there. Sounds may only be touched on the game's own thread.
        public static void Step()
        {
            if (Error != null || stage == 0 || stage == 5) return;
            try
            {
                if (stage == 2)
                {
                    foreach (var c in source)
                    {
                        if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
                        if (c.loadState == AudioDataLoadState.Failed) throw new InvalidDataException("the game's recording " + c.name + " cannot be read");
                    }
                    foreach (var c in source) if (c.loadState != AudioDataLoadState.Loaded) return;
                    var todo = new List<Action>();
                    for (int i = 0; i < source.Length; i++)
                    {
                        var c = source[i];
                        string name = called[i];
                        int channels = c.channels, rate = c.frequency;
                        var x = new float[c.samples * channels];
                        if (!c.GetData(x, 0)) throw new InvalidDataException("the game's recording " + c.name + " cannot be read");
                        todo.Add(() => Walls(name, x, channels, rate, name == "dry" ? 80f : 0f));
                    }
                    stage = 3;
                    Work(() => { foreach (var w in todo) w(); stage = 4; });
                }
                else if (stage == 4)
                {
                    foreach (var b in Boost)
                        foreach (string name in new[] { b.Key, b.Key + "_in" })
                            if (!clips.ContainsKey(name)) { Make(name, b.Value); return; }      // one a frame
                    raw = null;
                    source = null;
                    stage = 5;
                }
            }
            catch (Exception e) { Error = e; }
        }

        /// One channel, without the notes below lowest, and once more as it comes through the cockpit walls: three simple filters that follow the difference between the game's own two burner recordings.
        static void Walls(string name, float[] taken, int channels, int rate, float lowest)
        {
            int n = taken.Length / channels;
            var a = new float[n];
            float top = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                for (int c = 0; c < channels; c++) s += taken[i * channels + c];
                a[i] = s / channels;
                top = Mathf.Max(top, Mathf.Abs(a[i]));
            }
            if (top < .01f) throw new InvalidDataException("the game's recording for " + name + " is empty");
            if (lowest > 0f)
            {
                double t = Math.Tan(Math.PI * lowest / rate), q = 1 / (1 + Math.Sqrt(2) * t + t * t), a1 = 2 * (t * t - 1) * q, a2 = (1 - Math.Sqrt(2) * t + t * t) * q, u1 = 0, u2 = 0;
                var b = new float[n];
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < n; i++)
                    {
                        double x = a[i], o = q * x + u1;
                        u1 = -2 * q * x - a1 * o + u2;
                        u2 = q * x - a2 * o;
                        b[i] = (float)o;
                    }
                a = b;
            }
            var y = new float[n];
            double w = -2 * Math.PI / rate, p1 = Math.Exp(w * 197.2), z1 = Math.Exp(w * 572.4), p2 = Math.Exp(w * 887.2), p3 = Math.Exp(w * 25377.6);
            double k = Math.Pow(10, .882 / 20) * (1 - p1) / (1 - z1) * (1 - p2) * (1 - p3), x1 = 0, s1 = 0, s2 = 0, s3 = 0;
            for (int pass = 0; pass < 2; pass++)     // twice round, so that the end fits the beginning
                for (int i = 0; i < n; i++)
                {
                    double x = a[i];
                    s1 = p1 * s1 + x - z1 * x1;
                    x1 = x;
                    s2 = p2 * s2 + s1;
                    s3 = p3 * s3 + s2;
                    y[i] = (float)(s3 * k);
                }
            raw[name] = new Raw { hz = rate, x = a };
            raw[name + "_in"] = new Raw { hz = rate, x = y };
        }

        public static AudioClip Clip(string name) { return clips[name]; }

        static void Make(string name, float boost)
        {
            var r = raw[name];
            var x = r.x;
            for (int i = 0; i < x.Length; i++) x[i] *= boost * Ears;
            var c = AudioClip.Create("KR74_" + name, x.Length, 1, r.hz, false);
            c.hideFlags = HideFlags.HideAndDontSave;
            if (!c.SetData(x, 0)) throw new InvalidDataException(name);
            clips[name] = c;
        }
    }
}

}
