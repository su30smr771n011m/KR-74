using System;using System.Collections.Generic;using System.Reflection;using System.Runtime.CompilerServices;using HarmonyLib;using NuclearOption.Jobs;using UnityEngine;
namespace KR74 {
/// The infrared search in the ball ahead of the canopy. Wanted: 20 km against a stealth jet head-on without burner, 40 to 50 km on burner.
/// It is one more of the game's own sensors (TargetDetector, like the cameras every aircraft has): the same rhythm, the same free line of sight against terrain and
/// buildings, the same report to the whole side. Only the question "is it near enough" is new. The cameras ask how large the target is, this one how hot.
/// It sends nothing out, so the target gets no warning, and jamming does not touch it.
public sealed class Irst:TargetDetector {
 // metres, degrees, seconds. The heat is the game's own (JetNozzle, Afterburner), a KR-67 has 4 at idle, 11.6 at full dry power and 4.8 more from its burners
 public float every=2,side=60,up=60,down=15;                              // what the ball sees. Below 15 degrees the nose is in the way
 public float scale=20000,cap=50000;                                      // range against a signal of 1, and never more than cap
 public float skin=.237f,ahead=.0658f,behind=.1342f,burnerAhead=.625f,burnerBehind=.144f;      // signal = warm skin + engine heat + burner heat, "behind" is what comes on top when it is seen from behind
 public float lowFrom=2,lowTo=8,lowShare=.5f;                             // against warm ground: from 2 degrees below the horizon the range falls, from 8 on it is half
 const float ClosedFrom=.85f;public float closedPath=500;                             // the game's weather from .85 on is a closed cloud layer. More than 500 m of it in between and nothing comes through
 static readonly FieldInfo Burners=typeof(JetNozzle).GetField("afterburners",BindingFlags.Instance|BindingFlags.NonPublic);
 static readonly Type Burner=Burners.FieldType.GetElementType();
 static readonly FieldInfo Lit=Burner.GetField("afterburnerAmount",BindingFlags.Instance|BindingFlags.NonPublic),Hot=Burner.GetField("IRIntensity",BindingFlags.Instance|BindingFlags.NonPublic);
 static readonly ConditionalWeakTable<IRSource,Array> nozzles=new ConditionalWeakTable<IRSource,Array>();
 static readonly Array None=Array.CreateInstance(Burner,0);
 protected override void Awake(){Graft.Set(this,"checkInterval",every);Graft.Set(this,"alertCheckInterval",every);base.Awake();}
 protected override void TargetDetector_OnApplyDamage(UnitPart.OnApplyDamage e){if(e.detached||e.hitPoints<=0)DisableTargetDetector();}
 /// every nozzle of every aircraft makes its heat source once. From then on it is known which burners belong to it
 public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(typeof(JetNozzle),"CreateIRSource"),postfix:new HarmonyMethod(typeof(Irst),nameof(Made)));
 static void Made(JetNozzle __instance){var s=Graft.Get<IRSource>(__instance,"irSource");if(s!=null){nozzles.Remove(s);nozzles.Add(s,(Array)Burners.GetValue(__instance)??None);}}
 static Array Of(IRSource s){var n=s.transform?s.transform.GetComponentInParent<JetNozzle>():null;return n?(Array)Burners.GetValue(n)??None:None;}
 /// how brightly it shines towards the viewer. toViewer = direction from the target to the ball
 public float Signal(Aircraft a,Vector3 toViewer){
  float dry=0,fire=0;var list=Graft.Get<List<IRSource>>(a,"IRSources");if(list==null)return 0;
  for(int i=0;i<list.Count;i++){var s=list[i];if(s==null||s.flare)continue;float f=0;foreach(var b in nozzles.GetValue(s,Of))f+=(float)Lit.GetValue(b)*(float)Hot.GetValue(b);f=Mathf.Min(f,s.intensity);fire+=f;dry+=s.intensity-f;}
  float t=(1-Vector3.Dot(a.transform.forward,toViewer))/2;
  return skin*Mathf.Clamp01(a.speed/200)+(ahead+behind*t)*dry+(burnerAhead+burnerBehind*t)*fire;}
 /// up to how many metres the ball finds it along this way, 0 = it does not look there
 public float Reach(Aircraft a,Vector3 way){
  way.Normalize();var to=attachedUnit.transform.InverseTransformDirection(way);
  if(Mathf.Abs(Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg)>side)return 0;
  float high=Mathf.Asin(Mathf.Clamp(to.y,-1,1))*Mathf.Rad2Deg;if(high>up||high<-down)return 0;
  float under=-Mathf.Asin(Mathf.Clamp(way.y,-1,1))*Mathf.Rad2Deg;
  return Mathf.Min(cap,scale*Mathf.Sqrt(Mathf.Max(0,Signal(a,-way)))*Mathf.Lerp(1,lowShare,Mathf.InverseLerp(lowFrom,lowTo,under)));}
 /// metres of closed cloud between two heights that are so far apart
 internal static float Cloud(float from,float to,float far){
  var sky=NetworkSceneSingleton<LevelInfo>.i;if(!sky||sky.conditions<ClosedFrom)return 0;
  float floor=sky.cloudHeight-250,roof=floor+sky.GetVolumetricCloudWeather().thickness,lo=Mathf.Min(from,to),hi=Mathf.Max(from,to);
  if(hi-lo<1)return lo>floor&&lo<roof?far:0;
  return far*Mathf.Max(0,Mathf.Min(hi,roof)-Mathf.Max(lo,floor))/(hi-lo);}
 protected override void TargetSearch(){
  var own=attachedUnit.NetworkHQ;var eye=scanner.position;float height=eye.ToGlobalPosition().y;var ask=DetectorManager.GetLoSRequests();
  foreach(var a in UnitRegistry.allAircraft){
   if(!a||a.disabled||a==attachedUnit||a.NetworkHQ==own)continue;
   var way=a.transform.position-eye;float far=way.magnitude;
   if(far>cap||far<1||far>Reach(a,way)||Cloud(height,height+way.y,far)>closedPath)continue;
   ask.Add(new DetectionRequest(this,a,null,0,0));}}
}
}
