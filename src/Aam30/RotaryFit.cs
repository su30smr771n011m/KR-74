using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    // AAM2x8 is shared by the Alkyon's two bays. Modify only the cloned
    // end plates and seats. The axle and the displayed missiles keep their size.
    public sealed class RotaryFit : MonoBehaviour
    {
        [SerializeField] MountedMissile[] seats;
        const float radial=.82f;
        internal static bool Configure(Transform mount,MountedMissile[] rounds)
        {
            var drum=mount.Find("rack1");
            var axle=mount.Find("axle1");
            var rotor=AccessTools.Field(typeof(MountedMissile),"rotaryTransform");
            var step=AccessTools.Field(typeof(MountedMissile),"rotaryDegrees");
            var wait=AccessTools.Field(typeof(MountedMissile),"rotaryDelay");
            var rotate=AccessTools.Field(typeof(MountedMissile),"rotarySpeed");
            var delay=AccessTools.Field(typeof(MountedMissile),"railDelay");
            if(!drum || !axle || rounds.Length!=8 || rotate==null || delay==null ||
               Vector3.Distance(drum.localPosition,axle.localPosition)>.001f ||
               Vector3.Distance(drum.localScale,new Vector3(1,1,1.5f))>.001f ||
               Quaternion.Angle(drum.localRotation,Quaternion.identity)>.1f)return false;
            var ordered=rounds.OrderBy(r=>r.priority).ToArray();
            for(int i=0;i<ordered.Length;i++)
            {
                var m=ordered[i];
                if(m.priority!=i || m.transform.parent!=drum ||
                   (Transform)rotor.GetValue(m)!=drum || Mathf.Abs((float)step.GetValue(m)+45f)>.001f ||
                   Mathf.Abs((float)wait.GetValue(m)-.15f)>.001f)return false;
            }
            drum.localScale=Vector3.Scale(drum.localScale,new Vector3(radial,radial,1));
            foreach(var m in ordered)
            {
                m.transform.localScale=Vector3.Scale(m.transform.localScale,new Vector3(1/radial,1/radial,1));
                delay.SetValue(m,.065f);
                // Leave enough time for the native 0.25 m ejection, then turn
                // the next occupied seat to the bottom before the next release.
                rotate.SetValue(m,750f);
            }
            drum.gameObject.AddComponent<RotaryFit>().seats=ordered;
            return true;
        }

        internal static void Install(Harmony harmony)
        {
            var after=new HarmonyMethod(typeof(RotaryFit),nameof(Realign));
            harmony.Patch(AccessTools.Method(typeof(WeaponStation),"SetAmmoLevel"),postfix:after);
            harmony.Patch(AccessTools.Method(typeof(WeaponStation),"Rearm"),postfix:after);
        }

        // Rearm resets every loaded rotor to identity, even on a partial
        // refill. SetAmmoLevel can also skip a number of seats at spawn.
        // Read each drum independently when both bays share a single station.
        static void Realign(WeaponStation __instance)
        {
            if(!__instance.WeaponInfo || __instance.WeaponInfo.shortName!="AAM-30")return;
            foreach(var m in __instance.Weapons)
            {
                if(!m || m.priority!=0 || !m.transform.parent ||
                   !m.transform.parent.TryGetComponent<RotaryFit>(out var drum))continue;
                drum.transform.localRotation=Quaternion.Euler(0f,0f,NextAngle(drum.seats));
            }
        }

        internal static float NextAngle(MountedMissile[] ordered)
        {
            for(int i=0;i<ordered.Length;i++)
                if(ordered[i]?.GetAmmoLoaded()>0)return -45f*i;
            return 0f;
        }
    }
}
