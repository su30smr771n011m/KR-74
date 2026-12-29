using System;

namespace KR74.Aam30
{
    // Pure bookkeeping for the game events. Time is Time.timeSinceLevelLoad.
    // The unit position is intentionally unavailable here.
    internal sealed class AamState
    {
        internal const float ReportLife = 4f;     // TrackingInfo.Observed
        internal const float ScanInterval = .5f; // ARHSeeker.GetRadarReturn
        internal const float None = -1000f;
        internal float Packet { get; private set; } = None;
        // Timestamp of the most recent position actually accepted from either
        // instrument. An estimate never counts as a new packet or radar fix.
        internal float Memory { get; private set; } = None;
        internal bool Recall(float now) => Memory>=0 && Memory<=now;
        // A legitimate pre-release observation can have aged out of the HQ
        // window during the rail delay. Seed memory without renewing the link.
        internal bool SeedLaunch(float now,float stamp)
        {
            if(launched || Memory>=0 || !(stamp>=0 && stamp<=now))return false;
            Memory=stamp;
            return true;
        }
        internal bool Remember(float now,float stamp)
        {
            if(!(stamp>=0 && stamp<=now && stamp>Memory))return false;
            if(!((stamp==Packet && Linked(now)) || (stamp==Fix && Live(now))))return false;
            Memory=stamp;
            return true;
        }
        internal float Scan { get; private set; } = None;
        internal float Fix { get; private set; } = None;
        internal bool Locked { get; private set; }
        internal bool Searching { get; private set; }
        internal bool ArcFinished { get; private set; }
        internal int Scans { get; private set; }
        internal float LaunchRange { get; private set; }
        float pending = None;
        bool launched;

        internal void Reset()
        {
            Packet = Scan = Fix = Memory = pending = None;
            Searching = Locked = ArcFinished = launched = false;
            remaining = LaunchRange = 0;
            Scans = 0;
        }

        static bool Fresh(float now,float stamp,float life) =>
            stamp >= 0 && stamp <= now && now - stamp < life;

        internal bool Receive(float now,float stamp)
        {
            if (!Fresh(now,stamp,ReportLife) || !(stamp > Packet) || stamp <= Memory) return false;
            Packet = stamp;
            return true;
        }
        internal bool Linked(float now) => Fresh(now,Packet,ReportLife);
        internal bool Hold(float now,float grace) => Fresh(now,Fix,grace);
        internal bool Live(float now) => Locked && Fresh(now,Fix,.75f);
        internal void DropLink() { Packet = None; }
        internal void LoseLock() { Locked=false; pending=None; }

        internal void StartArc(float range,float terminal)
        {
            if (launched) return;
            launched = true;
            remaining = LaunchRange = range;
            ArcFinished = !(range > terminal) || float.IsInfinity(range);
        }

        internal void Search()
        {
            Searching = ArcFinished = true;
        }

        internal bool Due(float now,float gameAttempt) =>
            Searching && now - Scan >= ScanInterval && now - gameAttempt >= ScanInterval;

        // A cached GetRadarReturn value cannot count as a new observation.
        internal bool Observe(float stamp,bool positive,float delay)
        {
            if (!Searching || !(stamp >= 0) || !(stamp > Scan) || stamp - Scan < ScanInterval)
                return false;
            if (stamp-Scan > .75f) LoseLock();
            Scan=stamp;
            Scans++;
            if (!positive) { LoseLock(); return false; }
            if (pending < 0) pending=stamp;
            if (stamp-pending < delay) return false;
            Fix=stamp;
            Locked=true;
            return true;
        }

        static float Ease(float x)
        {
            x=Math.Min(1f,Math.Max(0f,x));
            return x*x*(3f-2f*x);
        }

        // Feed the Scythe's Seek input only while carrying a current report.
        // The envelope can recede as the contact closes, but it never grows
        // again when a noisy packet arrives or the contact turns away.
        float remaining;
        internal float Arc(float distance,float terminal,float reference,float deploy,bool guided)
        {
            if (!launched || ArcFinished) return 0;
            if (!guided || !(distance>terminal))
            {
                ArcFinished=true;
                return 0;
            }
            remaining=Math.Min(remaining,distance);
            float span=Math.Max(1,reference-terminal);
            return Ease((remaining-terminal)/span)*Ease(deploy);
        }
    }
}
