using System;using System.Collections;using System.Collections.Generic;using System.Linq;using HarmonyLib;using Newtonsoft.Json.Linq;using UnityEngine;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// Sits on a launcher, a rack or a pod. The game lets a mounted missile go at once. Here each one waits until the doors are open, the arm below it has folded away and the launcher stands still.
 sealed class Rack:MonoBehaviour {
  // plain lists on purpose: when the game copies a prefab it only takes over simple types from a mod
  public MountedMissile[] seats=new MountedMissile[0];public Transform turn,twin;public Transform[] low=new Transform[0];public float[] fold=new float[0];public int[] after=new int[0];
  static readonly AccessTools.FieldRef<MountedMissile,bool> Fired=AccessTools.FieldRefAccess<MountedMissile,bool>("fired");
  static readonly AccessTools.FieldRef<MountedMissile,float> Delay=AccessTools.FieldRefAccess<MountedMissile,float>("railDelay"),Way=AccessTools.FieldRefAccess<MountedMissile,float>("railLength"),Pace=AccessTools.FieldRefAccess<MountedMissile,float>("railSpeed"),
   Step=AccessTools.FieldRefAccess<MountedMissile,float>("rotaryDegrees"),Rate=AccessTools.FieldRefAccess<MountedMissile,float>("rotarySpeed"),Wait=AccessTools.FieldRefAccess<MountedMissile,float>("rotaryDelay"),Hold=AccessTools.FieldRefAccess<MountedMissile,float>("doorOpenDuration");
  static readonly AccessTools.FieldRef<MountedMissile,BayDoor[]> Doors=AccessTools.FieldRefAccess<MountedMissile,BayDoor[]>("bayDoors");static readonly AccessTools.FieldRef<Weapon,Hardpoint> Point=AccessTools.FieldRefAccess<Weapon,Hardpoint>("hardpoint");
  static readonly AccessTools.FieldRef<BayDoor,float> Open=AccessTools.FieldRefAccess<BayDoor,float>("openAmount"),Speed=AccessTools.FieldRefAccess<BayDoor,float>("openSpeed");
  /// Doors three quarters open let a missile start, two never leave closer than a quarter second, an arm takes a third of a second to fold.
  const float Share=.75f,Gap=.25f,Swing=.35f;
  float still,clear,away,last=-9;bool[] down;
  /// A dual roller has two shafts, geared together: the right one always turns against the left one. The game only knows the left one.
  void LateUpdate(){if(twin)Mesh();}
  void Mesh()=>twin.localRotation=Quaternion.Inverse(turn.localRotation);
  public static void Hook(Harmony h)=>h.Patch(AccessTools.DeclaredMethod(typeof(MountedMissile),"Fire"),prefix:new HarmonyMethod(typeof(Rack),nameof(Before)));
  /// Has this missile just left one of our launchers or pods? The mounted one stays where it let go, so that is where to look.
  public static bool Holds(Unit u,WeaponInfo i,Vector3 at){
   foreach(var s in u.weaponStations)if(s.WeaponInfo==i)foreach(var w in s.Weapons)if(w is MountedMissile m&&m&&(m.transform.position-at).sqrMagnitude<.16f&&m.GetComponentInParent<Rack>(true))return true;return false;}
  static void Before(MountedMissile __instance){
   if(Fired(__instance))return;var r=__instance.GetComponentInParent<Rack>();if(!r)return;int k=Array.IndexOf(r.seats,__instance);if(k<0)return;
   try{r.Plan(__instance,k);}catch(Exception e){Plugin.Log.LogError("launcher "+r.name+": "+e);}}
  void Plan(MountedMissile m,int k){
   float now=Time.time;var doors=Doors(m);if(doors==null||doors.Length==0){var h=Point(m);doors=h!=null&&h.bayDoors!=null?h.bayDoors.Where(d=>d).ToArray():new BayDoor[0];}
   float go=Mathf.Max(now,last+Gap);foreach(var d in doors)if(d)go=Mathf.Max(go,now+(Share-Open(d))/Speed(d));
   // after a part load or a reload arms, rails and launcher can stand wrong. Put them right now, the doors are still shut
   if(down==null)down=new bool[low.Length];
   if(now>=clear)for(int i=0;i<low.Length;i++){bool gone=Fired(seats[after[i]]);if(gone!=down[i])Pose(i,(down[i]=gone)?1:0);}
   if(Array.IndexOf(after,k)<0)go=Mathf.Max(go,clear);
   if(turn){if(now>=still){float need=(m.transform.parent==twin?1:-1)*m.transform.localEulerAngles.z;if(Mathf.Abs(Mathf.DeltaAngle(turn.localEulerAngles.z,need))>.5f)turn.localRotation=Quaternion.Euler(0,0,need);if(twin)Mesh();}else go=Mathf.Max(go,still);}
   float end=go+Way(m)/Pace(m);last=go;away=Mathf.Max(away,end);Delay(m)=go-now;
   for(int i=0;i<low.Length;i++)if(after[i]==k){down[i]=true;clear=Mathf.Max(clear,end+(fold[i]!=0?Swing:0)+.05f);StartCoroutine(Fold(i,end-now));}
   if(turn&&Step(m)!=0){float t=away+.06f;Wait(m)=t-now;still=t+Mathf.Abs(Step(m))/Rate(m)+.04f;}
   Doors(m)=doors;Hold(m)=end-now+.35f;}
  void Pose(int i,float a){if(fold[i]==0)low[i].gameObject.SetActive(a<1);else low[i].localRotation=Quaternion.Euler(0,0,fold[i]*Mathf.SmoothStep(0,1,a));}
  IEnumerator Fold(int i,float wait){
   yield return new WaitForSeconds(wait);if(fold[i]==0){Pose(i,1);yield break;}
   for(float a=0;a<1;){a=Mathf.Min(1,a+Time.deltaTime/Swing);Pose(i,a);yield return null;}}
 }
 static partial class Arms {
  /// Height of the belly in the space of the jet, and how far below it a missile leaves its rail.
  const float Belly=-1.03f,Free=.6f;
  /// The box around everything that is drawn on one missile, in the missile's own space.
  static Bounds Box(Transform m){
   Vector3 a=Vector3.one*1e9f,b=-a;foreach(var f in m.GetComponentsInChildren<MeshFilter>(true)){var r=f.GetComponent<Renderer>();if(!f.sharedMesh||!r||!r.enabled)continue;bool on=true;for(var t=f.transform;t!=m;t=t.parent)on&=t.gameObject.activeSelf;if(!on)continue;
    var q=f.sharedMesh.bounds;for(int i=0;i<8;i++){var p=m.InverseTransformPoint(f.transform.TransformPoint(q.center+Vector3.Scale(q.extents,new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1))));a=Vector3.Min(a,p);b=Vector3.Max(b,p);}}
   return new Bounds((a+b)/2,b-a);}
  /// One missile of a stock mount, moved so that the middle of its box sits at the given place.
  static MountedMissile Seat(MountedMissile one,Transform to,Vector3 at,float turn,int order,int number){
   var m=Obj.Instantiate(one.gameObject,to,false).GetComponent<MountedMissile>();m.name=one.name+"_"+number;m.priority=order;foreach(var c in m.GetComponentsInChildren<Collider>(true))Obj.DestroyImmediate(c);      // they lie inside the jet's own hull
   var q=Quaternion.Euler(0,0,turn);m.transform.localRotation=q;m.transform.localPosition=at-q*Vector3.Scale(Box(one.transform).center,one.transform.localScale);return m;}      // one bomb of another mod hangs in its rack at 0.7 of its size
  /// A launcher or rack with its missiles, from the list in KR74.json. With a number only that many hang on it, those that leave first.
  static WeaponMount Build(JToken q,WeaponMount src,int only=0){
   var key=(string)q["key"]+(only>0?"_x"+only:"");var at=jet.Find((string)q["at"]).transform;var body=jet.Root.transform;var one=src.prefab.GetComponentInChildren<MountedMissile>(true);var box=Box(one.transform);var o=Graft.V(q["origin"]);
   var root=new GameObject(key);root.transform.SetParent(bank,false);var hold=new GameObject("rack").transform;hold.SetParent(root.transform,false);
   hold.localPosition=at.InverseTransformPoint(body.TransformPoint(o));hold.localRotation=Quaternion.Inverse(at.rotation)*body.rotation;                  // the hanging points of the KR-67 lean forward a little
   var rack=root.AddComponent<Rack>();var low=new List<Transform>();var fold=new List<float>();var after=new List<int>();var lod=new List<Renderer>();var seats=new List<MountedMissile>();
   foreach(var p in q["parts"]){
    var g=new GameObject((string)p["name"]);g.transform.SetParent(hold,false);g.transform.localPosition=Graft.V(p["position"]);lod.Add(Show(g,p));
    if(p["turns"]!=null){if((string)p["turns"]=="R")rack.twin=g.transform;else rack.turn=g.transform;}if(p["after"]!=null){low.Add(g.transform);after.Add((int)p["after"]);fold.Add((float)p["fold"]);}}
   foreach(var s in q["stations"]){
    if(only>0&&(int)s["order"]>=only)continue;
    var p=Graft.V(s["position"]);var m=Seat(one,(string)s["shaft"]=="R"?rack.twin:rack.turn?rack.turn:hold,p,(float)s["turn"],(int)s["order"],seats.Count);seats.Add(m);
    float y=o.y+(rack.turn?-new Vector2(p.x,p.y).magnitude:p.y);
    Graft.Set(m,"railDirection",Enum.ToObject(Graft.Field(typeof(MountedMissile),"railDirection").FieldType,1));Graft.Set(m,"railLength",y-Belly+box.extents.y*one.transform.localScale.y+Free);Graft.Set(m,"railSpeed",Mathf.Max(5,Graft.Get<float>(one,"railSpeed")));Graft.Set(m,"railDelay",0f);
    Graft.Set(m,"bayDoors",new BayDoor[0]);Graft.Set(m,"deployVolume",.5f);
    if(rack.turn){Graft.Set(m,"rotaryTransform",rack.turn);Graft.Set(m,"rotaryDegrees",(float)s["step"]);Graft.Set(m,"rotarySpeed",180f);Graft.Set(m,"rotaryDelay",.1f);}
    if(!m.GetComponentInChildren<LODGroup>(true))lod.AddRange(m.GetComponentsInChildren<Renderer>(true));}
   rack.seats=seats.ToArray();rack.low=low.ToArray();rack.fold=fold.ToArray();rack.after=after.ToArray();
   var l=root.AddComponent<LODGroup>();l.SetLODs(new[]{new LOD(.02f,lod.ToArray())});l.RecalculateBounds();
   var w=Obj.Instantiate(src);w.prefab=root;w.missileBay=true;w.sortWeapons=true;w.emptyMass=(float)q["empty"];Register(w,key);w.Initialize();Count(w,seats.Count);stockOf[w]=((JArray)q["replaces"]??new JArray()).Select(k=>Stock((string)k)).Where(x=>x).Append(src).Distinct().ToArray();return w;}
  /// The game counts only what is switched on, and everything of ours waits in a shelf that is off.
  static void Count(WeaponMount w,int n){w.ammo=n;w.mass=w.emptyMass+n*w.info.massPerRound;w.mountName=n>1?w.info.weaponName+" x"+n:w.info.weaponName;}
 }
}
