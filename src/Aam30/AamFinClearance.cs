using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    // Requests still come from the installed seeker. Only delay the game's
    // RPC while it could animate an opening blade into the Ifrit belly.
    public sealed class AamFinClearance : MonoBehaviour
    {
        [SerializeField] Missile round;
        bool pending, issued, internalBay,classified;
        float floor;
        static readonly AccessTools.FieldRef<Missile,float> area =
            AccessTools.FieldRefAccess<Missile,float>("currentFinArea");
        static readonly AccessTools.FieldRef<MountedMissile,MountedMissile.RailDirection> direction =
            AccessTools.FieldRefAccess<MountedMissile,MountedMissile.RailDirection>("railDirection");
        static readonly AccessTools.FieldRef<MountedMissile,BayDoor[]> mountDoors =
            AccessTools.FieldRefAccess<MountedMissile,BayDoor[]>("bayDoors");
        static readonly AccessTools.FieldRef<Missile.FoldingFin,Transform> blade =
            AccessTools.FieldRefAccess<Missile.FoldingFin,Transform>("fin");
        static readonly AccessTools.FieldRef<Missile.FoldingFin,Vector3> fold =
            AccessTools.FieldRefAccess<Missile.FoldingFin,Vector3>("foldAngle");
        static readonly AccessTools.FieldRef<Missile.FoldingFin,float> amount =
            AccessTools.FieldRefAccess<Missile.FoldingFin,float>("deployedAmount");

        // A forward rail inside a hinged pod still needs folded fins. The
        // same test runs on the mounted model and at the projectile handoff.
        internal static bool Forward(MountedMissile mount) =>
            direction(mount)==MountedMissile.RailDirection.Forward && (mountDoors(mount)?.Length??0)==0;

        // Both spawn methods call StartMissile. SpawnMissileEncyclopedia
        // leaves the owner ID unset. A remote launch can have a valid ID
        // before its aircraft has resolved on that observer.
        internal static bool DisplayOnly(bool browser, PersistentID ownerId, bool ownerResolved) =>
            browser || (!ownerResolved && ownerId.NotValid);

        internal static void Attach(Missile missile,int count)
        {
            if(count!=8) throw new System.InvalidOperationException("Unexpected AAM-30 rig");
            missile.gameObject.AddComponent<AamFinClearance>().round=missile;
        }

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(Missile),"StartMissile"),
                postfix:new HarmonyMethod(typeof(AamFinClearance),nameof(Spawn)));
            h.Patch(AccessTools.Method(typeof(Missile),"SetTangible"),
                postfix:new HarmonyMethod(typeof(AamFinClearance),nameof(MatchLayer)));
            h.Patch(AccessTools.Method(typeof(Missile),"DeployFins"),
                prefix:new HarmonyMethod(typeof(AamFinClearance),nameof(Allow)),
                postfix:new HarmonyMethod(typeof(AamFinClearance),nameof(After)));
        }

        // Awake and the clearance transition retag the projectile root only.
        // Preserve the native camera mask for all eight moving renderers.
        static void MatchLayer(Missile __instance,Missile.FoldingFin[] ___foldingFins)
        {
            if(___foldingFins==null || ___foldingFins.Length!=8 ||
               !__instance.TryGetComponent<AamFinClearance>(out _))return;
            int layer=__instance.gameObject.layer;
            foreach(var fin in ___foldingFins)blade(fin).gameObject.layer=layer;
        }

        static bool FromForwardRail(Missile missile)
        {
            if(!missile.owner) return false;
            var pos=missile.transform.position;
            // Complex physics detaches AeroParts from the aircraft hierarchy.
            // Stations retain the actual rail objects, including empty ones.
            foreach(var station in missile.owner.weaponStations)
            {
                if(station.WeaponInfo!=missile.GetWeaponInfo()) continue;
                foreach(var weapon in station.Weapons)
                    if(weapon is MountedMissile mount && mount && Forward(mount) &&
                       (mount.transform.position-pos).sqrMagnitude<.35f*.35f)return true;
            }
            return false;
        }

        // MountedMissile.RailLaunch spawns exactly at the rail tip before
        // hiding its mounted renderer. Clients may already have hidden it.
        // Match that origin once, including inactive rounds. Exposed forward guides
        // require deployed blades on both sides of the renderer handoff.
        static void Spawn(Missile __instance,Missile.FoldingFin[] ___foldingFins)
        {
            if(!__instance.TryGetComponent<AamFinClearance>(out var gate))return;
            gate.CheckBay();
            bool display=DisplayOnly(GameManager.gameState==GameState.Encyclopedia,
                                     __instance.ownerID,__instance.owner);
            bool open=display || (!gate.internalBay && FromForwardRail(__instance));
            foreach(var fin in ___foldingFins)
            {
                amount(fin)=open ? 1f : 0f;
                blade(fin).localRotation=open ? Quaternion.identity : Quaternion.Euler(fold(fin));
            }
            // Allow the normal one-shot deployment RPC even on open rails.
            // A correctly resolved observer has amount=1 and stays open.
            // An observer missing the aircraft then gets the native event too.
            gate.issued=display;
            if(open)area(__instance)=__instance.GetFinArea();
        }

        static bool Allow(Missile __instance,out bool __state)
        {
            __state=false;
            if(!__instance.TryGetComponent<AamFinClearance>(out var gate)) return true;
            if(!__instance.IsServer || gate.issued || __instance.disabled) return false;
            if(!gate.Free()){gate.pending=true;return false;}
            gate.issued=__state=true;
            return true;
        }

        static void After(Missile __instance,bool __state)
        {
            // The game's observer RPC animates pilots and clients. A dedicated
            // server has no local observer to drive the corresponding area lerp.
            if(__state && !__instance.IsClient) area(__instance)=__instance.GetFinArea();
        }

        void FixedUpdate()
        {
            if(issued || !round || round.disabled || !round.IsServer) return;
            CheckBay();
            // Native ARH.Seek returns before DeployFins for an undesignated
            // release. The donor's clearance timeout is the fallback in that case.
            if(!pending && (round.timeSinceSpawn<1.5f || !round.targetID.NotValid)) return;
            if(Free()) round.DeployFins();
        }

        void CheckBay()
        {
            if(classified || !round.owner || !round.owner.definition) return;
            classified=true;
            // KR-74: everything that leaves one of its launchers or pods. The doors of the big bays hang lower than those of the pods.
            if(round.owner.definition.jsonKey=="KR74") {
                internalBay=Rack.Holds(round.owner,round.GetWeaponInfo(),transform.position);
                float side=Mathf.Abs(round.owner.transform.InverseTransformPoint(transform.position).x);
                floor=side<1.5f ? -1.954f : -1.502f;
                return;
            }
            internalBay=round.owner.definition.jsonKey=="Multirole1" &&
                Mathf.Abs(round.owner.transform.InverseTransformPoint(transform.position).x)<.75f;
        }

        bool Free()
        {
            CheckBay();
            if(!internalBay || !round.owner) return true;
            Matrix4x4 local=round.owner.transform.worldToLocalMatrix*transform.localToWorldMatrix;
            if(floor<0) return local.m13+Reach(local.m10,local.m11,local.m12)<floor || (local.GetPosition().sqrMagnitude>900f);
            return Outside(local.m13,Reach(local.m10,local.m11,local.m12),
                           local.m23,Reach(local.m20,local.m21,local.m22));
        }

        // Union of all hinge angles. Axes are in the moving owner's frame.
        // Both main door sweeps are contained above -1.411 and inside the
        // longitudinal planes. Never treat forward speed alone as separation.
        internal static float Reach(float x,float y,float z) =>
            .24f*(System.Math.Abs(x)+System.Math.Abs(y))+1.82f*System.Math.Abs(z);
        internal static bool Outside(float y,float extentY,float z,float extentZ) =>
            y+extentY< -1.44f || z-extentZ>3.60f || z+extentZ< -4.60f;
    }
}
