using System;using HarmonyLib;using UnityEngine;
namespace KR74 {
/// How the KR-74's engines answer the throttle. Big engines take their time to spool up.
/// The game moves every engine by 700 rpm a second and has the burner there within a second. This engine is slowest from idle and quick in the upper range. Idle to full dry power takes about 5 s, as long as the approved
/// sound does, and the burner catches with the thump of each engine and builds up while the howl climbs. What the engine gives when it has settled is not touched.
/// Sits on the KR-74's own engines, all other jets have none. Rpm gauge, thrust, nozzle, heat and fuel follow by themselves, they all read the engine speed and the burner's share that are stepped here.
public sealed class Spool:MonoBehaviour {
 public float slow=.10f,quick=.28f;               // upwards: share of the way from idle to full speed per second, at idle, and how much more of it at full speed
 public float fall=.35f;                          // downwards at most, as in the game
 public float settle=1f,settleTop=.4f;            // the last bit to the wanted speed is closed over this many seconds, at idle and at full speed. The game: 1 everywhere
 public float ease=.15f;                          // seconds until a change has got going
 public float lead=.5f,gap=.42f;                  // burner: seconds from the first fuel to the thump, and between the left and the right engine (as in EngineVoice)
 public float first=.3f,build=2.5f,leave=.25f;    // the share of the burner that is there with the thump, seconds until all of it is, seconds to go out
 public bool second;                              // the right engine lights after the left one
 float v,amount,since=-99;bool lit;Spool other;bool looked;
 /// What the throttle asks of the burner, 0 to 1. The engine's sound goes by this and by LightAt, so that thump and push come together.
 public float Fuel{get;private set;}
 public float LightAt{get{if(!looked){looked=true;var a=GetComponentInParent<Aircraft>();if(a)foreach(var s in a.GetComponentsInChildren<Spool>(true))if(s!=this)other=s;}
  return second&&other&&other.lit&&Mathf.Abs(other.since-since)<.1f?other.since+lead+gap:since+lead;}}
 static float S(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
 /// k, goal: 0 at idle, 1 at full speed
 public float Next(float k,float goal,float dt){
  float d=goal-k,near=Mathf.Lerp(settle,settleTop,k),want=d>0?Mathf.Min(d/near,slow+quick*Mathf.Max(k,0)):Mathf.Max(d/near,-fall);
  v+=(want-v)*(1-Mathf.Exp(-dt/ease));float n=k+v*dt;if(d>0?n>goal:n<goal){n=goal;v=0;}return n;}
 public float Burn(float fuel,float now,float dt){
  Fuel=fuel;bool on=fuel>.02f;if(on&&!lit)since=now;lit=on;float goal=0;
  if(lit){float x=now-LightAt;if(x>0)goal=Mathf.Min(fuel,first*S(x/.15f)+(1-first)*Mathf.Clamp01(x/build));}
  amount+=(goal-amount)*(1-Mathf.Exp(-dt/(goal>amount?.08f:leave)));return amount=amount<.0005f&&goal<=0?0:amount;}
 // The game's own step stays as it is for starting, for running down without fuel and for every other jet. Here it gets the finished speed and a spool rate of 0, so it leaves the speed alone and works out everything else from it.
 static void Before(Turbojet __instance,out float __state,ref float ___rpm,ref float ___spoolRate,float ___minRPM,float ___maxRPM,float ___condition,Vector2 ___throttleRemap,bool ___operable,bool ___hasFuel,float ___minDensity,Aircraft ___aircraft,ControlInputs ___controlInputs){
  __state=-1;if(!__instance.TryGetComponent(out Spool s))return;
  if(!___aircraft||___controlInputs==null||!___aircraft.Ignition||!___operable||!___hasFuel||___aircraft.airDensity<=___minDensity||___rpm<___minRPM){s.v=0;return;}
  float range=___maxRPM-___minRPM,goal=(___condition*.5f+.5f)*Mathf.Clamp01((___controlInputs.throttle-___throttleRemap.x)/(___throttleRemap.y-___throttleRemap.x));
  ___rpm=___minRPM+range*s.Next((___rpm-___minRPM)/range,goal,Time.deltaTime);__state=___spoolRate;___spoolRate=0;}
 static void After(float __state,ref float ___spoolRate){if(__state>=0)___spoolRate=__state;}
 public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(typeof(Turbojet),"FixedUpdate"),prefix:new HarmonyMethod(typeof(Spool),nameof(Before)),finalizer:new HarmonyMethod(typeof(Spool),nameof(After)));
}
}
