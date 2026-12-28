using System;
using HarmonyLib;
using UnityEngine;
using static KR74.Aam30.AamDynamics;

namespace KR74.Aam30
{
    // Attached only to the independent IFRIT_AAM30 projectile. The host's
    // ARHSeeker calls Track during Seek. Observers consume NetworkseekerMode.
    public sealed class AamFlight : MonoBehaviour
    {
        static AccessTools.FieldRef<ARHSeeker,T> Field<T>(string name)
            => AccessTools.FieldRefAccess<ARHSeeker,T>(name);
        static readonly AccessTools.FieldRef<ARHSeeker,float>
            attempt = Field<float>("lastActiveTrackAttempt"),
            terminal = Field<float>("terminalRange"), delay = Field<float>("homingLockDelay"),
            persistence = Field<float>("lockPerseverance"), angle = Field<float>("maxDatalinkAngle"),
            distance = Field<float>("targetDist"), timeLeft = Field<float>("timeToTarget"),
            loft = Field<float>("loftAmount"), top = Field<float>("topSpeed");
        static readonly AccessTools.FieldRef<ARHSeeker,bool>
            armed = Field<bool>("armed"), credited = Field<bool>("achievedLock");
        static readonly AccessTools.FieldRef<ARHSeeker,GlobalPosition> known = Field<GlobalPosition>("knownPos");
        static readonly AccessTools.FieldRef<ARHSeeker,Vector3>
            velocity = Field<Vector3>("knownVel"), bias = Field<Vector3>("positionalErrorVector"),
            acceleration = Field<Vector3>("knownAccel");
        static readonly AccessTools.FieldRef<Missile,float> area =
            AccessTools.FieldRefAccess<Missile,float>("currentFinArea");

        Array motors;
        ARHSeeker arh;
        Missile owner;
        TrackingInfo report;
        readonly AamState state = new AamState();
        Func<float> getReturn;
        GlobalPosition packet, fix, memory;
        Vector3 reportVelocity, fixVelocity, memoryVelocity;
        internal bool Inertial { get; private set; }
        internal float MemoryTime => state.Memory;
        float baseLoft;
        bool initialized, hasCourse;
        PersistentID subject;
        public bool ProxyLive { get; private set; }
        internal float LoftScale { get; private set; }
        internal int ScanCount => state.Scans;
        internal float LastPacket => state.Packet;
        internal float LastFix => state.Fix;
        internal bool HasCourse => hasCourse;

        int current = -1;
        internal int Stage => current;
        float elapsed, coastAt = -1;
        bool complete, sprint;

        void Bind(Missile m)
        {
            motors = Motors(m);
            arh = m.GetComponent<ARHSeeker>();
            baseLoft = loft(arh);
            getReturn = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>),arh,
                AccessTools.Method(typeof(ARHSeeker),"GetRadarReturn"));
        }

        internal void Begin(Missile m)
        {
            if (motors == null) Bind(m);
            Unsubscribe();
            owner=m;
            initialized=true;
            current=-1; elapsed=0; coastAt=-1; complete=sprint=false;
            subject=m.targetID;
            state.Reset();
            ProxyLive=hasCourse=Inertial=false;
            memory=default;memoryVelocity=Vector3.zero;
            m.SetProxyFuse(null,null);
            Locked(arh)=false; Signal(arh)=loft(arh)=LoftScale=0;
            velocity(arh)=acceleration(arh)=reportVelocity=fixVelocity=Vector3.zero;
            Watch();
            float range=state.Linked(Time.timeSinceLevelLoad) ? (packet-m.GlobalPosition()).magnitude : 0;
            state.StartArc(range,terminal(arh));
            // Do not let an invalid designation inherit Initialize's shared position.
            if (!(range>0)) Straight(m);
        }

        void Unsubscribe()
        {
            if (report!=null) report.OnSpotted-=OnReport;
            report=null;
        }
        void OnDisable()
        {
            Unsubscribe();
            initialized=false;
            owner=null;
        }
        void Watch()
        {
            TrackingInfo next=null;
            if (owner.targetID.IsValid && owner.NetworkHQ!=null)
                owner.NetworkHQ.trackingDatabase.TryGetValue(owner.targetID,out next);
            if (ReferenceEquals(next,report)) return;
            Unsubscribe();
            state.DropLink();
            reportVelocity=Vector3.zero;
            report=next;
            if (report==null) return;
            report.OnSpotted+=OnReport;
            // A replacement entry may already carry a new sighting by the
            // time this listener moves. OnReport checks its identity and timestamp.
            OnReport();
        }
        void OnReport()
        {
            if (!owner || !owner.LocalSim || owner.disabled || report==null ||
                report.id!=subject || subject!=owner.targetID) return;
            float stamp=report.lastSpottedTime, previous=state.Packet;
            if (!state.Receive(Time.timeSinceLevelLoad,stamp)) return;
            // UpdateInfo publishes both fields before OnSpotted. GetPosition may
            // update the shared coordinate without a new report. Never poll it.
            var point=report.lastKnownPosition;
            float period=stamp-previous;
            if (previous>=0 && period>=.1f && period<AamState.ReportLife)
                reportVelocity=(Vector3)(point-packet)/period;
            else if (previous<0 || period>=AamState.ReportLife)
                reportVelocity=Vector3.zero;
            packet=point;
        }
        bool Valid(Missile m)
        {
            Unit t=Target(arh);
            return initialized && t && !t.disabled && m.targetID.IsValid && subject==m.targetID &&
                t.persistentID==subject;
        }
        bool Blocked => Jammed(arh) || Jam(arh)>Tolerance(arh);
        void Mode(Missile m,Missile.SeekerMode mode)
        {
            if (m.seekerMode!=mode) m.NetworkseekerMode=mode;
        }
        void Unlock(Missile m)
        {
            state.LoseLock();
            Locked(arh)=false;
            Signal(arh)=0;
            Mode(m,state.Searching ? Missile.SeekerMode.activeSearch : Missile.SeekerMode.passive);
            if (ProxyLive) m.SetProxyFuse(null,null);
            ProxyLive=false;
        }
        void Straight(Missile m)
        {
            hasCourse=Inertial=false;
            loft(arh)=LoftScale=0;
            velocity(arh)=acceleration(arh)=Vector3.zero;
            // A turning nose is not a fixed course. With no usable point,
            // neutralize the game's steering error against current motion.
            var travel=m.rb ? m.rb.linearVelocity : Vector3.zero;
            known(arh)=m.GlobalPosition()+(travel.sqrMagnitude>1f ? travel.normalized : m.transform.forward)*10000f;
            distance(arh)=0;
            m.SetAimpoint(known(arh),Vector3.zero);
        }

        internal bool Before(Missile m,int stage,out AamFlight closing)
        {
            if (motors==null) Bind(m);
            bool active=m.seekerMode==Missile.SeekerMode.activeLock;
            if (m.LocalSim)
            {
                bool valid=Valid(m);
                if (valid) Watch();
                if (!valid || Blocked || (state.Locked && !state.Live(Time.timeSinceLevelLoad)))
                    Unlock(m);
                active=valid && !Blocked && active && Locked(arh) && state.Live(Time.timeSinceLevelLoad);
            }
            return Advance(motors,stage,m.timeSinceSpawn,Time.deltaTime,active,out closing);
        }

        internal void Track(Missile m,ARHSeeker s)
        {
            if (!Valid(m)) { Unlock(m); Straight(m); return; }
            float now=Time.timeSinceLevelLoad;
            GlobalPosition origin=m.GlobalPosition();
            // Vanilla advances knownPos once after DatalinkMode but not after
            // TerminalMode. Feed each branch the same absolute-time snapshot.
            bool linkBranch=!Locked(s);
            if (Blocked) Unlock(m);
            bool linked=state.Linked(now);
            var cue=linked ? packet+bias(s)+reportVelocity*(now-state.Packet) : origin;
            Vector3 delta=cue-origin;
            linked=linked && Vector3.Angle(m.transform.forward,delta)<=angle(s);
            bool held=state.Hold(now,persistence(s));
            if (linked && state.Remember(now,state.Packet))
            {
                memory=packet+bias(s);
                memoryVelocity=reportVelocity;
            }
            // Coast on a copy of a legitimate observation. No target transform
            // or HQ.GetPosition call can refresh this estimate.
            bool recalled=state.Recall(now);
            var estimate=recalled ? memory+memoryVelocity*(now-state.Memory) : origin;
            if (recalled) distance(s)=(estimate-origin).magnitude;
            if (!state.Searching && recalled && distance(s)<=terminal(s)) state.Search();
            if (state.Searching && !Blocked && recalled && state.Due(now,attempt(s)))
            {
                float previous=attempt(s);
                float result=getReturn();
                if (attempt(s)>previous)
                {
                    Signal(s)=result;
                    bool positive=!Blocked && result>Parameters(s).minSignal;
                    if (state.Observe(attempt(s),positive,delay(s)))
                    {
                        // This is the only target-coordinate read in this controller.
                        // The game's own radar must have accepted a new observation.
                        Unit t=Target(s);
                        fix=t.GlobalPosition();
                        fixVelocity=t.rb ? t.rb.linearVelocity : Vector3.zero;
                        if(state.Remember(now,state.Fix))
                        {
                            memory=fix;
                            memoryVelocity=fixVelocity;
                            estimate=fix;
                        }
                        if (!credited(s) && t is Aircraft a)
                        {
                            a.RecordDamage(m.ownerID,.001f);
                            credited(s)=true;
                        }
                        held=true;
                    }
                }
            }
            bool own=state.Live(now) && !Blocked;
            Locked(s)=own;
            Mode(m,own ? Missile.SeekerMode.activeLock : state.Searching ?
                Missile.SeekerMode.activeSearch : Missile.SeekerMode.passive);
            bool useFix=own || (held && state.Fix>=state.Memory);
            bool useLink=!useFix && linked && state.Packet>=state.Memory;
            Inertial=!useFix&&!useLink&&recalled;
            var point=useFix ? fix+fixVelocity*(now-state.Fix) : useLink ? cue : estimate;
            Vector3 speed=useFix ? fixVelocity : useLink ? reportVelocity : memoryVelocity;
            // Never chase a prediction behind a passing missile. The original
            // target is still eligible for the game's normal radar scans.
            if (!recalled || (!own && Vector3.Dot(point-origin,m.rb.linearVelocity)<=0f))
            {
                state.Arc(0,terminal(s),ReferenceRange,0,false);
                Straight(m);
                return;
            }
            float d=(point-origin).magnitude;
            hasCourse=true;
            velocity(s)=speed;
            acceleration(s)=Vector3.zero;
            known(s)=linkBranch ? point-speed*Time.fixedDeltaTime : point;
            distance(s)=d;
            // Match ARHSeeker.SlowChecks on the accepted snapshot. Blend the
            // native first-three-second speed assumption into its normal clock.
            float along=Vector3.Dot(((Vector3)(point-origin)).normalized,m.rb.linearVelocity);
            float clock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3f,Durations[0]+Durations[1],m.timeSinceSpawn));
            timeLeft(s)=d/Mathf.Max(10,Mathf.Lerp(top(s),along,clock));
            float deployment=Mathf.Clamp01(area(m)/Mathf.Max(.001f,m.GetFinArea()));
            LoftScale=state.Arc(d,terminal(s),ReferenceRange,deployment,useLink);
            loft(s)=baseLoft*LoftScale;
        }

        internal void AfterSeek(Missile m)
        {
            if (!initialized) return;
            // Native Seek has already used the weighted loft. Do not let the
            // periodic SlowChecks read a newer map position as a new report.
            loft(arh)=0;
            if (!Valid(m))
            {
                Unlock(m);
                if (m.targetID.IsValid) m.SetTarget(null);
                Unsubscribe();
                Straight(m);
                return;
            }
            bool permit=armed(arh) && !Blocked && Locked(arh) && state.Live(Time.timeSinceLevelLoad)
                        && m.seekerMode==Missile.SeekerMode.activeLock;
            if (permit==ProxyLive) return;
            if (permit)
            {
                Unit target=Target(arh);
                var part=target.GetRandomPart();
                m.SetProxyFuse(part!=null ? part : target.transform,target.rb);
            }
            else m.SetProxyFuse(null,null);
            ProxyLive=permit;
        }

        internal bool Advance(Array phases, int stage, float age, float step, bool live, out AamFlight closing)
        {
            closing = null;
            if (stage >= Durations.Length) return true;
            if (stage == 2 && !sprint)
            {
                if (coastAt < 0) coastAt = age;
                // Reserve cannot fire on a timer, stale link or jamming alone.
                if (!CanSprint(age - coastAt, live)) return false;
                sprint = true;
            }
            if (stage != current)
            {
                current = stage;
                complete = false;
                elapsed = 0;
                StartStage(phases, stage);
            }
            // Vanilla advances to the next stage one tick after burnout.
            if (complete) return true;
            if (step > 0 && LastStep(elapsed, Durations[stage], step))
            {
                PrepareEnd(phases.GetValue(stage), stage, step, Durations[stage] - elapsed);
                closing = this;
            }
            elapsed += step;
            return true;
        }

        internal void End(Missile m)
        {
            EndEffects(motors.GetValue(current));
            m.rb.mass = Settle(motors);
        }

        internal float Settle(Array phases)
        {
            complete = true;
            return EndStage(phases.GetValue(current), current);
        }

        internal static bool CanSprint(float coastAge, bool ownLock) => coastAge >= .35f && ownLock;
        internal static bool LastStep(float elapsed, float duration, float dt) => elapsed + dt >= duration - .0001f;


    }
}
