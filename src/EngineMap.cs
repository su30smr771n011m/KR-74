using System;using HarmonyLib;using Newtonsoft.Json.Linq;using UnityEngine;
namespace KR74 {
 /// Thrust of the KR-74 over speed and height, the curves that were approved on 2026-12-25. It takes the place of the game's one speed limit (Turbojet.maxSpeed) and its flameout height (Turbojet.minDensity).
 /// Below Mach 1 and up to 16 km the jet has exactly the thrust the game gives it. Sits on the KR-74's own nozzles, all other jets have none.
 sealed class EngineMap:MonoBehaviour {
  static readonly AccessTools.FieldRef<Turbojet,float> Max=AccessTools.FieldRefAccess<Turbojet,float>("maxThrust");static readonly AccessTools.FieldRef<Turbojet,AnimationCurve> Curve=AccessTools.FieldRefAccess<Turbojet,AnimationCurve>("altitudeThrust");
  static readonly AccessTools.FieldRef<object,float> Force=AccessTools.FieldRefAccess<float>(AccessTools.Inner(typeof(JetNozzle),"Afterburner"),"thrust");
  static float intakeFrom,intakeLoss,dryFrom,dryLoss,top,dryFade,burnerFade,ramFrom,ramOver;
  static readonly AccessTools.FieldRef<object,float> Share=Of("afterburnerAmount"),Smooth=Of("smoothing"),From=Of("throttleStart"),To=Of("throttleEnd");static AccessTools.FieldRef<object,float> Of(string n)=>AccessTools.FieldRefAccess<float>(AccessTools.Inner(typeof(JetNozzle),"Afterburner"),n);
  object flame;float dry,burner,smooth;
  static float S(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
  public static void Read(JToken q){float F(string n)=>(float)q[n];intakeFrom=F("intake_from_mach");intakeLoss=F("intake_loss");dryFrom=F("dry_from_mach");dryLoss=F("dry_loss");top=F("fade_from_height");dryFade=F("dry_fade");burnerFade=F("burner_fade");ramFrom=F("burner_ram_from_mach");ramOver=F("burner_ram_over_mach");}
  /// share: what stays of the dry thrust the game worked out. field: the value the game's afterburner needs so that dry and burner together give the approved total.
  public static void Map(float mach,float height,float density,float alt,float dry,float burner,out float share,out float field){
   float over=Mathf.Max(mach-intakeFrom,0),far=Mathf.Max(mach-dryFrom,0),intake=Mathf.Max(1-intakeLoss*over*over,0),lo=Mathf.Clamp(density,.4f,1);
   share=intake/(1+dryLoss*far*far)*(1-S((height-top)/dryFade));
   float w=lo+(Mathf.Max(alt,lo)-lo)*S((mach-ramFrom)/ramOver),total=(dry*alt+burner*w)*intake*(1-S((height-top)/burnerFade));
   field=Mathf.Max(total-dry*alt*share,0)/lo;}
  static void Before(JetNozzle __instance,ref float thrustAmount,float rpmRatio,float throttle,bool allowAfterburner,Turbojet ___turbojet,Aircraft ___aircraft){
   if(!__instance.TryGetComponent(out EngineMap e)||!___aircraft||!___turbojet)return;
   if(e.flame==null){e.flame=((Array)Graft.Field(typeof(JetNozzle),"afterburners").GetValue(__instance)).GetValue(0);e.dry=Max(___turbojet);e.burner=Force(e.flame);e.smooth=Smooth(e.flame);}
   float h=___turbojet.transform.position.y-Datum.LocalSeaY;
   Map(___aircraft.speed/LevelInfo.GetSpeedOfSound(h),h,___aircraft.airDensity,Curve(___turbojet).Evaluate(h),e.dry,e.burner,out float share,out float field);thrustAmount*=share;Force(e.flame)=field;
   // how much of the burner is there comes from Spool, with the same conditions the game has. The game then has nothing left to smooth
   if(___turbojet.TryGetComponent(out Spool s)){Share(e.flame)=s.Burn(allowAfterburner&&rpmRatio>.85f?Mathf.Clamp01((throttle-From(e.flame))/(To(e.flame)-From(e.flame))):0,Time.time,Time.deltaTime);Smooth(e.flame)=0;}}
  static void After(JetNozzle __instance){if(__instance.TryGetComponent(out EngineMap e)&&e.flame!=null){Force(e.flame)=e.burner;Smooth(e.flame)=e.smooth;}}      // the gauge and the loadout page read this field as the full thrust of the burner
  public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(typeof(JetNozzle),"Thrust"),prefix:new HarmonyMethod(typeof(EngineMap),nameof(Before)),finalizer:new HarmonyMethod(typeof(EngineMap),nameof(After)));
 }
}
