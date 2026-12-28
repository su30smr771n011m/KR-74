using HarmonyLib;using UnityEngine;
namespace KR74 {
/// While a computer pilot taxies the KR-74, her tyres press on grass and sand as lightly as the KR-67's do. The game's pilot cuts corners over soft ground at some bases (Agrapol, Heartland): the KR-67 rolls
/// through, the KR-74 with her weight sank in and broke a leg (2026-12-26). Paved ground is not touched, and neither is a player: who drives her onto the grass digs in as before (flight note 18).
/// Slowing the computer pilot down in front of corners was tried first: it kept to the pavement better, but where the way itself crosses sand the slow jet got stuck.
static class Taxi {
 const float Lighter=1.8f;     // weight of the KR-74 against the KR-67's, both on the same tyres
 static AccessTools.FieldRef<LandingGear,float> area;
 public static void Hook(Harmony h){area=AccessTools.FieldRefAccess<LandingGear,float>("contactArea");
  h.Patch(AccessTools.Method(typeof(AIPilotTaxiState),"EnterState"),postfix:new HarmonyMethod(typeof(Taxi),nameof(On)));
  h.Patch(AccessTools.Method(typeof(AIPilotTaxiState),"LeaveState"),postfix:new HarmonyMethod(typeof(Taxi),nameof(Off)));}
 static void On(Aircraft ___aircraft)=>Set(___aircraft,Lighter);
 static void Off(Aircraft ___aircraft)=>Set(___aircraft,1);
 static void Set(Aircraft a,float k){
  if(!a||a.definition!=Plugin.Definition)return;
  var own=Plugin.Definition.unitPrefab.GetComponentsInChildren<LandingGear>(true);
  foreach(var g in a.GetComponentsInChildren<LandingGear>(true))foreach(var o in own)if(o.name==g.name)area(g)=area(o)*k;}
}}
