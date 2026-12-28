using System;using System.Collections.Generic;using System.Linq;using HarmonyLib;using TMPro;using UnityEngine;using UnityEngine.UI;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// The path of a shell, by the game's own rules: gravity, then drag, then the step (BulletSim). And where to point the gun for a target that keeps turning the way it does now.
 public static class Shells {
  public static void Step(ref Vector3 p,ref Vector3 v,float dt,float fall,float drag,float mv){v.y-=9.81f*dt*fall;v-=v*(v.magnitude*drag*dt/mv);p+=v*dt;}
  /// aim: the direction to begin with, comes back better. from, own: muzzle and its speed. True if the shell gets there in time
  public static bool Lead(ref Vector3 aim,Vector3 from,Vector3 own,Vector3 at,Vector3 vel,Vector3 acc,float mv,float fall,float drag,float life,float dt,out float time,int rounds=3){
   time=0;float v2=vel.sqrMagnitude;Vector3 w=v2>400?Vector3.Cross(vel,acc)/v2:Vector3.zero,push=v2>400?Vector3.Project(acc,vel):Vector3.zero;
   for(int k=0;k<rounds;k++){
    Vector3 p=Vector3.zero,v=own+aim*mv,t=at-from,u=vel,p0,t0;float ahead=t.magnitude,was;bool there=false;
    for(time=0;time<life;time+=dt){
     p0=p;t0=t;was=ahead;Step(ref p,ref v,dt,fall,drag,mv);u+=(Vector3.Cross(w,u)+(time<1?push:Vector3.zero))*dt;t+=u*dt;ahead=t.magnitude-p.magnitude;
     if(ahead<=0){float f=was/Mathf.Max(1e-4f,was-ahead);p=Vector3.Lerp(p0,p,f);t=Vector3.Lerp(t0,t,f);time+=dt*f;there=true;break;}}
    if(!there)return false;aim=(aim+(t-p)/(mv*.9f*Mathf.Max(time,.02f))).normalized;}
   return true;}
 }
 /// The gunsight of the KR-74, after the F-16's EEGS. Without a lock a funnel: its two lines show where the shells go in the turn the jet is in now, as far apart as the wings of a fighter at that distance. In calm straight flight it steps back and leaves only the cross.
 /// With a lock a ring with a dot, from 3.5 km, that empties as the target gets closer: with the dot on the target the shells meet it. The game already writes the distance at the target. A small ring shows the real shells while they pass at the target's distance. A plain cross shows where the gun points.
 /// It takes the place of the game's own sight on both kinds of head-up display, only on the KR-74 and only for guns.
 public sealed class Gunsight:MonoBehaviour {
  public const float Far=3500,Span=12,Near=200,End=1200;const int Every=2;
  struct Shell{public Vector3 p,v;public float age;public bool real;}
  sealed class Pen{public readonly List<Vector3> v=new List<Vector3>();public readonly List<int> i=new List<int>();public void Clear(){v.Clear();i.Clear();}
   /// one line through all points, of even width, its corners closed
   public void Line(IList<Vector2> p,float w,bool round=false){
    int n=p.Count;if(n<2)return;int b=v.Count;w*=.5f;
    for(int k=0;k<n;k++){Vector2 a=p[k>0?k-1:round?n-1:0],c=p[k<n-1?k+1:round?0:n-1],d1=(p[k]-a).normalized,d2=(c-p[k]).normalized;if(d1==Vector2.zero)d1=d2;if(d2==Vector2.zero)d2=d1;var d=(d1+d2).normalized;if(d==Vector2.zero)d=d1;var s=new Vector2(-d.y,d.x)*(w/Mathf.Max(.5f,Vector2.Dot(d,d1)));v.Add(p[k]+s);v.Add(p[k]-s);}
    for(int k=0;k<(round?n:n-1);k++){int q=b+2*k,r=b+2*((k+1)%n);i.Add(q);i.Add(r);i.Add(q+1);i.Add(q+1);i.Add(r);i.Add(r+1);}}
   public void Ring(Vector2 c,float r,float w,float part=1){int n=Mathf.Max(3,Mathf.CeilToInt(48*part));var p=new List<Vector2>();bool all=part>=1;for(int k=0;k<(all?n:n+1);k++){float a=2*Mathf.PI*part*k/n;p.Add(c+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r);}Line(p,w,all);}
   public void Dot(Vector2 c,float r){int b=v.Count;v.Add(c);for(int k=0;k<12;k++){float a=Mathf.PI*k/6;v.Add(c+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r);i.Add(b);i.Add(b+1+k);i.Add(b+1+(k+1)%12);}}
  }
  /// the same drawing on the flat head-up display
  sealed class Paper:MaskableGraphic{public Pen pen;protected override void OnPopulateMesh(VertexHelper h){h.Clear();if(pen==null)return;foreach(var p in pen.v)h.AddVert(p,color,Vector2.zero);for(int k=0;k<pen.i.Count;k+=3)h.AddTriangle(pen.i[k],pen.i[k+1],pen.i[k+2]);}}
  /// one strength of ink: full for the sight, pale for the part of the ring that has run out
  sealed class Ink{
   public readonly Pen pen=new Pen();readonly Mesh mesh;readonly MeshRenderer solid;readonly Paper flat;readonly List<Vector2> uv=new List<Vector2>();
   public Ink(Component line,Transform home){
    var g=Obj.Instantiate(line.gameObject,home,false);g.name="KR74_sight";g.transform.localPosition=Vector3.zero;g.transform.localRotation=Quaternion.identity;g.transform.localScale=Vector3.one;foreach(var m in g.GetComponents<MonoBehaviour>())Obj.DestroyImmediate(m);
    if(line is MeshRenderer){mesh=new Mesh{name="KR74_sight"};mesh.MarkDynamic();g.GetComponent<MeshFilter>().sharedMesh=mesh;solid=g.GetComponent<MeshRenderer>();}
    else{var r=(RectTransform)g.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;flat=g.AddComponent<Paper>();flat.raycastTarget=false;flat.maskable=false;flat.pen=pen;}
    g.SetActive(true);}
   public void Show(Color c){
    bool on=pen.i.Count>0;if(flat){flat.enabled=on;flat.color=c;flat.SetVerticesDirty();return;}
    solid.enabled=on;if(!on)return;uv.Clear();foreach(var p in pen.v)uv.Add(new Vector2(.5f,.5f));mesh.Clear();mesh.SetVertices(pen.v);mesh.SetUVs(0,uv);mesh.SetTriangles(pen.i,0);mesh.RecalculateBounds();NuclearOption.PhysicalHUD.HUDMeshRendererHelper.SetColor(solid,c);}
   public void Free(){if(mesh)Obj.Destroy(mesh);}
  }
  public static bool On=true;
  /// for tests: what the sight works out at the moment
  public static Gunsight Now;public Vector3 Aim{get;private set;}public bool Good{get;private set;}public float Time2{get;private set;}public Vector2 Dot{get;private set;}public Vector2 Mark{get;private set;}public string Said=>text?text.text:"";
  Aircraft air;WeaponStation st;WeaponInfo info;Gun[] guns;Transform[] muzzles;float mv,life;bool flat,shown,locked;
  Component cross,pip,line,marker;TMP_Text hint,text;Ink full,pale,soft;Vector3 bend,bendV,ownWas;bool moving;Unit target;Vector3 vel,acc,accV;bool fresh;int tick,ammo;readonly List<Shell> shells=new List<Shell>();
  public static void Hook(Harmony h){
   foreach(var t in new[]{typeof(HUDBoresightState),typeof(NuclearOption.PhysicalHUD.PhysicalHUDBoresightState)}){
    h.Patch(AccessTools.GetDeclaredMethods(t).First(m=>m.Name=="SetHUDWeaponState"),postfix:new HarmonyMethod(typeof(Gunsight),nameof(Begin)));
    h.Patch(AccessTools.GetDeclaredMethods(t).First(m=>m.Name=="UpdateWeaponDisplay"),postfix:new HarmonyMethod(typeof(Gunsight),nameof(Drawn)));}}
  static void Begin(HUDWeaponState __instance,Aircraft aircraft,WeaponStation weaponStation){
   try{var old=__instance.GetComponent<Gunsight>();if(old){old.Hide(false);DestroyImmediate(old);}
    if(!aircraft||weaponStation==null||!Plugin.Definition||((Unit)aircraft).definition!=Plugin.Definition||!weaponStation.WeaponInfo||!weaponStation.WeaponInfo.gun)return;
    var g=weaponStation.Weapons.OfType<Gun>().Where(x=>x).ToArray();if(g.Length==0)return;__instance.gameObject.AddComponent<Gunsight>().Set(__instance,aircraft,weaponStation,g);}
   catch(Exception e){Plugin.Log.LogError("The KR-74's gunsight could not be made, the game's own stays. "+e);var s=__instance.GetComponent<Gunsight>();if(s){s.broken=true;s.Hide(false);}}}
  static void Drawn(HUDWeaponState __instance,Aircraft aircraft,List<Unit> targetList){
   var s=__instance.GetComponent<Gunsight>();if(!s||s.broken)return;
   try{s.Draw(targetList);}catch(Exception e){s.broken=true;s.Hide(false);Plugin.Log.LogError("The KR-74's gunsight stopped, the game's own is back. "+e);}}
  bool broken,ready;HUDWeaponState hud;
  void Set(HUDWeaponState h,Aircraft a,WeaponStation w,Gun[] g){
   hud=h;air=a;st=w;info=w.WeaponInfo;guns=g;muzzles=g.SelectMany(x=>Graft.Get<Transform[]>(x,"muzzles")).Where(x=>x).ToArray();if(muzzles.Length==0)muzzles=g.Select(x=>x.transform).ToArray();mv=info.muzzleVelocity;life=Mathf.Min(6,Graft.Get<float>(g[0],"bulletSelfDestruct"));ammo=st.Ammo;
   flat=!(h is NuclearOption.PhysicalHUD.PhysicalHUDWeaponState);Component C(string n)=>(Component)Graft.Field(h.GetType(),n).GetValue(h);
   cross=C(flat?"boresight":"boresightCrosshair");pip=C(flat?"projectedPosition":"projectedPip");line=C(flat?"line":"leadLine");marker=C(flat?"targetPosition":"targetMarker");hint=(TMP_Text)C(flat?"hint":"fireHintText");
   full=new Ink(line,transform);pale=new Ink(line,transform);soft=new Ink(line,transform);
   text=Instantiate(hint.gameObject,transform,false).GetComponent<TMP_Text>();text.name="KR74_sight_text";foreach(var c in text.GetComponents<MonoBehaviour>())if(c!=text)DestroyImmediate(c);
   text.textWrappingMode=TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;text.text="";text.gameObject.SetActive(true);markerWas=Seen(marker);ready=true;Now=this;}
  void OnDestroy(){full?.Free();pale?.Free();soft?.Free();if(Now==this)Now=null;}
  static void See(Component c,bool on){if(c is Renderer r)r.enabled=on;else if(c is Behaviour b)b.enabled=on;}
  static bool Seen(Component c)=>c is Renderer r?r.enabled:c is Behaviour b&&b.enabled;
  bool markerWas=true;
  /// ours on or off. Off: the game's own marks come back the way the game wants them at this moment
  void Hide(bool ours){
   if(!ready)return;
   if(ours){shown=true;See(cross,false);See(pip,false);See(line,false);See(marker,false);hint.enabled=false;return;}
   full.pen.Clear();pale.pen.Clear();soft.pen.Clear();full.Show(Color.clear);pale.Show(Color.clear);soft.Show(Color.clear);text.text="";if(!shown)return;shown=false;See(marker,markerWas);hint.enabled=true;AccessTools.Method(hud.GetType(),"UpdateDisplayState").Invoke(hud,null);}
  Vector3 Muzzle(){var p=Vector3.zero;foreach(var m in muzzles)p+=m.position;return p/muzzles.Length;}
  Vector3 Points(){var p=Vector3.zero;foreach(var m in muzzles)p+=m.forward;return p.normalized;}
  void FixedUpdate(){
   if(!ready||broken||!On||!air||!air.rb)return;foreach(var m in muzzles)if(!m)return;
   float dt=Time.fixedDeltaTime;var o=Datum.origin.position;var own=air.rb.linearVelocity;var at=Muzzle();var way=Points();
   // how the jet is turning, without the small bobbing of every moment
   if(moving)bend=Vector3.SmoothDamp(bend,Vector3.ClampMagnitude((own-ownWas)/dt,150),ref bendV,Calm);ownWas=own;moving=true;
   // shells as if the gun fired all the time; those of a moment in which it really did are marked
   for(int k=shells.Count-1;k>=0;k--){var s=shells[k];s.age+=dt;if(s.age>life){shells.RemoveAt(k);continue;}Shells.Step(ref s.p,ref s.v,dt,info.gravMult,info.dragCoef,mv);shells[k]=s;}
   if(++tick%Every==0){int now=st.Ammo;shells.Add(new Shell{p=at-o,v=own+way*mv,real=now<ammo});ammo=now;}
   Good=false;if(!target||target.disabled)return;
   var v=target.rb?target.rb.linearVelocity:Vector3.zero;if(!fresh){fresh=true;vel=v;acc=accV=Vector3.zero;Aim=(target.transform.position-at).normalized;}
   acc=Vector3.SmoothDamp(acc,Vector3.ClampMagnitude((v-vel)/dt,150),ref accV,.25f);vel=v;if((target.transform.position-at).sqrMagnitude>Far*Far*1.1f)return;
   var aim=Aim;Good=Shells.Lead(ref aim,at,own,target.transform.position,v,acc,mv,info.gravMult,info.dragCoef,life,dt,out float t);Time2=t;Aim=Good?aim:(target.transform.position-at).normalized;}
  // ---- drawing. One unit is ten times the width of a line on this display
  Camera eye;float depth,unit;
  bool Place(Vector3 p,out Vector2 q){
   if(flat){var s=eye.WorldToScreenPoint(p);q=transform.InverseTransformPoint(new Vector3(s.x,s.y,0));return s.z>0;}
   var l=transform.InverseTransformDirection(p-eye.transform.position);q=l.z>.001f?new Vector2(l.x,l.y)*(depth/l.z):Vector2.zero;return l.z>.001f;}
  readonly List<Vector3> path=new List<Vector3>();readonly List<Vector2> left=new List<Vector2>(),right=new List<Vector2>();
  void Draw(List<Unit> list){
   if(!On||!air){target=null;Hide(false);return;}
   bool gun=Seen(cross);Hide(true);full.pen.Clear();pale.pen.Clear();soft.pen.Clear();text.text="";
   if(flat){eye=SceneSingleton<CameraStateManager>.i.mainCamera;unit=FlatUnit;}else{eye=SceneSingleton<CameraStateManager>.i.mainCamera;var r=SceneSingleton<NuclearOption.PhysicalHUD.PhysicalHUDRoot>.i;depth=r.CollimationDistance;unit=1.2f*r.CzmRatio;}
   var green=NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.AllClear;var t=list!=null&&list.Count>0?list[0]:null;if(t!=target){target=t;fresh=false;Good=false;}
   if(!gun||!Place(eye.transform.position+Points()*3000,out var c)){full.Show(green);pale.Show(green);soft.Show(green);return;}
   float w=.155f*unit;Mark=c;
   // where the gun points: a plain cross
   float arm=.85f*unit;full.pen.Line(new[]{c-Vector2.right*arm,c+Vector2.right*arm},w);full.pen.Line(new[]{c-Vector2.up*arm,c+Vector2.up*arm},w);
   float far=target?Vector3.Distance(target.transform.position,air.transform.position):0;
   locked=target&&Good&&st.Ammo>0&&far<Far*(locked?1.02f:1)&&air.NetworkHQ&&air.NetworkHQ.IsTargetPositionAccurate(target,10);
   Vector2 dot=Vector2.zero;float ring=1.05f*unit;bool lead=false;
   if(locked&&Place(target.transform.position,out var q)&&Place(eye.transform.position+Aim*3000,out var a)){
    lead=true;dot=q-(a-c);Dot=dot;var off=dot-c;float most=Edge*unit;bool outside=off.magnitude>most;if(outside)dot=c+off.normalized*most;
    float part=Mathf.Clamp01(far/Far);pale.pen.Ring(dot,ring,w*.8f);full.pen.Ring(dot,ring,w*1.25f,part);float e=2*Mathf.PI*part;var d=new Vector2(Mathf.Sin(e),Mathf.Cos(e));full.pen.Line(new[]{dot+d*ring*.68f,dot+d*ring},w);if(!outside)full.pen.Dot(dot,w*.85f);
    float size=Mathf.Max(5/far,.0022f)*(flat?0:depth);if(flat&&Place(eye.transform.position+eye.transform.forward*1000,out var z0)&&Place(eye.transform.position+eye.transform.forward*1000+eye.transform.right*1000*Mathf.Max(5/far,.0022f),out var z1))size=(z1-z0).magnitude;
    bool shoot=!outside&&far<2000&&(dot-q).magnitude<size;
    text.text=shoot?"SHOOT":"";text.color=green;text.fontSize=hint.fontSize;
    // the real shells at the target's distance
    if(Passing(far,out var hit)&&Place(hit,out var h))full.pen.Ring(h,.32f*unit,w);
    // the game's flight path mark steps back while it is under the ring
    var fpm=flat?(Component)SceneSingleton<FlightHud>.i.velocityVector:eye?SceneSingleton<NuclearOption.PhysicalHUD.PhysicalHUDRoot>.i.HUDCenterController.FlightPathRenderer:null;
    if(fpm){float near=((Vector2)transform.InverseTransformPoint(fpm.transform.position)-dot).magnitude/ring;float s=Mathf.Clamp01((near-1.1f)/1.2f);if(s<1){var f=new Color(green.r,green.g,green.b,green.a*Mathf.Lerp(.4f,1,s));if(fpm is MeshRenderer m)NuclearOption.PhysicalHUD.HUDMeshRendererHelper.SetColor(m,f);else((Graphic)fpm).color=f;}}}
   float seen=0;if(lead){Fade=0;wanted=false;}else seen=Funnel(soft.pen,w);soft.Show(new Color(green.r,green.g,green.b,green.a*seen));
   full.Show(green);pale.Show(new Color(green.r,green.g,green.b,green.a*Pale));}
  public static float FlatUnit=14,Edge=16,Pale=.32f;
  bool Passing(float far,out Vector3 p){
   p=Vector3.zero;var o=Datum.origin.position;var me=air.transform.position-o;for(int k=shells.Count-1;k>0;k--){var a=shells[k];var b=shells[k-1];float ra=(a.p-me).magnitude,rb=(b.p-me).magnitude;if(ra<=far&&rb>far){if(!a.real&&!b.real)return false;p=Vector3.Lerp(a.p,b.p,(far-ra)/(rb-ra))+o;return true;}}return false;}
  public static float Calm=.2f;
  /// for tests: the middle of the funnel at each distance, in the world
  public readonly List<Vector3> Middle=new List<Vector3>();
  /// Shells fired all the time while the jet keeps turning as it does now. Not the real shots of the past: those carry every small bob of the nose, the path then doubles back and the two lines tangle (seen in flight).
  /// Returns how strongly to show it: not at all while the path is hardly longer than the cross.
  public float Fade{get;private set;}bool wanted;float shortSince,lean,leanV;
  float Funnel(Pen pen,float w){
   Middle.Clear();path.Clear();var v=air.rb.linearVelocity;if(v.sqrMagnitude<900)return 0;var e=eye.transform.position;var side=Muzzle()-e;
   var turn=Vector3.Cross(v,bend)/v.sqrMagnitude;float rate=turn.magnitude*Mathf.Rad2Deg;var axis=rate>1e-4f?turn.normalized:Vector3.up;
   var fire=v+Points()*mv;float sp=fire.magnitude,s=0,fall=0,drop=0,r=Near,was=0;fire/=sp;const float dt=.02f;const int N=30;int n=0;Vector3 own=Vector3.zero,last=Vector3.zero;
   for(float t=dt;t<life&&n<=N;t+=dt){
    fall-=9.81f*dt*info.gravMult;float k=Mathf.Min(1,sp*info.dragCoef*dt/mv);sp-=sp*k;fall-=fall*k;s+=sp*dt;drop+=fall*dt;
    own-=Quaternion.AngleAxis(-rate*(t-dt/2),axis)*v*dt;var q=own+Quaternion.AngleAxis(-rate*t,axis)*(side+fire*s)+Vector3.up*drop;float d=q.magnitude;
    while(n<=N&&r<=d){var p=e+Vector3.Lerp(last,q,(r-was)/Mathf.Max(1e-3f,d-was));if(!Place(p,out var z)){n=N+1;break;}Middle.Add(p);path.Add(new Vector3(z.x,z.y,r));n++;r=Near*Mathf.Pow(End/Near,n/(float)N);}
    last=q;was=d;}
   if(path.Count<6)return 0;if(!Place(e+eye.transform.forward*100,out var z0)||!Place(e+eye.transform.forward*100+eye.transform.right*10,out var z1)||!Place(e+eye.transform.forward*100+air.transform.right*10,out var z2))return 0;float scale=(z1-z0).magnitude*10;
   var run=(Vector2)(path[path.Count-1]-path[0]);float length=run.magnitude/unit,mouth=Span/Near*scale/unit;
   // on once it is clearly longer than its mouth is wide, so that it always reads as a funnel, off only after it has been short for most of a second, and never at once: no flicker when the nose bobs around straight flight
   if(length>1.4f*mouth){wanted=true;shortSince=Time.time;}else if(length>1.1f*mouth){if(wanted)shortSince=Time.time;}else if(Time.time-shortSince>.8f)wanted=false;
   Fade=Mathf.MoveTowards(Fade,wanted?1:0,Time.deltaTime/.35f);if(Fade<=0)return 0;
   // the wings lie square to the way the funnel runs, so it stays even on both sides in a banked turn. Measured from the jet's own right, never more than 60 degrees, so the two lines can never change sides
   var flatly=(z2-z0).normalized;var square=new Vector2(-run.y,run.x);if(Vector2.Dot(square,flatly)<0)square=-square;
   float tilt=Mathf.Clamp(Vector2.SignedAngle(flatly,square),-60,60)*Mathf.Clamp01((length/mouth-.6f)/.6f);lean=Mathf.SmoothDampAngle(lean,tilt,ref leanV,.12f);Vector2 across=Quaternion.Euler(0,0,lean)*flatly;left.Clear();right.Clear();foreach(var p in path){var h=across*(Span/2/p.z*scale);left.Add((Vector2)p-h);right.Add((Vector2)p+h);}
   pen.Line(left,w);pen.Line(right,w);return Mathf.SmoothStep(0,1,Fade);}
 }
}
