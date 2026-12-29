using System;using System.Collections.Generic;using System.Linq;using Newtonsoft.Json.Linq;using UnityEngine;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// Turns a copy of the KR-67's prefab into the KR-74 with the lists in KR74.json.
 sealed class Jet {
  public readonly GameObject Root;readonly Dictionary<string,Transform> at=new Dictionary<string,Transform>();readonly Dictionary<string,List<GameObject>> named=new Dictionary<string,List<GameObject>>();
  readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
  public static Material Skin;
  public GameObject Find(string n){
   if(n=="Multirole1")return Root;if(at.TryGetValue(n,out var t))return t.gameObject;
   if(!named.TryGetValue(n,out var l))throw new KeyNotFoundException("no object "+n);if(l.Count==1)return l[0];var top=l.FirstOrDefault(a=>l.All(b=>b.transform.IsChildOf(a.transform)));return top?top:throw new InvalidOperationException(n+" is there "+l.Count+" times");}
  void Name(string path,Transform t){at[path]=t;var n=t.name;if(!named.TryGetValue(n,out var l))named[n]=l=new List<GameObject>();l.Add(t.gameObject);}
  static void Flat(Transform t,List<Transform> to){to.Add(t);foreach(Transform c in t)Flat(c,to);}
  public Jet(GameObject donor,Transform bank){
   Root=Obj.Instantiate(donor,bank,false);Root.name="KR74";
   var O=(JArray)Files.Data["objects"];var old=new List<Transform>();Flat(Root.transform,old);var stock=O.Where(o=>o["new"]==null).ToList();
   if(old.Count!=stock.Count)throw new InvalidOperationException("the KR-67 has "+old.Count+" objects, expected "+stock.Count+". Another mod or a game update changed it");
   foreach(var r in Root.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)if(m&&!mats.ContainsKey(m.name))mats[m.name]=m;
   for(int i=0;i<old.Count;i++){var p=(string)stock[i]["path"];var n=p.Substring(p.LastIndexOf('/')+1);if(i>0&&old[i].name!=n)throw new InvalidOperationException("object "+i+" of the KR-67 is "+old[i].name+", expected "+n);Name(p,old[i]);}
   // new objects, parents first. A copy brings its children along
   foreach(var o in O.Where(o=>o["new"]!=null)){
    var p=(string)o["path"];var n=p.Substring(p.LastIndexOf('/')+1);var up=at[(string)o["parent"]];Transform t;
    if(p.EndsWith("/EjectionSeat_rear"))t=up.Find("EjectionSeat");
    else if(o["copy_of"]!=null)t=Obj.Instantiate(at[(string)o["copy_of"]].gameObject,up,false).transform;
    else{t=new GameObject(n).transform;t.SetParent(up,false);}
    t.name=n;Name(p,t);}
   Paint();
   foreach(var o in O){
    var t=at[(string)o["path"]];var up=(string)o["parent"];if(up!=null&&t.parent!=at[up])t.SetParent(at[up],false);
    if(up!=null){t.localPosition=Graft.V(o["position"]);t.localRotation=Graft.Q(o["rotation"]);t.localScale=Graft.V(o["scale"]);}
    var g=t.gameObject;g.layer=(int)o["layer"];g.SetActive((bool?)o["active"]??true);
    var mesh=(string)o["mesh"];
    if(mesh=="none"){var f=g.GetComponent<MeshFilter>();if(f)f.sharedMesh=null;}
    else if(mesh!=null&&mesh!="stock"){
     var f=g.GetComponent<MeshFilter>();if(!f)f=g.AddComponent<MeshFilter>();var r=g.GetComponent<MeshRenderer>();if(!r)r=g.AddComponent<MeshRenderer>();
     f.sharedMesh=Files.Mesh(mesh);if(o["materials"]!=null)r.sharedMaterials=o["materials"].Select(m=>Mat((string)m)).ToArray();
     // an object of the KR-67 starts the way it does in the game: the detailed cockpit and the flames stay off until they are needed. Switched on as well, both cockpits were drawn at once and flickered
     r.enabled=(bool?)o["drawn"]??(o["new"]!=null||r.enabled);if((bool?)o["cast_shadows"]==false)r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
    if(o["collider"]!=null){var c=g.GetComponent<MeshCollider>();if(!c)c=g.AddComponent<MeshCollider>();c.sharedMesh=null;c.convex=true;c.sharedMesh=Files.Mesh((string)o["collider"]);}}
   foreach(var c in Files.Data["changes"]){
    var g=Find((string)c["object"]);var k=(string)c["component"];var f=(string)c["field"];
    if(k=="BoxCollider"){var b=g.GetComponent<BoxCollider>();if(f=="m_Center")b.center=Graft.V(c["new"]);else b.size=Graft.V(c["new"]);continue;}
    if(k=="Aircraft"&&f=="pilots")continue;                       // after the new parts are there
    Graft.Put(Comp(g,k),f,c["new"],Find);}
   foreach(var c in Files.Data["components"])Part(c);
   foreach(var c in Files.Data["changes"].Where(c=>(string)c["field"]=="pilots"))Graft.Put(Comp(Root,"Aircraft"),"pilots",c["new"],Find);
   Far();
  }
  static Component Comp(GameObject g,string type){foreach(var c in g.GetComponents<Component>())for(var t=c.GetType();t!=null;t=t.BaseType)if(t.Name==type)return c;throw new MissingComponentException(g.name+" has no "+type);}
  void Part(JToken c){
   var g=Find((string)c["object"]);var v=c["values"];var k=(string)c["component"];
   switch(k){
    case "BayDoor":{var d=Graft.Clone(Find((string)c["copy_of"]).GetComponent<BayDoor>(),g);foreach(var f in (JObject)v)Graft.Put(d,f.Key,f.Value,Find);
     var a=Graft.Get<AudioSource>(d,"doorAudioSource");if(a){var b=g.AddComponent<AudioSource>();Sound(a,b);Graft.Set(d,"doorAudioSource",b);}break;}
    case "Pilot":case "EjectionSeat":foreach(var f in (JObject)v)Graft.Put(Comp(g,k),f.Key,f.Value,Find);break;
    case "BrakeChute":{var s=g.AddComponent<BrakeChute>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "CanopySeat":{var s=g.AddComponent<CanopySeat>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "CanopySheen":{var s=g.AddComponent<CanopySheen>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "FollowRenderer":{var s=g.AddComponent<FollowRenderer>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "RadarFaces":{var s=g.AddComponent<RadarFaces>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "TipLamp":{var s=g.AddComponent<TipLamp>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "GearLinks":{var s=g.AddComponent<GearLinks>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "GearTilt":{var s=g.AddComponent<GearTilt>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "LampGlow":{var s=g.AddComponent<LampGlow>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find); break;}
    case "EngineMap":g.AddComponent<EngineMap>();break;
    case "Spool":{var s=g.AddComponent<Spool>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "BigFlare":BigFlare.Make(g.GetComponent<FlareEjector>(),Root.transform.parent,(JObject)v);break;
    case "FlareTubes":{var s=g.AddComponent<FlareTubes>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "EngineVoice":{if(!Plugin.EngineSound.Value)break;var s=g.AddComponent<EngineVoice>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);var a=Root.GetComponent<Aircraft>();EngineVoice.Hush(a);EngineVoice.Bank.Start(System.IO.Path.Combine(Files.Folder,"KR74.sound"),EngineVoice.Recordings(a));break;}
    case "Eots":{var s=g.AddComponent<Eots>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "Irst":{var s=g.AddComponent<Irst>();foreach(var f in (JObject)v)Graft.Put(s,f.Key,f.Value,Find);break;}
    case "FuelTank":{var t=Graft.Clone(Find((string)c["copy_of"]).GetComponent<FuelTank>(),g);foreach(var f in (JObject)v)Graft.Put(t,f.Key,f.Value,Find);break;}
    default:throw new NotSupportedException(k);}}
  public static void Sound(AudioSource a,AudioSource b){b.outputAudioMixerGroup=a.outputAudioMixerGroup;b.clip=a.clip;b.volume=a.volume;b.pitch=a.pitch;b.loop=a.loop;b.playOnAwake=a.playOnAwake;b.spatialBlend=a.spatialBlend;b.minDistance=a.minDistance;b.maxDistance=a.maxDistance;b.rolloffMode=a.rolloffMode;b.dopplerLevel=a.dopplerLevel;b.spread=a.spread;b.priority=a.priority;b.bypassEffects=a.bypassEffects;b.bypassListenerEffects=a.bypassListenerEffects;if(a.rolloffMode==AudioRolloffMode.Custom)b.SetCustomCurve(AudioSourceCurveType.CustomRolloff,a.GetCustomCurve(AudioSourceCurveType.CustomRolloff));}
  /// The far away model keeps its objects, the near one gets the new parts.
  void Far(){
   var q=Files.Data["lod"];var g=Find((string)q["object"]).GetComponent<LODGroup>();var l=g.GetLODs();
   var drop=new HashSet<Renderer>(q["take_out_of_LOD0"].Select(n=>Find((string)n).GetComponent<Renderer>()));
   GlassWear.Make(Find("Multirole1/fuselage_F/cockpit/canopyHinge/canopyFrame_R/canopy_R_int"));
   l[0].renderers=l[0].renderers.Where(r=>r&&!drop.Contains(r)).Concat(q["add_to_LOD0"].Select(n=>Find((string)n).GetComponentInChildren<Renderer>(true))).Append(CanopyLine.Make(Find("Multirole1/fuselage_F/cockpit/canopyHinge/canopyFrame_R/canopy_R_int"),Mat("Aircraft_wheels").shader)).Where(r=>r).Distinct().ToArray();
   g.SetLODs(l);g.RecalculateBounds();if(!g.GetComponent<WreckLod>())g.gameObject.AddComponent<WreckLod>();}
  public Material Mat(string n)=>mats.TryGetValue(n,out var m)?m:throw new KeyNotFoundException("the KR-67 has no material "+n);
  /// The same metal and gloss sheet at half size, its metalness times f.
  static Texture2D Dull(Texture t,float f){
   int w=t.width/2,h=t.height/2;var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);Graphics.Blit(t,rt);var o=RenderTexture.active;RenderTexture.active=rt;
   var d=new Texture2D(w,h,TextureFormat.RGBA32,true,true){name="KR74_rackmetal_m",wrapMode=t.wrapMode,anisoLevel=t.anisoLevel};d.ReadPixels(new Rect(0,0,w,h),0,0);RenderTexture.active=o;RenderTexture.ReleaseTemporary(rt);
   var p=d.GetPixels32();for(int i=0;i<p.Length;i++){p[i].r=(byte)(p[i].r*f);p[i].g=(byte)(p[i].g*f);p[i].b=(byte)(p[i].b*f);}d.SetPixels32(p);d.Apply(true);d.Compress(true);d.Apply(false,true);return d;}
  void Paint(){
   var s=Skin=new Material(Mat("Multirole1_skin")){name="KR74_skin"};
   s.SetTexture("_Basecolor",Files.Tex("KR74_b",false));s.SetTexture("_Livery",Files.Tex("KR74_b",false));s.SetTexture("_Normal",Files.Tex("KR74_n",true));s.SetTexture("_Metallic",Files.Tex("KR74_m",true));s.SetTexture("_AO",Files.Tex("KR74_ao",true));s.SetTexture("_BasecolorDmg",Files.Tex("KR74_dmg_b",false));s.SetTexture("_NormalDmg",Files.Tex("KR74_dmg_n",true));mats["KR74_skin"]=s;
   var c=new Material(Mat("multirole1_canopy")){name="KR74_canopy"};foreach(var p in c.GetTexturePropertyNames())if(c.GetTexture(p))c.SetTexture(p,Files.Tex("KR74_canopy_b",false));mats["KR74_canopy"]=c;
   var lit=Mat("Aircraft_wheels");
   var u=new Material(lit){name="KR74_gun35"};u.SetTexture("_BaseMap",Files.Tex("KR74_gun35_b",false));u.SetTexture("_MainTex",Files.Tex("KR74_gun35_b",false));u.SetTexture("_BumpMap",Files.Tex("KR74_gun35_n",true));u.SetTexture("_MetallicGlossMap",Files.Tex("KR74_gun35_m",true));u.SetTexture("_OcclusionMap",Files.Tex("KR74_gun35_ao",true));mats["KR74_gun35"]=u;
   foreach(var n in new[]{"KR74_inside","KR74_frame","KR74_rack","KR74_radar","KR74_flare","KR74_chute"}){var ins=new Material(lit){name=n};ins.SetTexture("_BaseMap",Files.Tex(n+"_b",false));ins.SetTexture("_MainTex",Files.Tex(n+"_b",false));ins.SetTexture("_BumpMap",Files.Tex(n+"_n",true));ins.SetTexture("_MetallicGlossMap",Files.Tex(n+"_m",true));ins.SetTexture("_OcclusionMap",Files.Tex(n+"_ao",true));mats[n]=ins;}
   // the frames of the racks are the game's own metal, but duller: as bright metal under the open sky it only showed the sky, teal in the shade and brass in the sun
   var rm=new Material(Mat("jet_mechanical")){name="KR74_rackmetal"};rm.SetTexture("_MetallicGlossMap",Dull(rm.GetTexture("_MetallicGlossMap"),.25f));foreach(var p in new[]{"_BaseColor","_Color"})if(rm.HasProperty(p))rm.SetColor(p,new Color(.88f,.87f,.81f));mats["KR74_rackmetal"]=rm;
   var h=new Material(lit.shader){name="KR74_canopy_sheen"};h.SetTexture("_BaseMap",Files.Tex("KR74_canopy_sheen",false,TextureWrapMode.Clamp));h.SetColor("_BaseColor",new Color(Plugin.Sheen.Value,Plugin.Sheen.Value,Plugin.Sheen.Value,0));
   foreach(var p in new Dictionary<string,float>{{"_Surface",1},{"_Blend",1},{"_SrcBlend",1},{"_DstBlend",10},{"_SrcBlendAlpha",1},{"_DstBlendAlpha",10},{"_ZWrite",0},{"_Metallic",.3f},{"_Smoothness",.9f},{"_BlendModePreserveSpecular",1},{"_Cull",2}})if(h.HasProperty(p.Key))h.SetFloat(p.Key,p.Value);
   h.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");h.EnableKeyword("_ALPHAPREMULTIPLY_ON");h.SetOverrideTag("RenderType","Transparent");h.renderQueue=3000;foreach(var pass in new[]{"DepthOnly","DepthNormals","ShadowCaster","MotionVectors"})h.SetShaderPassEnabled(pass,false);mats["KR74_canopy_sheen"]=h;
   // the landing light: its own sheet, dark and lit, and a pane that only shines back
  }
 }
}
