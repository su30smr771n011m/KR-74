using System;

using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    // All three stages are present on the prefab. The encyclopedia and launch
    // calculations see exactly the fuel carried into flight, including reserve.
    internal static class AamDynamics
    {
        internal const float Launch = 180f, MaxRange = 55000f;
        internal static float ReferenceRange { get; private set; }
        internal const float GameIsp = 250f;
        internal static readonly float[] Durations = { 1.5f, 5f, 2f };
        internal static readonly float[] Loads = { 24f, 36f, 20f };
        internal static float Thrust(int i) => Loads[i] / Durations[i] * (9.81f * GameIsp);

        internal static event Action<Missile,int,bool> StageChanged;
        private static ManualLogSource log;
        private static WeaponInfo round;
        private static readonly Type M = typeof(Missile);
        private static readonly Type S = typeof(ARHSeeker);
        private static readonly FieldInfo motors = AccessTools.Field(M, "motors");
        private static readonly Type element = motors.FieldType.GetElementType();
        private static readonly MethodInfo burnout = AccessTools.Method(element, "Burnout");
        private static readonly FieldInfo jets = AccessTools.Field(element, "particleSystems");
        private static readonly FieldInfo trails = AccessTools.Field(element, "trailEmitters");
        private static readonly FieldInfo duration = AccessTools.Field(element, "burnTime");
        private static readonly FieldInfo rate = AccessTools.Field(element, "burnRate");
        private static readonly FieldInfo force = AccessTools.Field(element, "thrust");
        private static readonly FieldInfo fuel = AccessTools.Field(element, "fuelMass");
        private static readonly FieldInfo life = AccessTools.Field(typeof(TrailEmitter), "emitLifetime");
        private static readonly FieldInfo delay = AccessTools.Field(typeof(TrailEmitter), "emitDelay");
        private static readonly MethodInfo clone = AccessTools.Method(typeof(object), "MemberwiseClone");
        internal static readonly AccessTools.FieldRef<ARHSeeker, bool> Locked = AccessTools.FieldRefAccess<ARHSeeker, bool>("radarLockEstablished");
        internal static readonly AccessTools.FieldRef<ARHSeeker, float> Signal = AccessTools.FieldRefAccess<ARHSeeker, float>("returnStrength");
        internal static readonly AccessTools.FieldRef<ARHSeeker, bool> Jammed = AccessTools.FieldRefAccess<ARHSeeker, bool>("isJammed");
        internal static readonly AccessTools.FieldRef<ARHSeeker, float> Jam = AccessTools.FieldRefAccess<ARHSeeker, float>("jamAccumulation");
        internal static readonly AccessTools.FieldRef<ARHSeeker, float> Tolerance = AccessTools.FieldRefAccess<ARHSeeker, float>("jamTolerance");
        internal static readonly AccessTools.FieldRef<MissileSeeker, Unit> Target = AccessTools.FieldRefAccess<MissileSeeker, Unit>("targetUnit");
        private static readonly AccessTools.FieldRef<MissileSeeker, Missile> host = AccessTools.FieldRefAccess<MissileSeeker, Missile>("missile");

        internal static readonly AccessTools.FieldRef<ARHSeeker, RadarParams> Parameters = AccessTools.FieldRefAccess<ARHSeeker, RadarParams>("radarParameters");
        internal static void TuneSensor(ARHSeeker seeker)
        {
            // Game-only deltas on this clone. Keep native limits and signal floor.
            Tolerance(seeker) = Mathf.Clamp01(Tolerance(seeker) + .05f);
            Parameters(seeker).dopplerFactor += .005f;
        }

        private static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(AamDynamics), name);

        public static void Install(Harmony h, ManualLogSource logger)
        {
            log = logger;
            AamLaunch.Install(h);
            h.Patch(AccessTools.Method(M, "MotorThrust"), prefix: Patch(nameof(PreMotor)), postfix: Patch(nameof(PostMotor)));
            h.Patch(AccessTools.Method(S, "Initialize"), postfix: Patch(nameof(AfterInitialization)));
            h.Patch(AccessTools.Method(S, "Seek"), postfix: Patch(nameof(AfterSeek)));
            // The game continues to own Seek, SlowChecks, aim, jink, physics and RPCs.
            h.Patch(AccessTools.Method(S, "DatalinkMode"), prefix: Patch(nameof(NativeTrack)));
            h.Patch(AccessTools.Method(S, "TerminalMode"), prefix: Patch(nameof(NativeTrack)));
        }
        public static void Configure(Missile missile, WeaponInfo info)
        {
            if (!missile || !info || info.shortName != "AAM-30" || missile.GetWeaponInfo() != info)
                throw new ArgumentException("Configure the isolated AAM-30 clone after binding its own WeaponInfo");
            var seeker = missile.GetComponent<ARHSeeker>();
            var source = Motors(missile);
            if (!seeker || source.Length != 2 || missile.GetComponent<AamFlight>())
                throw new InvalidOperationException("Expected a fresh two-motor Scythe clone with native ARH");
            TuneSensor(seeker);
            var schedule = Schedule(source);
            motors.SetValue(missile, schedule);
            AccessTools.Field(M, "mass").SetValue(missile, Launch);
            info.massPerRound = Launch;
            info.costPerRound = 1.45f;
            info.maxSpeed = -1f; // Invalidate GetMaxSpeed cache inherited from the donor.
            info.targetRequirements.maxRange = MaxRange;
            ReferenceRange = Encyclopedia.WeaponLookup["AAM2_single"].info.targetRequirements.maxRange;
            log.LogInfo("AAM-30 independent flight controller using Nuclear Option ARH");
            missile.gameObject.AddComponent<AamFlight>();
            round = info;
        }

        internal static Array Schedule(Array source)
        {
            var schedule = Array.CreateInstance(element, Loads.Length);
            for (int i = 0; i < Loads.Length; i++)
            {
                // Retain the clone's native particle, sound and light references.
                object motor = clone.Invoke(source.GetValue(i == 2 ? 0 : i), null);
                duration.SetValue(motor, Durations[i]);
                fuel.SetValue(motor, Loads[i]);
                force.SetValue(motor, Thrust(i));
                rate.SetValue(motor, 0f);
                AccessTools.Field(element, "delayTimer").SetValue(motor, 0f);
                AccessTools.Field(element, "activated").SetValue(motor, false);
                schedule.SetValue(motor, i);
            }
            return schedule;
        }

        internal static Array Motors(Missile m) => (Array)motors.GetValue(m);
        internal static void StartStage(Array stages, int i)
        {
            var motor = stages.GetValue(i);
            foreach (var trail in (TrailEmitter[])trails.GetValue(motor))
            {
                if (!trail) continue;
                life.SetValue(trail, Durations[i]);
                delay.SetValue(trail, 0f);
            }
        }

        // Vanilla decrements a whole step even when there is only a fraction
        // left. Limit that final step, and don't let a float residue buy an extra tick.
        internal static void PrepareEnd(object motor, int i, float step, float seconds)
        {
            float left = (float)fuel.GetValue(motor);
            // Same finite remainder cap as Resolute 0.8.4 NaturalLanceFlight.
            // Native Motor.Thrust consumes that remainder once on this tick.
            rate.SetValue(motor, Mathf.Min(Loads[i] / Durations[i], Mathf.Max(0f, left) / step));
            force.SetValue(motor, Thrust(i) * Mathf.Clamp01(seconds / step));
        }

        internal static float EndStage(object motor, int i)
        {
            fuel.SetValue(motor, 0f);
            force.SetValue(motor, Thrust(i));
            float mass = Launch;
            for (int j = 0; j <= i; j++) mass -= Loads[j];
            return mass;
        }

        internal static void EndEffects(object motor)
        {
            // A positive rounding residue means native Burnout has not run.
            if ((float)fuel.GetValue(motor) > 0f) burnout.Invoke(motor, new object[] { false });
            // Stock boost has a non-looping two-second emitter. Burnout(false)
            // only stops loops, which would overlap our 1.5 s boost and sustain.
            // Let already emitted particles dissipate normally.
            foreach (var fire in (ParticleSystem[])jets.GetValue(motor))
                if (fire && fire.isEmitting) fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var trail in (TrailEmitter[])trails.GetValue(motor)) if (trail) trail.StopTrail();
        }

        private static bool PreMotor(Missile __instance, int ___motorStage, out AamFlight __state)
        {
            __state = null;
            if (ReferenceEquals(round, null) || !ReferenceEquals(__instance.GetWeaponInfo(), round)) return true;
            if (!__instance.TryGetComponent<AamFlight>(out var flight)) return true;
            int previous = flight.Stage;
            bool allow = flight.Before(__instance, ___motorStage, out __state);
            if (allow && previous != flight.Stage) Notify(__instance, flight.Stage, true);
            return allow;
        }

        private static void Notify(Missile m, int stage, bool active)
        {
            try { StageChanged?.Invoke(m, stage, active); }
            catch (Exception ex) { log.LogError("AAM-30 visual stage listener: " + ex); }
        }
        private static void PostMotor(Missile __instance, AamFlight __state)
        {
            if (__state == null) return;
            __state.End(__instance);
            Notify(__instance, __state.Stage, false);
        }
        private static void AfterInitialization(ARHSeeker __instance)
        {
            if (ReferenceEquals(round, null)) return;
            var m = host(__instance);
            if (m && ReferenceEquals(m.GetWeaponInfo(), round) && m.LocalSim && m.TryGetComponent<AamFlight>(out var flight))
                flight.Begin(m);
        }

        private static void AfterSeek(ARHSeeker __instance)
        {
            if (ReferenceEquals(round, null)) return;
            var m = host(__instance);
            if (m && ReferenceEquals(m.GetWeaponInfo(), round) && m.LocalSim && m.TryGetComponent<AamFlight>(out var flight))
                flight.AfterSeek(m);
        }

        private static bool NativeTrack(ARHSeeker __instance)
        {
            if (ReferenceEquals(round, null)) return true;
            var m = host(__instance);
            if (!m || !m.LocalSim || !ReferenceEquals(m.GetWeaponInfo(), round) || !m.TryGetComponent<AamFlight>(out var flight)) return true;
            flight.Track(m, __instance);
            return false;
        }
    }
}

