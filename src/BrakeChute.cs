using HarmonyLib;using UnityEngine;
namespace KR74 {
/// Two brake chutes in the tail cone. The last metre of the cone flips up, two canopies stream out one after the other, pull until taxi speed and are let go.
/// They run on the game's own Parachute script, the one behind the escape capsule's and the air drops' chutes: it opens them, moves them on their lines, wrinkles the cloth and pulls the jet through the line.
/// Two things are done around it. It counts itself as landed as soon as the carrier stops moving up or down and then folds within 5 s, which on a runway is at once: that one clock is held at zero.
/// And its drag grows with speed only; here it gets a new value every step so that the pull grows with the square of the speed, as on an earlier jet of ours (half the air density x area x speed squared, with a limit).
/// Rules: opens with the wheels on the ground, the brake held and the throttle at AIRBRAKE; from a speed that can be set, never on a ship. Packs itself again when she has stood still for a few seconds, or by rearming.
/// Every PC works this out from the brake and throttle it receives anyway, so nothing extra is sent.
public class BrakeChute : MonoBehaviour {
 public static float FromKmh=130;                   // the setting
 public Transform lid;                              // turns about its own x axis
 public Transform[] tubes;                          // mouth of each chute, forward = out of the tail
 public GameObject bags;                            // the packed chutes, seen while they are in
 public float openAngle=112f;
 public float area=3.9f;                            // pull: drag area of each chute in square metres
 public float radius=1.49f,far=10.8f;               // size: half the width of an open canopy, and how far behind the tail it ends. As the Su-35S
 public float splay=9.02f;                          // degrees each line leans outward, so that the two canopies just touch
 public float riser=2.4f;                           // metres of single strap before the lines fan out
 public float to=95f,rip=110f,drop=12f;             // metres per second
 public float hold=.5f,rest=8f;                     // seconds: brake held before they open; standing still until both are packed again
 public float limit=16000f;                         // most pull of one chute, newtons
 const float LidTime=.45f,Second=.22f;
 enum State{Packed,Lid,Out,Dropped,Used}
 State state;float t,held,air,lidNow,lidShown=-1;Aircraft jet;UnitPart part;LandingGear[] gear;Quaternion closed;One[] two;
 public bool Pulling=>state==State.Out;public string Now=>state.ToString();public float Pull{get;private set;}public float Lid=>lidNow;
 class One{public Parachute p;public Transform canopy,lines,strap;public Vector3 fall;public bool on;public float phase,pull;}
 public (Vector3 at,float open,float length)[] Look(){if(two==null)return new (Vector3,float,float)[0];var o=new (Vector3,float,float)[two.Length];for(int k=0;k<o.Length;k++)o[k]=two[k].on&&two[k].canopy?(two[k].canopy.position,opened(two[k].p),Vector3.Distance(two[k].canopy.position,tubes[k].position)):(tubes[k].position,0,0);return o;}
 static readonly AccessTools.FieldRef<Parachute,GameObject> canopy=AccessTools.FieldRefAccess<Parachute,GameObject>("canopy"),lines=AccessTools.FieldRefAccess<Parachute,GameObject>("lines");
 static readonly AccessTools.FieldRef<Parachute,float> landed=AccessTools.FieldRefAccess<Parachute,float>("landedTime"),opened=AccessTools.FieldRefAccess<Parachute,float>("openAmount"),mass=AccessTools.FieldRefAccess<Parachute,float>("canopyMass"),
  spring=AccessTools.FieldRefAccess<Parachute,float>("lineSpring"),slack=AccessTools.FieldRefAccess<Parachute,float>("lineSlackLength"),size=AccessTools.FieldRefAccess<Parachute,float>("maxRadius"),rate=AccessTools.FieldRefAccess<Parachute,float>("openRate"),damp=AccessTools.FieldRefAccess<Parachute,float>("damping"),tension=AccessTools.FieldRefAccess<Parachute,float>("lineTension");
 static readonly AccessTools.FieldRef<Parachute,Rigidbody> body=AccessTools.FieldRefAccess<Parachute,Rigidbody>("rb");
 static Parachute model;static Mesh band;
 static bool Source(){                                  // the game's own chute, from its prefabs, never one that somebody is hanging on. The one that opens fully within a second
  if(model)return true;Parachute any=null;
  foreach(var p in Resources.FindObjectsOfTypeAll<Parachute>()){
   if(p.gameObject.scene.IsValid()||!canopy(p)||!lines(p)||!canopy(p).transform.IsChildOf(p.transform)||!lines(p).transform.IsChildOf(p.transform))continue;
   if(!canopy(p).TryGetComponent<MeshFilter>(out var m)||!m.sharedMesh)continue;
   if(damp(p)<.01f&&rate(p)==1f&&size(p)>1f){model=p;return true;}any=p;}
  return model=any;}
 static Mesh Band(){                                    // the strap: two crossed bands one metre long, coloured from the dark panels of the game's chute cloth
  if(band)return band;var v=new Vector3[8];var u=new Vector2[8];var n=new Vector3[8];var tr=new int[24];float w=.026f;
  for(int q=0;q<2;q++){var s=q==0?Vector3.right:Vector3.up;for(int i=0;i<4;i++){v[q*4+i]=s*(i%2==0?-w:w)+Vector3.forward*(i/2);u[q*4+i]=new Vector2(.13f+(i%2==0?-.01f:.01f),.61f+.02f*(i/2));n[q*4+i]=q==0?Vector3.up:Vector3.right;}
   int b=q*4,c=q*12;int[] o={0,1,3,0,3,2,3,1,0,2,3,0};for(int i=0;i<12;i++)tr[c+i]=b+o[i];}
  band=new Mesh{name="KR74_chute_strap",vertices=v,uv=u,normals=n,triangles=tr};band.RecalculateBounds();return band;}
 void Awake(){jet=GetComponentInParent<Aircraft>();part=GetComponentInParent<UnitPart>();if(lid)closed=lid.localRotation;}
 void Start(){if(!jet||tubes==null){enabled=false;return;}jet.OnRearmUnit+=Pack;}
 void OnDestroy(){if(jet)jet.OnRearmUnit-=Pack;Clear();}
 void Pack(){if(state==State.Used||state==State.Dropped){Clear();if(bags)bags.SetActive(true);Go(State.Packed);}}
 void Clear(){if(two!=null)foreach(var c in two){if(c.canopy)Destroy(c.canopy.gameObject);if(c.p)Destroy(c.p.gameObject);if(c.strap)Destroy(c.strap.gameObject);}two=null;Pull=0;}
 void Go(State s){state=s;t=0;held=0;air=0;}
 bool Wheels(){                                         // the gear hangs on parts that are bodies of their own, so it is asked for through the list of parts
  if(gear==null||gear.Length==0){var l=new System.Collections.Generic.HashSet<LandingGear>();foreach(var q in jet.partLookup)if(q)foreach(var g in q.GetComponentsInChildren<LandingGear>(true))l.Add(g);gear=new LandingGear[l.Count];l.CopyTo(gear);}
  int n=0;foreach(var g in gear)if(g&&g.WeightOnWheel(.05f))n++;return n>=2;}
 bool Ship()=>Physics.Raycast(jet.transform.position+Vector3.up,Vector3.down,12f,(int)PhysicsLayers.ShipsMask);
 bool Gone=>!part||part.IsDetached()||jet.disabled;
 Rigidbody Body=>part&&part.rb?part.rb:jet.rb;
 Vector3 Wind()=>NetworkSceneSingleton<LevelInfo>.i.GetWind(jet.GlobalPosition());
 void FixedUpdate(){
  if(!jet||!jet.rb)return;float dt=Time.fixedDeltaTime;t+=dt;var i=jet.GetInputs();float v=jet.speed;
  switch(state){
   case State.Packed:
    held=v*3.6f>=FromKmh&&v<to&&i.brake>.5f&&i.throttle<=.001f&&!Gone&&Wheels()?held+dt:0;
    if(held>hold){held=0;if(!Ship()&&Source()){Go(State.Lid);}}break;
   case State.Lid:if(t>LidTime*.8f){Make();if(bags)bags.SetActive(false);Go(State.Out);}break;
   case State.Out:
    air=Wheels()?0:air+dt;
    if(v<drop||v>rip||i.throttle>.5f||air>1f||Gone||!Body){Let();Go(State.Dropped);break;}
    for(int k=0;k<two.Length;k++)if(!two[k].on&&t>k*Second)Throw(two[k]);
    Fly(dt);break;
   case State.Dropped:if(t>4.5f){Clear();Go(State.Used);}break;
   case State.Used:held=v<.5f&&!Gone&&Wheels()?held+dt:0;air=Wheels()?0:air+dt;if(held>rest)Pack();break;}}
 void Make(){
  two=new One[tubes.Length];
  for(int k=0;k<two.Length;k++){
   var p=Instantiate(model,tubes[k].position,tubes[k].rotation,tubes[k]);p.gameObject.SetActive(true);p.transform.localScale=Vector3.one;var c=two[k]=new One{p=p,canopy=canopy(p).transform,lines=lines(p).transform,phase=k*2.1f};c.canopy.gameObject.SetActive(false);c.lines.gameObject.SetActive(false);p.enabled=false;
   float wide=canopy(p).GetComponent<MeshFilter>().sharedMesh.bounds.extents.x,deep=-canopy(p).GetComponent<MeshFilter>().sharedMesh.bounds.min.z;size(p)=radius/wide;slack(p)=far/Mathf.Cos(splay*Mathf.Deg2Rad)-deep*radius/wide-.25f;mass(p)=20f;spring(p)=20000f;damp(p)=0;rate(p)=1f;
   var g=new GameObject("KR74 chute strap");g.AddComponent<MeshFilter>().sharedMesh=Band();g.AddComponent<MeshRenderer>().sharedMaterial=lines(p).GetComponent<Renderer>().sharedMaterial;c.strap=g.transform;c.strap.SetParent(tubes[k],false);g.SetActive(false);}}
 void Throw(One c){var b=Body;c.p.DeployChute(b,tubes[0].forward*22f+Vector3.up*1.5f);c.p.enabled=false;c.on=true;c.canopy.position=c.p.transform.position+c.p.transform.forward*.7f;c.canopy.localScale=Vector3.zero;c.strap.gameObject.SetActive(true);}      // the game places the canopy 2 m back at once; it starts in its tube here
 void Fly(float dt){
  var b=Body;var w=Wind();float rough=GameAssets.i.airDensityAltitude.Evaluate(0),before=b.angularDamping;Pull=0;
  float apart=two[0].on&&two[1].on?Vector3.Dot(two[1].canopy.position-two[0].canopy.position,jet.transform.right*(Side(1)-Side(0))*.5f):0;
  for(int k=0;k<two.Length;k++){
   var c=two[k];if(!c.on)continue;body(c.p)=b;landed(c.p)=-dt;                                          // the clock ends at exactly zero, so the chute goes on flying
   float v=(b.linearVelocity-w).magnitude,most=limit/Mathf.Max(v,1f);c.p.SetMaxDrag(Mathf.Min(.5f*1.225f*area*v,most)/Mathf.Max(rough,.01f));
   float o=opened(c.p),pull=tension(c.p),want=2*(radius+.02f)*Mathf.Lerp(.25f,1,o);var side=jet.transform.right*Side(k);
   // the two press each other apart, as the game's own bundles of chutes do; a slow sway on top
   var push=side*(pull*Mathf.Sin(splay*Mathf.Deg2Rad)*o+(two[1-k].on?Mathf.Clamp(600f*(want-apart),-800f,800f):0))+(side*Mathf.Sin(Time.time*2.3f+c.phase*1.7f)+Vector3.up*Mathf.Sin(Time.time*3.1f+c.phase))*pull*.025f;
   push+=Vector3.up*mass(c.p)*9.81f*.8f;                                                                   // the cloth itself hardly sinks in the airstream
   float r=radius*o;if(Ground(c.canopy.position,out var y)){float under=y+r*.97f-c.canopy.position.y;if(under>0)push+=Vector3.up*under*4000f;}
   c.p.AddRepelForce(-push);c.p.FixedUpdate();c.pull=tension(c.p);Pull+=c.pull;}
  b.angularDamping=before;}                                                                                 // the game's script calms whatever hangs on it; a jet on its wheels keeps its own value
 float Side(int k)=>Vector3.Dot(tubes[k].position-(tubes[0].position+tubes[1].position)*.5f,jet.transform.right)>=0?1:-1;
 bool Ground(Vector3 p,out float y){y=0;if(!Physics.Raycast(p+Vector3.up*6,Vector3.down,out var h,16f,(int)PhysicsLayers.StaticsMask))return false;y=h.point.y;return true;}
 void Let(){Pull=0;if(two==null)return;foreach(var c in two){if(!c.on){c.canopy.gameObject.SetActive(false);continue;}c.fall=jet.rb?jet.rb.linearVelocity:Vector3.zero;c.lines.gameObject.SetActive(false);c.strap.gameObject.SetActive(false);}}
 void LateUpdate(){
  float want=state==State.Lid||state==State.Out||state==State.Dropped||state==State.Used&&air<1f?1:0;lidNow=Mathf.MoveTowards(lidNow,want,Time.deltaTime/(want>0?LidTime:1.2f));              // it stays up until they are packed again, or she takes off
  float a=Mathf.SmoothStep(0,1,lidNow);if(lid&&a!=lidShown){lidShown=a;lid.localRotation=closed*Quaternion.Euler(openAngle*a,0,0);}
  if(two==null)return;if(state==State.Dropped){Fall();return;}if(state!=State.Out)return;
  for(int k=0;k<two.Length;k++){
   var c=two[k];if(!c.on||!c.p||!c.canopy)continue;c.p.Update();float o=opened(c.p),r=radius*o;
   if(Ground(c.canopy.position,out var y)&&c.canopy.position.y<y+r*.9f){var q=c.canopy.position;q.y=y+r*.9f;c.canopy.position=q;}                                                    // the edge brushes the runway, it does not sink in
   if(o<.12f)c.canopy.localScale=Vector3.Max(c.canopy.localScale,Vector3.one*size(c.p)*.12f);                                                                                        // still a bundle, but one that can be seen
   var d=c.canopy.position-tubes[k].position;float len=d.magnitude,s=Mathf.Min(riser,len*.4f);if(len<.05f)continue;d/=len;
   c.strap.position=tubes[k].position;c.strap.rotation=Quaternion.LookRotation(d,jet.transform.up);c.strap.localScale=new Vector3(1,1,s);
   c.lines.position=tubes[k].position+d*s;c.lines.rotation=c.strap.rotation;var z=c.canopy.localScale;c.lines.localScale=new Vector3(z.x,z.y,len-s);}}
 void Fall(){                                                   // let go: the canopies lose their air, settle on the runway and are cleared away. As the Su-35S does it
  float dt=Time.deltaTime,f=Mathf.SmoothStep(0,1,t/2.6f),end=1-Mathf.SmoothStep(0,1,(t-3.4f)/1f);
  foreach(var c in two){
   if(!c.on||!c.canopy)continue;c.fall*=Mathf.Exp(-3.7f*dt);c.fall.y=Mathf.Max(-2.2f,c.fall.y-8f*dt);var p=c.canopy.position+c.fall*dt;float r=radius*Mathf.Max(opened(c.p),.12f),flat=Mathf.Lerp(1,.05f,f);
   var lay=c.canopy.forward;lay.y=0;if(lay.sqrMagnitude<.01f)lay=jet.transform.forward;
   if(Ground(p,out var y)&&p.y<y+r*Mathf.Lerp(.95f,.04f,f))p.y=y+r*Mathf.Lerp(.95f,.04f,f);
   c.canopy.position=p;c.canopy.rotation=Quaternion.Slerp(c.canopy.rotation,Quaternion.LookRotation(lay,Vector3.up),1-Mathf.Exp(-3f*dt));                                              // lies on its side, its mouth towards the jet
   float u=size(c.p)*Mathf.Max(opened(c.p),.12f);c.canopy.localScale=new Vector3(u*(1+.15f*f)*Mathf.Max(end,.02f),u*flat,u*(1-.2f*f)*Mathf.Max(end,.02f));}}
}}
