// Adapted from Resolute's LanceVisuals.UpdateFlight and LanceExhaustStage.
// Copyright (c) 2026 RValeWorks, MIT. See LICENSE.Resolute.txt.
using System;

namespace KR74.Aam30
{
    // Pure presentation state. It never reads targeting, flight speed or reserve.
    internal sealed class AamEnvelope
    {
        internal int Stage { get; private set; } = -1;
        internal bool Burning { get; private set; }
        internal float Brightness { get; private set; }
        internal float Hot { get; private set; } = 1f;
        private float changed, initial, initialHot;

        internal static float Smooth(float x)
        {
            if (x<=0f) return 0f;
            if (x>=1f) return 1f;
            return x*x*(3f-2f*x);
        }

        internal void Step(float now)
        {
            if (Stage<0) return;
            float dt=Math.Max(0f, now-changed);
            if (Burning)
            {
                float rise=Smooth(dt/(Stage==1 ? .25f : .08f));
                Brightness=initial+(1f-initial)*rise;
                Hot=Stage==1 ? initialHot*(1f-rise) : 1f;
            }
            else
            {
                // MotorThrust advances to the second motor on the following
                // physics tick. Bridge the handoff, with a bounded fallback
                // if the successor never starts. Actual shutdown takes .18 s.
                float handoff=Stage==0 ? .08f : 0f;
                Brightness=initial*(1f-Smooth((dt-handoff)/.18f));
            }
        }

        internal void Change(int stage,bool active,float now)
        {
            if ((uint)stage>=3 || stage<Stage || (!active && stage!=Stage) ||
                (stage==Stage && (active || !Burning))) return;
            Step(now);
            initial=Brightness;
            initialHot=Hot;
            changed=now;
            Stage=stage;
            Burning=active;
            Step(now);
        }

        internal void Reset()
        {
            Stage=-1;
            Brightness=initial=changed=0f;
            Hot=initialHot=1f;
            Burning=false;
        }
    }
}

