// Resolute integration adapted for a single AAM-30 nozzle.
// Copyright (c) 2026 RValeWorks, MIT. See LICENSE.Resolute.txt.
using System;
using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    public sealed class AamExhaust : MonoBehaviour
    {
        internal const float Mouth = AamProfile.Mouth;
        internal const float Radius = AamProfile.Radius;
        private readonly AamEnvelope state = new AamEnvelope();
        private Missile projectile;
        private AamPlume flame;
        private AamSmoke wake;
        private bool smokeless;
        public int Stage => state.Stage;
        public float Brightness => state.Brightness;
        public bool Burning => state.Burning;
        public float BoostBlend => state.Hot;

        internal static void Configure(Missile missile)
        {
            if (missile.GetComponent<AamExhaust>()) return;
            var exhaust=missile.gameObject.AddComponent<AamExhaust>();
            AamPlume.Prepare();
            foreach (var motor in AamDynamics.Motors(missile))
            {
                var type=motor.GetType();
                AccessTools.Field(type,"particleSystems").SetValue(motor,Array.Empty<ParticleSystem>());
                AccessTools.Field(type,"trailEmitters").SetValue(motor,Array.Empty<TrailEmitter>());
                AccessTools.Field(type,"lights").SetValue(motor,Array.Empty<Light>());
            }
            // The native booster and sustainer objects also own audio sources.
            // Stay inside the clone's Effects branch and keep those objects active.
            var effects=missile.transform.Find("Effects");
            if (!effects) throw new InvalidOperationException("Missing Scythe effects root");
            AamDistantGlow.Prepare(effects);
            foreach (var s in effects.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main=s.main;
                main.playOnAwake=false;
                if (s.TryGetComponent<ParticleSystemRenderer>(out var r)) r.enabled=false;
            }
            foreach (var trail in effects.GetComponentsInChildren<TrailEmitter>(true)) trail.enabled=false;
            foreach (var light in effects.GetComponentsInChildren<Light>(true)) light.enabled=false;
            AamDynamics.StageChanged-=Changed;
            AamDynamics.StageChanged+=Changed;
        }

        static void Changed(Missile missile,int stage,bool active)
        {
            if (!missile || missile.disabled || !missile.TryGetComponent<AamExhaust>(out var e) || !e.isActiveAndEnabled) return;
            e.projectile=missile;
            if (stage==e.Stage && active==e.Burning) return;
            e.state.Change(stage,active,Time.time);
            if (e.Stage!=stage || e.Burning!=active) return;
            if (active)
            {
                if (e.flame==null) e.flame=new AamPlume(e.transform);
            }
            e.Smoke();
        }

        // One wake for the whole burn, boost, sustain and sprint. During a coast it thins out to a faint
        // trace. A wake that has run out is replaced as soon as the motor burns again.
        void Smoke()
        {
            if (wake && !wake.Done) { wake.Burn(Burning); return; }
            if (!Burning || smokeless || !Datum.origin) return;
            try { wake=AamSmoke.Create(transform); }
            catch (Exception ex)
            {
                // The missile flies on without smoke, with one message instead of one per frame.
                smokeless=true;
                Debug.LogWarning("[AAM-30] No smoke. "+ex.Message);
            }
        }

        void DetachSmoke()
        {
            if (wake) wake.End();
            wake=null;
        }

        void LateUpdate()
        {
            if (flame==null || (!Burning && Brightness==0f && !flame.Visible)) return;
            // Disabled rounds can remain in the scene for two seconds. No
            // further MotorThrust callback is guaranteed after detonation.
            if (!projectile || projectile.disabled) { Extinguish(); return; }
            Smoke();
            state.Step(Time.time);
            float km=Mathf.Max(0f,transform.position.GlobalY()*.001f);
            var density=GameAssets.i.airDensityAltitude;
            float expansion=1f-Mathf.Sqrt(Mathf.Clamp01(density.Evaluate(km)/Mathf.Max(.001f,density.Evaluate(0f))));
            flame.Update(state.Brightness,state.Hot,expansion);
        }

        void OnDisable() => Extinguish();

        void Extinguish()
        {
            DetachSmoke();
            state.Reset();
            projectile=null;
            if (flame!=null) flame.Hide();
        }
        void OnDestroy()
        {
            if (flame!=null) flame.Dispose();
        }
    }
}


