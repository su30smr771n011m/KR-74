using System;using System.Collections.Generic;using System.Linq;using HarmonyLib;using Newtonsoft.Json.Linq;using UnityEngine;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// The 35 mm, the jamming pod for the wing tips, the stealth weapon pods, and the stations that carry them.
 static partial class Arms {
  public static readonly List<HardpointSet> Sets=new List<HardpointSet>();static GameObject donor;static Encyclopedia enc;static Transform bank;static Jet jet;
  static readonly Dictionary<string,WeaponMount> made=new Dictionary<string,WeaponMount>();public const string Front="Forward Weapon Bay",Rear="Rear Weapon Bay";
  /// What the KR-67 calls each station. The page of this jet has ten columns, the long names of the wing stations would touch each other there.
  static readonly Dictionary<HardpointSet,string> once=new Dictionary<HardpointSet,string>();
  /// The stock racks behind ours. A mission that forbids a stock rack forbids ours as well.
  static readonly Dictionary<WeaponMount,WeaponMount[]> stockOf=new Dictionary<WeaponMount,WeaponMount[]>();
  public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(typeof(FactionHQ),"OnMissionLoad"),postfix:new HarmonyMethod(typeof(Arms),nameof(Rules)));
  /// Some missions forbid aircraft or weapons. Where the KR-67 may not fly the KR-74 stays out too, and a store of ours is forbidden together with the stock one that it stands in for.
  /// This runs on the host while the mission loads. The lists then go to everybody who joins, and the game's own checks do the rest.
  static void Rules(FactionHQ __instance){
   try{
    if(!Plugin.Limits.Value||!Plugin.Definition)return;var a=__instance.restrictedAircraft;var w=__instance.restrictedWeapons;
    if(a.Contains("Multirole1")&&!a.Contains(Plugin.Definition.jsonKey))a.Add(Plugin.Definition.jsonKey);
    foreach(var o in stockOf)if(o.Key&&!w.Contains(o.Key.name)&&o.Value.Any(m=>m&&w.Contains(m.name)))w.Add(o.Key.name);}
   catch(Exception e){Plugin.Log.LogError(e);}}
  static WeaponMount Stock(string key)=>Encyclopedia.WeaponLookup.TryGetValue(key,out var m)?m:null;
  static WeaponMount Mount(string key)=>key==""?null:made.TryGetValue(key,out var m)?m:Stock(key)??throw new KeyNotFoundException("the game has no weapon "+key);
  static void Register(WeaponMount w,string key){
   w.name=w.jsonKey=key;Graft.Set(w,"disabled",false);enc.weaponMounts.RemoveAll(x=>x&&x.jsonKey==key);enc.weaponMounts.Add(w);Encyclopedia.WeaponLookup[key]=w;((INetworkDefinition)w).LookupIndex=enc.IndexLookup.Count;enc.IndexLookup.Add(w);made[key]=w;}
  public static void Make(Encyclopedia e,Transform b,Jet j,GameObject from){
   enc=e;bank=b;jet=j;donor=from;made.Clear();stockOf.Clear();Sets.Clear();once.Clear();round=null;five=null;var q=Files.Data["stations"];
   Gun(q["mounts"].First(m=>(string)m["jsonKey"]=="KR74_gun35_internal"));Jammer(q["mounts"].First(m=>(string)m["jsonKey"]=="KR74_tip_ew"));
   gone.Clear();foreach(var r in Files.Data["racks"].Where(r=>(bool?)r["late"]!=true&&(bool?)r["mod"]!=true)){var src=Stock((string)r["source"])??throw new KeyNotFoundException("the game has no weapon "+r["source"]);Build(r,src);foreach(var n in Few(r))Build(r,src,n);}
   var wm=j.Root.GetComponentInChildren<WeaponManager>(true);var all=wm.hardpointSets.ToList();
   foreach(var s in all){s.weaponOptions=s.weaponOptions.ToList();s.precludingHardpointSets=(s.precludingHardpointSets??new List<byte>()).ToList();}
   BayDoor[] Doors(JToken l)=>l.Select(d=>j.Find((string)d).GetComponent<BayDoor>()).ToArray();
   foreach(var c in q["changed"]){
    var s=all.First(x=>x.name==(string)c["set"]);if(c["weaponOptions"]!=null)s.weaponOptions=c["weaponOptions"].Select(k=>Mount((string)k)).ToList();if(c["first"]!=null)s.weaponOptions.InsertRange(1,c["first"].Select(k=>Mount((string)k)));
    if(c["pylonOptions"]!=null)Pylons(s.hardpoints[0],c["pylonOptions"].Select(o=>(Mount((string)o["mount"]),j.Find((string)o["renderer"]).GetComponent<Renderer>())),true);
    if(c["hardpoint"]!=null){var h=s.hardpoints[0];h.bayDoors=Doors(c["hardpoint"]["bayDoors"]);h.doorOpenDuration=(float)c["hardpoint"]["doorOpenDuration"];}}
   foreach(var n in q["new"]){
    var h=n["hardpoint"];var p=new Hardpoint{transform=j.Find((string)h["transform"]).transform,part=j.Find((string)h["part"]).GetComponent<UnitPart>(),bayDoors=Doors(h["bayDoors"]),doorOpenDuration=(float)h["doorOpenDuration"],BuiltInWeapons=new Weapon[0],BuiltInTurrets=new Turret[0],HardpointIndex=(int)h["HardpointIndex"]};
    Pylons(p,h["pylonOptions"].Select(o=>(Mount((string)o["mount"]),j.Find((string)o["renderer"]).GetComponent<Renderer>())));
    if((string)h["Plug"]!=null)Graft.Set(p,"Plug",j.Find((string)h["Plug"]).GetComponent<Renderer>());                                     // drawn while nothing hangs here
    var tip=((string)n["name"]).EndsWith("Tip");var hs=new HardpointSet{name=(string)n["name"],precludingHardpointSets=new List<byte>(),SymmetryWithPrev=((string)n["name"]).StartsWith("Right"),SymmetryName=tip?"Wing Tips":"",weaponOptions=n["weaponOptions"].Select(k=>Mount((string)k)).ToList(),hardpoints=new List<Hardpoint>{p}};
    // a station in the middle of the list moves the numbers behind it. Two stations that shut each other out each name the other, as on the AB-4
    int at=n["after"]==null?all.Count:all.FindIndex(x=>x.name==(string)n["after"])+1;foreach(var s in all)for(int k=0;k<s.precludingHardpointSets.Count;k++)if(s.precludingHardpointSets[k]>=at)s.precludingHardpointSets[k]++;
    all.Insert(at,hs);if(n["shuts_out"]!=null)foreach(var o in n["shuts_out"]){int k=all.FindIndex(x=>x.name==(string)o);hs.precludingHardpointSets.Add((byte)k);all[k].precludingHardpointSets.Add((byte)at);}}
   foreach(var s in all)once[s]=s.name;foreach(var c in q["changed"].Where(c=>c["name"]!=null))all.First(x=>x.name==(string)c["set"]).name=(string)c["name"];
   wm.hardpointSets=all.ToArray();Sets.AddRange(all);foreach(var r in Files.Data["racks"].Where(r=>made.ContainsKey((string)r["key"])))Clear(r);if(((JArray)Files.Data["pods"]).Count>0)foreach(var l in Files.Data["podloads"].Where(l=>(bool?)l["late"]!=true&&(bool?)l["mod"]!=true))Pod(l,Stock((string)l["mount"])??throw new KeyNotFoundException("the game has no weapon "+l["mount"]));}
  /// Every weapon of the main bays hangs on our own launcher or rack, except the infrared missiles. Here the stock racks go out that ours replace, only on this aircraft and only where ours is really there.
  static readonly Dictionary<HardpointSet,HashSet<string>> gone=new Dictionary<HardpointSet,HashSet<string>>();
  static HardpointSet Bay(JToken r)=>Sets.First(s=>once[s]==((string)r["at"]=="weaponBay_F"?Front:(string)r["at"]=="weaponBay_R"?Rear:"Combined Weapon Bays"));
  static void Clear(JToken r){
   if(!(r["replaces"] is JArray l)||l.Count==0)return;var s=Bay(r);if(!gone.TryGetValue(s,out var g))gone[s]=g=new HashSet<string>();foreach(var k in l)g.Add((string)k);s.weaponOptions.RemoveAll(w=>w&&g.Contains(w.jsonKey));}
  /// Nuclear bombs need one warhead each from the airfield. So the launcher also comes with one or two of them, as the stock racks did.
  static IEnumerable<int> Few(JToken r)=>r["few"] is JArray l?l.Select(x=>(int)x):Enumerable.Empty<int>();
  /// Weapons that other mods bring: our launcher takes the missile from the rack of that mod. Without the mod there is no launcher.
  public static int Theirs(){
   if(Sets.Count==0)return 0;int n=0;
   foreach(var r in Files.Data["racks"].Where(r=>(bool?)r["mod"]==true&&!made.ContainsKey((string)r["key"]))){
    var src=Stock((string)r["source"]);if(!src||!src.prefab||!src.info||!src.prefab.GetComponentInChildren<MountedMissile>(true))continue;
    try{var w=Build(r,src);Bay(r).weaponOptions.Insert(1,w);Clear(r);n++;}catch(Exception e){Plugin.Log.LogError("no launcher for "+r["weapon"]+", its own rack stays. "+e);}}
   if(((JArray)Files.Data["pods"]).Count>0)foreach(var l in Files.Data["podloads"].Where(l=>(bool?)l["mod"]==true&&!made.ContainsKey("KR74_pod_"+l["key"]))){
    var src=Stock((string)l["mount"]);if(!src||!src.prefab||!src.info||!src.prefab.GetComponentInChildren<MountedMissile>(true))continue;
    try{Pod(l,src);n++;}catch(Exception e){Plugin.Log.LogError("no stealth pod for "+l["weapon"]+". "+e);}}
   return n;}
  static WeaponMount round;
  /// The AAM-30 comes when the mods that Blueprinter loads are in the game. Then its launchers go to the top of both bays, and its pod to the wings.
  public static bool Late(){
   var src=Stock("IFRIT_AAM30_fore");if(round||!src||Sets.Count==0)return false;round=src;
   foreach(var s in Sets.Where(s=>s.name==Front||s.name==Rear))s.weaponOptions.RemoveAll(w=>w&&w.jsonKey.StartsWith("IFRIT_AAM30"));                      // racks for the bay of another aircraft
   foreach(var r in Files.Data["racks"].Where(r=>(bool?)r["late"]==true)){var w=Build(r,src);stockOf[w]=new[]{src,Stock("AAM2_triple_internal")};Sets.First(s=>s.name==((string)r["at"]=="weaponBay_F"?Front:Rear)).weaponOptions.Insert(1,w);}
   foreach(var l in Files.Data["podloads"].Where(l=>(bool?)l["late"]==true))Pod(l,src);return true;}
  /// Which part of the aircraft is drawn for which store.
  static void Pylons(Hardpoint p,IEnumerable<(WeaponMount mount,Renderer renderer)> list,bool keep=false){
   var f=Graft.Field(typeof(Hardpoint),"pylonOptions");var et=f.FieldType.GetElementType();var l=list.Select(x=>{var o=Activator.CreateInstance(et,true);Graft.Set(o,"mount",x.mount);Graft.Set(o,"renderer",x.renderer);return o;}).ToList();
   if(keep)foreach(var o in (Array)f.GetValue(p))l.Add(o);var a=Array.CreateInstance(et,l.Count);for(int i=0;i<l.Count;i++)a.SetValue(l[i],i);f.SetValue(p,a);}
  /// Some mods copy every rack of a stock missile for a missile of their own: the KR-67's rack and our launcher. Then the copy of the stock rack goes out like its original.
  static void Copies(){
   foreach(var r in Files.Data["racks"].Where(r=>r["replaces"] is JArray l&&l.Count>0&&made.ContainsKey((string)r["key"]))){
    var s=Bay(r);var key=(string)r["key"];if(!gone.TryGetValue(s,out var g))continue;
    foreach(var head in s.weaponOptions.Where(w=>w&&w.jsonKey!=null&&w.jsonKey.Length>key.Length&&w.jsonKey.EndsWith(key)).Select(w=>w.jsonKey.Substring(0,w.jsonKey.Length-key.Length)).ToList())
     foreach(var k in r["replaces"])if(g.Add(head+(string)k))s.weaponOptions.RemoveAll(w=>w&&w.jsonKey==head+(string)k);}}
  /// Stores that other mods add to the KR-67 fit here too. They often come after us, so look again with every scene.
  public static int Follow(){
   if(!donor||Sets.Count==0)return 0;int n=Theirs();Copies();var theirs=donor.GetComponentInChildren<WeaponManager>(true).hardpointSets;
   foreach(var t in theirs.Skip(1)){var s=Sets.FirstOrDefault(x=>once[x]==t.name);if(s!=null)foreach(var w in t.weaponOptions)if(w&&!s.weaponOptions.Contains(w)&&!(gone.TryGetValue(s,out var g)&&g.Contains(w.jsonKey))&&!((s.name==Front||s.name==Rear)&&w.jsonKey.StartsWith("IFRIT_AAM30"))&&!(five&&w.jsonKey=="IFRIT_Gladius")){s.weaponOptions.Add(w);n++;}}
   if(five)foreach(var s in Sets.Where(s=>s.name=="Side Weapon Bays"||s.name.EndsWith("Wing Tip")))if(!s.weaponOptions.Contains(five)){
    s.weaponOptions.Add(five);if(s.name.EndsWith("Wing Tip"))Pylons(s.hardpoints[0],new[]{(five,TipBay(s.name.StartsWith("Left")?"L":"R",five.jsonKey))},true);n++;}
   return n;}
  static WeaponMount five;
  /// The IRM-S5 of the weapons pack, for the side bays and the bays on the wing tips, beside the IRM-S2. It leaves them the same way: pushed out downwards, then the motor. The pack's own inside mount fires straight ahead, here that would be into the wall of the bay.
  public static bool Heat(){
   var src=Stock("Aryx_SRIRM1_Single_Internal");var like=Stock("AAM3_single_internal");if(five||!src||!src.prefab||!like||Sets.Count==0)return false;
   var p=Obj.Instantiate(src.prefab,bank,false);p.name="KR74_IRMS5_internal";var m=p.GetComponentInChildren<MountedMissile>(true);var a=like.prefab.GetComponentInChildren<MountedMissile>(true);if(!m||!a)return false;
   foreach(var f in new[]{"railDirection","railLength","railSpeed","railDelay","doorOpenDuration"})Graft.Set(m,f,Graft.Field(typeof(MountedMissile),f).GetValue(a));m.transform.localPosition=a.transform.localPosition;
   var w=Obj.Instantiate(src);w.prefab=p;w.missileBay=true;Register(w,p.name);w.mountName=src.mountName;stockOf[w]=new[]{src};five=w;return true;}
  /// Every store needs a renderer of its own to show the tip bay, because entries that share one switch each other off.
  static Renderer TipBay(string side,string key){
   var a=jet.Find("tip_bay_"+side);var g=new GameObject("tip_bay_"+side+"_"+key);g.transform.SetParent(a.transform.parent,false);g.transform.localPosition=a.transform.localPosition;g.transform.localRotation=a.transform.localRotation;g.layer=a.layer;
   var r=g.AddComponent<MeshRenderer>();r.enabled=false;var f=a.GetComponent<FollowRenderer>();f.also=(f.also??new Renderer[0]).Append(r).ToArray();return r;}
  static void Gun(JToken q){
   var src=Stock((string)q["copy_of"]);var p=Obj.Instantiate(src.prefab,bank,false);p.name=(string)q["jsonKey"];var g=p.GetComponentInChildren<Gun>(true);var v=q["gun"];
   var i=Obj.Instantiate(src.info);i.name="KR74_gun35_info";i.weaponName="35mm Autocannon";i.weaponIcon=Files.Pic("KR74_gunicon.png",true);i.shortName="35MM HEI-T";i.description="A single 35mm autocannon behind a flap in the right side of the nose. Fires high explosive incendiary shells with a tracer that burst on impact, effective against aircraft, light vehicles and buildings.";
   foreach(var f in (JObject)q["info"])Graft.Put(i,f.Key,f.Value,null);i.costPerRound=.00012f;i.effectiveness.antiSurface=.45f;i.effectiveness.antiAir=.5f;
   foreach(var k in new[]{"fireRate","magazineCapacity","bulletSpread","bulletSelfDestruct","recoilImpulse"})Graft.Put(g,k,v[k],null);
   g.info=i;Graft.Set(g,"tracerColor",new Color(32,14,1));Graft.Set(g,"tracerSize",2.4f);Graft.Set(g,"tracerRatio",0);      // 0: every round shows its tracer, from the first one on
   var m=Graft.Get<Transform[]>(g,"muzzles")[0];m.localPosition=Graft.V(v["muzzle_localPosition"]);
   // the bigger bursts of the 57 mm
   var guns=enc.weaponMounts.Where(w=>w&&w.prefab).SelectMany(w=>w.prefab.GetComponentsInChildren<Gun>(true)).Where(x=>x.info).ToList();
   var big=guns.FirstOrDefault(x=>x.info.name=="Gun57mm_Aerial");if(big)foreach(var n in new[]{"impactEffectGround","impactEffectConcrete","impactEffectArmor","impactEffectWater"}){var h=Graft.Get<GameObject>(big,n);if(h)Graft.Set(g,n,h);}
   // Sound: the recording of the A-19's own 35 mm gun with its start, loop and stop. The loop does not follow the shots, it is made for 1000 rounds a minute at pitch 1, so the pitch goes with the rate of fire
   var a19=Encyclopedia.Lookup.TryGetValue("CAS1",out var br)&&br.unitPrefab?br.unitPrefab.GetComponentsInChildren<Gun>(true).FirstOrDefault(x=>x.info&&x.info.name=="Gun35mm_Autocannon"):null;
   if(!a19)throw new KeyNotFoundException("the A-19's 35 mm gun, the sound comes from it");
   foreach(var n in new[]{"fireSounds","fireStart","fireSustained","fireEnd","volume","pitchVariation","modifyPitch"})Graft.Set(g,n,Graft.Field(typeof(Gun),n).GetValue(a19));Graft.Set(g,"pitch",(float)v["fireRate"]/1000f);
   var sa=a19.GetComponents<AudioSource>();var so=g.GetComponents<AudioSource>();for(int k=0;k<Math.Min(sa.Length,so.Length);k++)Jet.Sound(sa[k],so[k]);for(int k=sa.Length;k<so.Length;k++)Obj.DestroyImmediate(so[k]);for(int k=so.Length;k<sa.Length;k++)Jet.Sound(sa[k],g.gameObject.AddComponent<AudioSource>());      // two sources: with only one the game would play single shots
   Flash(g,m,Graft.V(v["muzzleSmoke_and_muzzleFlash_localPosition"]));
   var w2=Obj.Instantiate(src);w2.prefab=p;w2.info=i;Register(w2,(string)q["jsonKey"]);w2.Initialize();w2.ammo=(int)q["values"]["ammo"];w2.emptyMass=0;w2.mass=(float)q["values"]["mass"];w2.mountName=(string)q["values"]["mountName"];stockOf[w2]=new[]{src};
   // the other two belts: APHEI-T, one round that pierces and bursts, and HVAP-T, which only pierces
   // A round hits or it misses, HEI goes off on impact. No shell bursts in the air, neither beside a target (proximityTimer, came over with the VL-62's 35 mm) nor at the end of its flight
   Graft.Set(g,"proximityTimer",false);Graft.Set(g,"selfDestructEffect",null);var small=guns.FirstOrDefault(x=>x.info.name=="Gun20mm_Rotary");
   var fx=new[]{"impactEffectGround","impactEffectConcrete","impactEffectArmor","impactEffectWater"};
   foreach(var b in q["belts"]){
    var key=(string)b["jsonKey"];var o=Obj.Instantiate(p,bank,false);o.name=key;var u=o.GetComponentInChildren<Gun>(true);var x=Obj.Instantiate(i);x.name=key+"_info";
    foreach(var f in (JObject)b["info"])Graft.Put(x,f.Key,f.Value,null);x.effectiveness.antiSurface=(float)b["surface"];x.effectiveness.antiAir=(float)b["air"];
    int n=(int)b["ammo"];u.info=x;Graft.Set(u,"magazineCapacity",n);
    if(x.blastDamage>0)foreach(var k in fx){var h=Graft.Get<GameObject>(a19,k);if(h)Graft.Set(u,k,h);}      // a smaller charge than the HEI-T: the bursts of the A-19's 35 mm
    else{Graft.Set(u,"bulletSelfDestruct",25f);Graft.Set(u,"tracerColor",new Color(5,40,6));if(small){GameObject H(string k)=>Graft.Get<GameObject>(small,k);
     Graft.Set(u,fx[0],Solid(H(fx[0]),"sparks"));Graft.Set(u,fx[1],Solid(H(fx[1]),"sparks","flash"));Graft.Set(u,fx[2],Solid(H(fx[2])));Graft.Set(u,fx[3],H(fx[3]));}}
    var w=Obj.Instantiate(src);w.prefab=o;w.info=x;Register(w,key);w.Initialize();w.ammo=n;w.emptyMass=0;w.mass=520+1.6f*n;w.mountName=(string)b["mountName"];stockOf[w]=new[]{src};}}
  /// The hit of a round without a charge: a stock hit without the crack of the explosive shell and without the bright parts named in drop. Sparks on armor stay, steel on steel makes them.
  static GameObject Solid(GameObject src,params string[] drop){
   if(!src)return src;var g=Obj.Instantiate(src,bank,false);g.name=src.name+"_KR74";
   foreach(var s in g.GetComponents<RandomSound>())if(Graft.Get<AudioClip[]>(s,"clips").Any(c=>c&&c.name.StartsWith("20mm")))Obj.DestroyImmediate(s);
   foreach(var n in drop){var c=g.transform.Find(n);if(c)Obj.DestroyImmediate(c.gameObject);}
   foreach(var l in g.GetComponents<SetGlobalParticles>())Graft.Get<List<ParticleSystem>>(l,"systems").RemoveAll(x=>!x);
   return g;}
  /// Muzzle flash of the AeroSentry, as on the VL-62. Smoke stays behind in the air, the flash stays on the muzzle.
  static void Flash(Gun gun,Transform muzzle,Vector3 back){
   var don=Encyclopedia.Lookup.TryGetValue("SPAAG1",out var u)&&u.unitPrefab?u.unitPrefab.GetComponentsInChildren<Gun>(true).FirstOrDefault(q=>Graft.Get<ParticleSystem[]>(q,"muzzleParticles").Any(p=>p&&p.name=="muzzleFlashL")):null;
   if(!don){foreach(Transform c in muzzle)c.localPosition=back;return;}
   var ps=Graft.Get<ParticleSystem[]>(don,"muzzleParticles");
   foreach(var c in muzzle.Cast<Transform>().ToArray())Obj.DestroyImmediate(c.gameObject);
   Transform Take(string n){var f=ps.First(p=>p&&p.name==n).transform;var t=Obj.Instantiate(f.gameObject,muzzle,false).transform;t.name="KR74_"+n;t.localPosition=back;t.localRotation=f.localRotation;return t;}
   var flash=Take("muzzleFlashL");var smoke=Take("muzzle_L");foreach(var c in smoke.Cast<Transform>().ToArray())if(!c.GetComponent<ParticleSystem>())Obj.DestroyImmediate(c.gameObject);
   Graft.Set(gun,"muzzleParticles",new[]{smoke.GetComponent<ParticleSystem>(),flash.GetComponent<ParticleSystem>()});
   var s=gun.GetComponent<SetGlobalParticles>();if(!s)s=gun.gameObject.AddComponent<SetGlobalParticles>();Graft.Set(s,"systems",new List<ParticleSystem>{smoke.GetComponent<ParticleSystem>()});}
  static void Jammer(JToken q){
   var src=Stock("ECMPod1");var g=new GameObject("KR74_tip_ew");g.transform.SetParent(bank,false);g.layer=14;var r=Graft.Clone(src.prefab.GetComponent<RadarJammer>(),g);foreach(var f in (JObject)q["jammer"])Graft.Put(r,f.Key,f.Value,null);
   // the attacking half: the jamming pod of the EW-25 with its own numbers, chosen as a weapon. Both halves draw on the power store of the jet
   var ew=Stock("JammingPod1");var a=q["attack"];var j=Graft.Clone(ew.prefab.GetComponentInChildren<JammingPod>(true),g);var beam=new GameObject("KR74_tip_ew_beam").transform;beam.SetParent(g.transform,false);
   Graft.Set(j,"directionTransform",beam);Graft.Set(j,"power",(float)a["power"]);Graft.Set(j,"rangeFalloff",new AnimationCurve(new Keyframe(0,1,0,0),new Keyframe((float)a["reach"],0,0,0)));
   var i=Obj.Instantiate(ew.info);i.name="KR74_tip_ew_info";i.weaponName="Wing Tip ECM Pod";i.shortName="ECM POD";i.weaponIcon=Files.Pic("KR74_tipicon.png",true);i.useWeaponDoors=false;Graft.Put(i,"targetRequirements.maxRange",a["maxRange"],null);
   i.description=$"Electronic warfare pod for one wing tip. As a countermeasure it defends the aircraft against radar guided missiles. Selected as a weapon it blinds one targeted radar per pod at ranges of up to {(float)a["maxRange"]/1000:F0}km. Both draw on the same power supply.";Graft.Set(j,"info",i);
   var w=Obj.Instantiate(src);w.prefab=g;w.colorable=false;w.info=i;w.ammo=1;w.GroundSafety=ew.GroundSafety;Register(w,"KR74_tip_ew");stockOf[w]=new[]{src,ew};w.mountName="Wing tip ECM";w.description=i.description;
   var v=q["values"];w.emptyMass=(float)v["emptyMass"];w.mass=w.emptyMass;w.emptyDrag=w.drag=(float)v["emptyDrag"];w.emptyRCS=w.RCS=(float)v["emptyRCS"];}
  /// Closed pods for the wing pylons: a flat shell with two doors, the stock missiles inside. Painted in the sheet of the jet, so every skin fits.
  static void Pod(JToken l,WeaponMount src){
   var parts=(JArray)Files.Data["pods"];var v=Files.Data["podvalues"];var sound=jet.Find("sideBayDoor_R_hinge2").GetComponent<BayDoor>();
   var key="KR74_pod_"+l["key"];var root=new GameObject(key);root.transform.SetParent(bank,false);var at=new Dictionary<string,Transform>{{"KR74_pod",root.transform}};var skin=new List<Renderer>();var doors=new List<BayDoor>();
   foreach(var o in parts){
    var path=(string)o["path"];if(path=="KR74_pod"||((string)o["name"]).StartsWith("pod_fairing"))continue;
    var g=new GameObject((string)o["name"]);var t=g.transform;t.SetParent(at[(string)o["parent"]],false);t.localPosition=Graft.V(o["position"]);t.localRotation=Graft.Q(o["rotation"]);at[g.name]=t;
    if(o["mesh"]!=null){var r=Show(g,o);if(((string)o["materials"][0])=="KR74_skin")skin.Add(r);}
    if(g.name.EndsWith("_hinge2")){var d=Graft.Clone(sound,g);Graft.Set(d,"hingeAngle",g.name.Contains("_R_")?90f:-90f);Graft.Set(d,"openSpeed",4f);Graft.Set(d,"closeSpeed",2f);
     var a=Graft.Get<AudioSource>(sound,"doorAudioSource");if(a){var b=g.AddComponent<AudioSource>();Jet.Sound(a,b);Graft.Set(d,"doorAudioSource",b);}doors.Add(d);}}
   var seats=new List<MountedMissile>();
   if(l["seats"] is JArray free){                                 // every missile has a place of its own, order 0 leaves first. The rail is long enough that nothing opens its wings between the doors
    var one=src.prefab.GetComponentInChildren<MountedMissile>(true);
    foreach(var q in free){var x=Seat(one,root.transform,new Vector3((float)q["side"],(float)q["up"],(float)q["forward"]),0,(int)q["order"],seats.Count);
     Graft.Set(x,"railDirection",Enum.ToObject(Graft.Field(typeof(MountedMissile),"railDirection").FieldType,1));Graft.Set(x,"railLength",(float)q["railLength"]);Graft.Set(x,"railSpeed",Mathf.Max(5,Graft.Get<float>(one,"railSpeed")));Graft.Set(x,"railDelay",0f);
     Graft.Set(x,"bayDoors",doors.ToArray());Graft.Set(x,"deployVolume",.5f);seats.Add(x);}}
   var up=l["up"] is JArray?l["up"].Select(x=>(float)x).ToArray():l["up"]!=null?new[]{(float)l["up"]}:new float[0];
   for(int i=up.Length-1;i>=0;i--){                               // lowest row first, it has to leave first
    MountedMissile[] m;int order=up.Length-1-i;
    if(l["side"]!=null){var one=src.prefab.GetComponentInChildren<MountedMissile>(true);float x=(float)l["side"];m=new[]{-x,x}.Select((q,k)=>Seat(one,root.transform,new Vector3(q,up[i],(float)l["forward"]),0,order,i*2+k)).ToArray();}
    else{
     var s=Obj.Instantiate(src.prefab,root.transform,false);s.name=src.prefab.name+"_"+i;s.transform.localPosition=new Vector3(0,up[i],(float)l["forward"]);m=s.GetComponentsInChildren<MountedMissile>(true);
     if((bool?)l["one"]==true){for(int k=1;k<m.Length;k++)Obj.DestroyImmediate(m[k].gameObject);m[0].transform.localPosition=Vector3.zero;m=new[]{m[0]};}}
    foreach(var x in m){Graft.Set(x,"bayDoors",doors.ToArray());x.priority=order;seats.Add(x);}}
   root.AddComponent<Rack>().seats=seats.ToArray();                // they wait for the doors, like those in the bays
   var c=root.AddComponent<ColorableMount>();Graft.Set(c,"colorableRenderers",new Renderer[0]);Graft.Set(c,"skinnableRenderers",skin.ToArray());
   var w=Obj.Instantiate(src);w.prefab=root;w.emptyMass=(float)v["emptyMass"];w.emptyDrag=w.drag=(float)v["emptyDrag"];w.emptyRCS=w.RCS=(float)v["emptyRCS"];w.missileBay=true;Register(w,key);w.Initialize();Count(w,seats.Count);w.mountName="Stealth Pod: "+w.mountName;stockOf[w]=src==round?new[]{src,Stock("AAM2_triple_internal")}:new[]{src};
   foreach(var s in Sets.Where(s=>once[s].EndsWith("Wing Pylons"))){s.weaponOptions.Add(w);foreach(var h in s.hardpoints){
    // each wing station has a fairing of its own that carries the pod. Stations share the part of the wing they hang on, the fairing's mesh is in that part's space. One object for each load: entries that share one switch each other off
    var n=h.transform.name;n=n.Substring(n.Length-2);var o=parts.First(x=>(string)x["name"]=="pod_fairing_"+n);var g=new GameObject("pod_fairing_"+n+"_"+l["key"]);g.transform.SetParent(jet.Find("wing"+n[1]+"_"+n[0]).transform,false);var r=Show(g,o);g.layer=14;r.enabled=false;
    Pylons(h,new[]{(w,(Renderer)r)},true);Graft.Get<DamageMaterial>(h.part,"damageMaterial").renderers.Add(r);}}}
  static MeshRenderer Show(GameObject g,JToken o){g.AddComponent<MeshFilter>().sharedMesh=Files.Mesh((string)o["mesh"]);var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=o["materials"].Select(m=>jet.Mat((string)m)).ToArray();return r;}
 }
}
