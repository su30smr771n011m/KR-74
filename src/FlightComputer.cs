using System;using System.Collections.Generic;using System.Linq;using HarmonyLib;using UnityEngine;
namespace KR74 {
/// The KR-74's own flight computer (FlightLaw) in the game. It steers while a person flies her and the wheels are off the ground. On the wheels, for computer pilots and with the setting off, the game's own one does its work as before.
/// Both hand over to each other in the middle of a movement without a jolt: this one keeps the game's numbers up to date, and it starts from the stick positions the game's one has left.
/// What her controls can do is worked out from the jet as she is: parts that are still there, their size, lever, the weight with fuel and stores, the thrust.
public sealed class FlightComputer:MonoBehaviour {
 static readonly Type Theirs=AccessTools.Inner(typeof(ControlsFilter),"FlyByWire");static AccessTools.FieldRef<object,float> Of(string n)=>AccessTools.FieldRefAccess<float>(Theirs,n);
 static readonly AccessTools.FieldRef<object,float> trim=Of("pitchAdjuster"),before=Of("pPrev"),sum=Of("i"),rollTrim=Of("rollTrim"),limit=Of("limitFactorSmoothed"),remap=Of("remapFactor"),asked=Of("targetPitchAngVel"),turning=Of("pitchAngVel"),
  most=Of("gLimitPositive"),corner=Of("cornerSpeed"),free=Of("maxPitchAngularVel"),aoa=Of("alphaLimiter"),soft=Of("alphaLimiterStrength"),locked=Of("lockFactor");
 static readonly AccessTools.FieldRef<object,Vector3> raw=AccessTools.FieldRefAccess<Vector3>(Theirs,"rawInputs");
 static readonly AccessTools.FieldRef<JetNozzle,float> thrust=AccessTools.FieldRefAccess<JetNozzle,float>("totalThrust");static readonly AccessTools.FieldRef<Turbojet,Vector3> swing=AccessTools.FieldRefAccess<Turbojet,Vector3>("thrustVectoring");
 /// the bare keys for pitch and roll as the game has them, no number when something else than keys can be steering
 public static Func<Vector2> Keys=()=>{var p=GameManager.playerInput;return p==null||PlayerSettings.virtualJoystickEnabled?new Vector2(float.NaN,float.NaN):new Vector2(p.GetAxisRaw("Pitch"),p.GetAxisRaw("Roll"));};

 sealed class Surface{public AeroPart part;public Vector3 up,centre,rest;public float lift,pitch,roll,yaw,split,drag,sides;}
 const float Air=.3f,Nozzle=70;                 // seconds without a wheel on the ground until this computer takes over; degrees per second, fixed in the game's engine code
 /// for the test game: the law itself, whether it steers right now, weight and inertia (kg m2)
 public FlightLaw Law{get;private set;}public bool Flying{get;private set;}public float Mass{get;private set;}public Vector3 Inertia{get;private set;}
 Aircraft air;Surface[] all;LandingGear[] legs;Turbojet engine;JetNozzle[] nozzles;Vector3[] outlets;Vector3 seat;Quaternion seatTurn;float fastest,touched,weighed=-9,rollLast,yawLast;bool ready;
 // turning per N/m2 of air pressure for full stick, and per N of thrust
 double elevator,aileron,flap,elevators,splits,swingUp,tail;double[] swingRoll;readonly HashSet<Rigidbody> bodies=new HashSet<Rigidbody>();
 public string Say=>$"{Mass/1000:F1} t, inertia pitch {Inertia.x/1000:F0} yaw {Inertia.y/1000:F0} roll {Inertia.z/1000:F0} t m2, rad/s2 per 1000 Pa: elevator {elevator*1000:F3} aileron {aileron*1000:F3} flap {flap*1000:F3} elevators sideways {elevators*1000:F4} split flaps {splits*1000:F4}, per 100 kN and radian of nozzle: up {swingUp*1e5:F3} roll {(swingRoll==null?0:swingRoll.Average())*1e5:F3}";

 // the game takes the wings, engines and legs out of the jet's own tree as soon as she flies, so they are looked up before that
 void Awake(){
  try{
   air=GetComponent<Aircraft>();var back=Quaternion.Inverse(transform.rotation);var foils=((Unit)air).definition is AircraftDefinition d?d.aircraftParameters.airfoils:null;
   all=GetComponentsInChildren<ControlSurface>(true).Select(s=>{
    var p=Graft.Get<UnitPart>(s,"attachedSurface") as AeroPart;var n=Graft.Get<Transform>(p,"liftNormal");var c=foils[Graft.Get<int>(p,"airfoil")].liftCoef;var hinge=Graft.Get<GameObject>(s,"visibleMesh").transform.right;const float a=.0873f;
    return new Surface{part=p,up=back*n.up,centre=back*(n.rotation*Graft.Get<Vector3>(p,"centerOfLift")),rest=back*(p.transform.position-transform.position),lift=(c.Evaluate(a)-c.Evaluate(-a))/(2*a)*Vector3.Dot(hinge,n.right)*Mathf.Deg2Rad,
     pitch=Graft.Get<float>(s,"pitchRange"),roll=Graft.Get<float>(s,"rollRange"),yaw=Graft.Get<float>(s,"yawRange"),split=Graft.Get<float>(s,"maxSplit"),drag=Graft.Get<float>(s,"splitDrag"),sides=Graft.Get<float>(s,"yawSplitFactor")};}).ToArray();
   float Speed(string range,Func<ControlSurface,bool> which=null){var s=GetComponentsInChildren<ControlSurface>(true).First(x=>Graft.Get<float>(x,range)!=0&&(which==null||which(x)));return Graft.Get<float>(s,"servoSpeed")/Mathf.Abs(Graft.Get<float>(s,range));}
   bool Splits(ControlSurface s)=>Graft.Get<float>(s,"maxSplit")>0;
   legs=GetComponentsInChildren<LandingGear>(true);var engines=GetComponentsInChildren<Turbojet>(true);engine=engines[0];fastest=Graft.Get<float>(engine,"thrustVectoringMaxAirspeed");
   nozzles=GetComponentsInChildren<JetNozzle>(true);outlets=nozzles.Select(z=>back*(Graft.Get<Transform>(z,"thrustTransform").position-transform.position)).ToArray();swingRoll=new double[nozzles.Length];
   var v=swing(engine);var gain=Graft.Get<Vector3>(engine,"thrustVectoringGain");
   Law=new FlightLaw(new FlightLaw.Axis(10,new FlightLaw.Mover(Speed("pitchRange")),new FlightLaw.Mover(Nozzle/v.x,gain.x)),
    new FlightLaw.Axis(10,new FlightLaw.Mover(Speed("rollRange",s=>!Splits(s))),new FlightLaw.Mover(Speed("rollRange",Splits)),new FlightLaw.Mover(Nozzle/v.z,gain.z)),
    new FlightLaw.Axis(4,new FlightLaw.Mover(Speed("yawRange")),new FlightLaw.Mover(Speed("maxSplit"))));
   // the elevators turn far past the angle up to which they gain lift quickly, so the law gets their whole lift curve
   var first=GetComponentsInChildren<ControlSurface>(true).First(x=>Graft.Get<float>(x,"pitchRange")!=0);var curve=foils[Graft.Get<int>(Graft.Get<UnitPart>(first,"attachedSurface"),"airfoil")].liftCoef;
   Law.Pitch.Movers[0].Bend(Enumerable.Range(-90,181).Select(a=>(double)curve.Evaluate(a*Mathf.Deg2Rad)).ToArray(),Mathf.Abs(Graft.Get<float>(first,"pitchRange"))*Mathf.Deg2Rad);
   seat=back*(air.cockpit.transform.position-transform.position);seatTurn=back*air.cockpit.transform.rotation;touched=Time.time;ready=true;}
  catch(Exception e){ready=false;Plugin.Log.LogError("The KR-74's own flight computer could not start, she flies with the game's. "+e);}}

 /// Where the middle of the jet is and how she is turned, from the body the physics moves. The drawn object is up to one step behind
 void Frame(Rigidbody b,out Vector3 at,out Quaternion turn){if(b.transform==transform){at=b.position;turn=b.rotation;}else{turn=b.rotation*Quaternion.Inverse(seatTurn);at=b.position-turn*seat;}}
 /// Weight, balance and what is left of the controls, once a second
 void Weigh(){
  weighed=Time.time;Frame(air.CockpitRB(),out var at,out var turn);var back=Quaternion.Inverse(turn);bodies.Clear();float m=0;var c=Vector3.zero;Vector3 In(Rigidbody b)=>back*(b.worldCenterOfMass-at);
  foreach(var p in air.partLookup)if(p&&!p.IsDetached()&&p.rb&&bodies.Add(p.rb)){m+=p.rb.mass;c+=In(p.rb)*p.rb.mass;}
  if(m<=0){elevator=0;return;}c/=m;var I=Vector3.zero;
  foreach(var b in bodies){var r=In(b)-c;var own=back*b.rotation*b.inertiaTensorRotation;var t=b.inertiaTensor;var i=Quaternion.Inverse(own);
   float Own(Vector3 axis){var e=i*axis;return e.x*e.x*t.x+e.y*e.y*t.y+e.z*e.z*t.z;}
   I+=new Vector3(Own(Vector3.right)+b.mass*(r.y*r.y+r.z*r.z),Own(Vector3.up)+b.mass*(r.x*r.x+r.z*r.z),Own(Vector3.forward)+b.mass*(r.x*r.x+r.y*r.y));}
  Mass=m;Inertia=I;double e0=0,a0=0,f0=0,y0=0,s0=0,far=0,all0=0;
  foreach(var s in all){if(!s.part||s.part.IsDetached()||!s.part.rb)continue;var arm=(bodies.Count>1?In(s.part.rb):s.rest)-c+s.centre;
   // one degree of deflection takes lift away along the part's own up direction
   var q=Vector3.Cross(arm,s.up*(-s.lift*Graft.Get<float>(s.part,"wingArea")*Graft.Get<float>(s.part,"wingEffectiveness")));
   // pull is pitch -1 and nose up is a turn about -x, roll to the right a turn about -z, nose to the right a turn about +y
   e0+=q.x*s.pitch/I.x;if(s.pitch!=0){far-=arm.z;all0++;}if(s.split>0)f0-=q.z*s.roll/I.z;else a0-=q.z*s.roll/I.z;y0+=q.y*s.yaw/I.y;
   // an opened split flap drags with split x splitDrag x density x speed squared, twice the air pressure, at the middle of its own weight. For the rudder only the flap of one side opens, so half of the sum over both
   s0+=s.split*s.drag*s.sides*(arm-s.centre).x/I.y;}
  elevator=e0;tail=all0>0?far/all0:0;aileron=a0;flap=f0;elevators=y0;splits=s0;double up=0;for(int k=0;k<nozzles.Length;k++){var r=outlets[k]-c;up-=r.z/I.x/nozzles.Length;swingRoll[k]=Mathf.Abs(r.x)/I.z;}swingUp=up;}
 static readonly AccessTools.FieldRef<Pilot,PilotBaseState> state=AccessTools.FieldRefAccess<Pilot,PilotBaseState>("currentState");
 bool Person(){var p=air.pilots;return p!=null&&p.Length>0&&p[0]&&state(p[0]) is PilotPlayerState;}
 bool OnWheels(){foreach(var g in legs)if(g&&g.enabled&&g.WeightOnWheel(0))return true;return false;}

 /// The game's computer never quite gets to the rate it asks for and so settles this many degrees lower in a hard turn. Ours gets there, so it starts to hold back earlier. Measured: 30.8 against 29.5 degrees, and 4 to 11 km/h more speed lost in 8 s
 const float Early=1.3f;
 /// one step instead of the game's computer. False: the game's one shall do it
 bool Step(object game,ControlInputs c,Vector3 w,bool assist){
  if(!ready||!Plugin.OwnComputer.Value||!Person()){Flying=false;return false;}
  if(OnWheels())touched=Time.time;if(Time.time-touched<Air){Flying=false;return false;}
  if(Time.time-weighed>1)Weigh();
  var body=air.CockpitRB();Frame(body,out _,out var turn);var v=Quaternion.Inverse(turn)*(body.linearVelocity-air.GetWindVelocity());float s=air.speed;double q=.5*air.airDensity*v.sqrMagnitude,push=0,roll=0;var z=swing(engine);bool swings=s<=fastest;
  for(int k=0;k<nozzles.Length;k++)if(nozzles[k]&&swings){float f=thrust(nozzles[k]);push+=f;roll+=f*swingRoll[k];}
  if(elevator<=0||aileron+flap<=0||elevators+splits<=0){Flying=false;return false;}          // too much of her is gone to know what the controls do
  var law=Law;var m=law.Pitch.Movers;m[0].Power=elevator*q;m[0].Air=Math.Atan2(-v.y-w.x*tail,v.z);m[1].Power=Math.Max(push*swingUp*Math.Sin(z.x*Mathf.Deg2Rad),0);m=law.Roll.Movers;m[0].Power=Math.Max(aileron*q,0);m[1].Power=Math.Max(flap*q,0);m[2].Power=roll*Math.Sin(z.z*Mathf.Deg2Rad);m=law.Yaw.Movers;m[0].Power=Math.Max(elevators*q,0);m[1].Power=Math.Max(splits*q,0);
  raw(game)=new Vector3(c.pitch,c.yaw,c.roll);float key=locked(game);var bare=Keys();
  law.G=most(game);law.Corner=corner(game);law.Free=free(game);law.Aoa=aoa(game)-Early;law.Soft=soft(game);law.Limit=limit(game);
  var n=new FlightLaw.Now{Pitch=-c.pitch*key,Roll=c.roll*key,Yaw=c.yaw*key,PitchKey=-bare.x,RollKey=bare.y,Up=-w.x,Right=-w.z,Nose=w.y,Speed=s,Density=air.airDensity,Alpha=Mathf.Atan2(-v.y,v.z),Beta=Mathf.Atan2(v.x,v.z),Fall=(turn*Vector3.right).y*-9.81f/Mathf.Max(s,50),Assist=assist};
  if(!Flying){Flying=true;law.Start(n,-trim(game),rollLast,yawLast);}
  float dt=Time.fixedDeltaTime;law.Step(n,dt);c.pitch=-(float)law.Pitch.Out;c.roll=(float)law.Roll.Out;c.yaw=(float)law.Yaw.Out;
  // so that the game's computer can take over at any moment, and others who read its numbers see what is going on
  trim(game)=c.pitch;asked(game)=-(float)law.AskPitch;turning(game)=w.x;before(game)=Mathf.Clamp(w.x+(float)law.AskPitch,-.25f,.25f);sum(game)=0;rollTrim(game)=0;limit(game)=(float)law.Limit;remap(game)=1/Mathf.Max(s*s*air.airDensity/(corner(game)*corner(game)*1.225f),1);
  return true;}

 static bool Before(object __instance,Aircraft __0,ControlInputs __1,Vector3 __2,bool __3,out FlightComputer __state){__state=null;if(!__0||!__0.TryGetComponent(out FlightComputer f))return true;__state=f;return !f.Step(__instance,__1,__2,__3);}
 static void After(ControlInputs __1,FlightComputer __state){if(!__state)return;__state.rollLast=__1.roll;__state.yawLast=__1.yaw;}
 public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(Theirs,"Filter"),prefix:new HarmonyMethod(typeof(FlightComputer),nameof(Before)),postfix:new HarmonyMethod(typeof(FlightComputer),nameof(After)));
}
}
