using System;using System.Linq;using HarmonyLib;using UnityEngine;using Obj=UnityEngine.Object;
namespace KR74 {
/// How heavy the KR-74 feels (holds turns too well at low speed, takes off without showing any angle of attack). Three things, all together behind one setting:
/// 1. wing and body lift less per degree, half way to a real jet of her size. The drag in turns goes by the angle of attack: up to 14 degrees half way to a real jet's, from 22 degrees all the way, smooth in between.
///    Slow turns need the high angles, so they cost her the most, fast ones far less. The fins keep the game's section, so she stays as steady sideways as before.
/// 2. the nozzles swing 8 instead of 15 degrees up and down while a main wheel stands on land. On a ship and in the air they have all of it.
/// 3. ailerons 25 instead of 30 degrees, flaps 15 instead of 20 when they help to roll.
/// The values are written into the prefab, so a change of the setting counts for the next KR-74 that leaves a hangar and nobody has to restart. Values: study "KR-74 flight behavior", lift of set B50, drag of B50 and B100.
public sealed class Feel:MonoBehaviour {
 // value k belongs to +k and -k times 2.8125 degrees, further out everything stays as in the game
 static readonly float[] Lift={0,.126f,.27f,.424f,.576f,.715f,.818f,.877f,.901f,.909f,.921f,.938f,.955f,.972f,.987f,.996f,.999f};
 static readonly float[] Drag={.01f,.0156f,.029f,.052f,.083f,.118f,.161f,.229f,.29f,.348f,.414f,.484f,.56f,.64f,.719f,.79f,.85f,.9f,.94f,.975f};
 const int Wing=0;const float Ground=8,Back=14,Loaded=.05f;                     // degrees; degrees per second: all of the way in half a second; share of the leg's travel that counts as standing on it
 static readonly string[] Fins={"tail_L","tail_R"};
 public bool on;
 /// The game reads the curves at 128 fixed angles when a mission starts, so these are exactly the points it looks at.
 static AnimationCurve Curve(AnimationCurve old,float[] v,bool lift){
  const float step=.04908734f;var keys=new Keyframe[128];
  for(int i=0;i<128;i++){int k=Mathf.Abs(i-64);float a=(i-64)*step,y=old.Evaluate(a);if(k<v.Length)y=lift?(k==0?0:Mathf.Sign(y)*v[k]):v[k];keys[i]=new Keyframe(a,y);}
  return new AnimationCurve(keys);}
 static int heavy;static (AeroPart part,int id)[] wings;static (ControlSurface s,float game,float mine)[] rolls;static Feel mark;
 /// Once, when the jet is built: the new section goes behind the game's own ones, nothing uses it yet.
 public static void Make(GameObject root,AircraftParameters p){
  var o=p.airfoils[Wing];heavy=p.airfoils.Length;p.airfoils=p.airfoils.Concat(new[]{new Airfoil{name="KR74_wing",liftCoef=Curve(o.liftCoef,Lift,true),dragCoef=Curve(o.dragCoef,Drag,false)}}).ToArray();
  wings=root.GetComponentsInChildren<AeroPart>(true).Select(x=>(x,Graft.Get<int>(x,"airfoil"))).Where(x=>x.Item2==Wing&&!Fins.Contains(x.x.name)).ToArray();
  rolls=root.GetComponentsInChildren<ControlSurface>(true).Select(s=>(s,Graft.Get<float>(s,"rollRange"))).Where(x=>x.Item2!=0&&(x.s.name.StartsWith("aileron")||x.s.name.StartsWith("flap"))).Select(x=>(x.s,x.Item2,Mathf.Sign(x.Item2)*(x.s.name.StartsWith("aileron")?25f:15f))).ToArray();
  if(wings.Length==0||rolls.Length!=4)throw new InvalidOperationException($"flight feel: {wings.Length} wing parts, {rolls.Length} roll surfaces");
  mark=root.AddComponent<Feel>();Apply(Plugin.Heavier.Value);}
 public static void Apply(bool yes){
  if(!mark)return;mark.on=yes;foreach(var (part,id) in wings)Graft.Set(part,"airfoil",yes?heavy:id);foreach(var (s,game,mine) in rolls)Graft.Set(s,"rollRange",yes?mine:game);}

 // nozzles, on the jet that flies
 static readonly AccessTools.FieldRef<Turbojet,Vector3> swing=AccessTools.FieldRefAccess<Turbojet,Vector3>("thrustVectoring");
 static readonly AccessTools.FieldRef<LandingGear,Collider> under=AccessTools.FieldRefAccess<LandingGear,Collider>("contactCollider");
 Turbojet[] jets;LandingGear[] mains;float full,now;Collider last;bool ship;
 // the game takes the wings, engines and legs out of the jet's own tree as soon as she flies, so they are looked up before that
 void Awake(){
  if(!on){enabled=false;return;}
  jets=GetComponentsInChildren<Turbojet>(true);mains=GetComponentsInChildren<LandingGear>(true).Where(g=>!Graft.Get<bool>(g,"steering")).ToArray();
  if(jets.Length==0||mains.Length==0){enabled=false;return;}full=now=swing(jets[0]).x;}
 void FixedUpdate(){
  bool land=false;foreach(var g in mains)if(g&&g.enabled&&g.WeightOnWheel(Loaded)&&!Ship(under(g)))land=true;
  float want=land?Ground:full;if(now==want)return;now=Mathf.MoveTowards(now,want,Back*Time.fixedDeltaTime);
  foreach(var j in jets)if(j)swing(j).x=now;}
 bool Ship(Collider c){if(c!=last){last=c;ship=c&&c.GetComponentInParent<Ship>();}return ship;}
}
}
