using HarmonyLib;using UnityEngine;using Obj=UnityEngine.Object;
namespace KR74{
 /// A wing tip pod that is torn off takes its share of the electric store along and stops jamming. In the game a lost part keeps its jammer working for the jet until the wreck is cleared away.
 sealed class PodStore:MonoBehaviour{
  static AccessTools.FieldRef<RadarJammer,float> now;UnitPart part;Aircraft jet;RadarJammer jammer;
  public static void Hook(Harmony h){now=AccessTools.FieldRefAccess<RadarJammer,float>("jamIntensityPrev");h.Patch(AccessTools.DeclaredMethod(typeof(RadarJammer),"AttachToUnit"),postfix:new HarmonyMethod(typeof(PodStore),nameof(On)));}
  static void On(RadarJammer __instance,Aircraft aircraft){
   if(!__instance.name.StartsWith("KR74_tip_ew")||__instance.GetComponent<PodStore>())return;var s=__instance.gameObject.AddComponent<PodStore>();s.jammer=__instance;s.jet=aircraft;s.part=__instance.GetComponentInParent<UnitPart>();}
  void FixedUpdate(){
   if(part&&!part.IsDetached())return;if(jammer){if(jet)jet.AddECMIntensity(-now(jammer));now(jammer)=0;Obj.Destroy(jammer);}
   var w=GetComponent<JammingPod>();if(w)w.enabled=false;Obj.Destroy(this);}
 }
}
