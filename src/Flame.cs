using System;using System.Collections.Generic;using System.Linq;using HarmonyLib;using UnityEngine;using UnityEngine.Rendering;
namespace KR74 {
/// The KR-74's own afterburner flame: strong violet and blue light deep in the nozzle, and behind it a see-through blue flame with bright edges and a faint pink middle.
/// Shape and light come from FlameShape and are only added to what lies behind, as real flames do. The game's own burner code still switches it, plays the sound and burns the fuel; its flame mesh is empty meanwhile.
/// The light of the skin depends on where one looks from, so it is worked out for every camera just before that camera draws.
public sealed class Flame:MonoBehaviour {
 public sealed class Look {
  public FlameShape.Look Shape=new FlameShape.Look{Wide=.50f,High=.21f,Swell=0,Edge=1.1f,EdgeFade=2.2f,Fill=.34f,FillFade=2.2f,Long=7.5f,Taper=.55f,TaperHigh=.8f,Depth=.35f,Step=.8f,Inner=.18f,Wave=.028f};
  public FlameDiamonds.Plan Row=new FlameDiamonds.Plan();                                       // our own row of flat shock diamonds with the game's flame material. Nothing: the KR-67's mesh, or the older shell
  public bool Game=true;public float Thin=2.9f,Dark=.72f,Black=.15f,Hot=.86f,Inner=.82f,InnerHot=.08f,Clear=1,Nozzle=1;                  // Game: the game's own flame with its shock cones stays. How bright it is against the KR-67's by day, the share of that at dusk and at night, its temperature (0: pink and orange, 1: blue where it is thin), the brightness and temperature of the diamonds inside, and how much of the shimmer in front of it goes away. Nozzle 1: our own picture deep in the nozzle, 0: the KR-67's
  public float Bright=1,Night=.3f,Day=.4f;                                    // how bright, and the share of it that is left in the dark, where the game's own glow effect is six times as strong
  public float Glow=9;                                               // the burner deep in the nozzle
  public float Lamp=.7f,Reach=15,LampBack=2.1f,Deep=.6f,DeepReach=2.6f,Red=.64f,Green=.54f,Blue=1;    // the light it throws on tail and ground, from this far behind the nozzle point, and on the walls of the nozzle
  public float Flash=.9f,Least=.3f,Soft=.12f,Sputter=.45f;            // how much brighter when it catches, how long it is with the smallest burner, metres over which it fades out in front of a surface, how unsteady it burns at first
  public float Bend=.045f,Most=.6f;                                   // how far the air pushes it aside when she does not fly where her nose points, and the largest slope of the air that counts
 }
 /// what the flame looks like. Nothing: the KR-67's
 public static Look Wish;
 sealed class Fire{public object burner;public MeshRenderer flame,mine,inside;public MeshFilter shape;public Mesh stock,mesh;public Material gems;public Light lamp,deep;public Renderer[] shimmer;public Texture picture;public Vector3[] at;public Color[] light;public float veil=1,dense,hot,glow,was,flash,seed,live,longer;public Vector3 eye;public Vector2 bend;public float drawn=-1,since;}
 static readonly Type Theirs=AccessTools.Inner(typeof(JetNozzle),"Afterburner");static AccessTools.FieldRef<object,float> Of(string n)=>AccessTools.FieldRefAccess<float>(Theirs,n);
 static readonly AccessTools.FieldRef<object,float> amount=Of("afterburnerAmount"),glow=Of("nozzleGlowBrightness"),dense=Of("flameBrightness");
 static readonly int Tint=Shader.PropertyToID("_BaseColor"),Map=Shader.PropertyToID("_BaseMap"),Emission=Shader.PropertyToID("_EmissionMap");static MaterialPropertyBlock thin;
 static readonly Dictionary<FlameShape.Look,FlameShape> made=new Dictionary<FlameShape.Look,FlameShape>();static readonly List<Flame> all=new List<Flame>();static bool hooked;static Texture2D streaks,burner;
 readonly List<Fire> fires=new List<Fire>();Look worn;Mesh row;FlameShape plan;Material paint;Renderer glower;Aircraft jet;static readonly System.Reflection.FieldInfo Daylight=AccessTools.Field(typeof(LevelInfo),"ambientIntensity");

 // the game takes the engines out of the jet's own tree as soon as she flies, so they are looked up before that
 void Awake(){
  try{
   jet=GetComponent<Aircraft>();glower=GetComponentsInChildren<ParticleSystemRenderer>(true).FirstOrDefault(r=>r.sharedMaterial&&r.sharedMaterial.shader.name.EndsWith("Particles/Unlit")&&r.sharedMaterial.HasProperty("_DstBlend")&&r.sharedMaterial.GetFloat("_DstBlend")==1&&r.sharedMaterial.HasProperty(Map));
   foreach(var z in GetComponentsInChildren<JetNozzle>(true))foreach(var b in Graft.Get<Array>(z,"afterburners")){
    var r=Graft.Get<Renderer>(b,"flameRenderer") as MeshRenderer;var f=r?r.GetComponent<MeshFilter>():null;if(!f)continue;
    fires.Add(new Fire{burner=b,flame=r,shape=f,stock=f.sharedMesh,inside=Graft.Get<Renderer>(b,"nozzleGlowRenderer") as MeshRenderer,shimmer=r.GetComponentsInChildren<ParticleSystemRenderer>(true).Where(q=>q.name.StartsWith("heat_haze")).ToArray(),glow=glow(b),dense=dense(b),hot=r.sharedMaterial.HasProperty("_Temperature")?r.sharedMaterial.GetFloat("_Temperature"):0,seed=1+fires.Count*37.3f});}
   if(!glower)throw new Exception("no light of the jet to borrow the glow material from");}
  catch(Exception e){fires.Clear();Plugin.Log.LogError("The KR-74 keeps the KR-67's flame. "+e);}}

 // ---- drawn for the eye of every camera that sees it
 static readonly Plane[] view=new Plane[6];
 void OnEnable(){all.Add(this);if(!hooked){hooked=true;RenderPipelineManager.beginCameraRendering+=(_,c)=>{if(Wish==null||all.Count==0||c.cameraType!=CameraType.Game)return;GeometryUtility.CalculateFrustumPlanes(c,view);var eye=c.transform.position;foreach(var f in all)f.Face(eye);};}}
 void OnDisable(){all.Remove(this);}
 unsafe void Face(Vector3 eye){
  if(worn==null)return;foreach(var f in fires){
   if(!f.mine||!f.mine.enabled)continue;var t=f.mine.transform;if((t.position-eye).sqrMagnitude>4e7f||!GeometryUtility.TestPlanesAABB(view,f.mine.bounds))continue;var e=t.InverseTransformPoint(eye);
   // far away nobody sees the flutter: only when the eye has moved, or ten times a second
   float now=Time.timeSinceLevelLoad,far=e.sqrMagnitude;if(far>1e5f&&(e-f.eye).sqrMagnitude<1e-4f*far&&Mathf.Abs(now-f.drawn)<.1f||now==f.drawn&&(e-f.eye).sqrMagnitude<1e-8f*far)continue;f.eye=e;f.drawn=now;
   fixed(Vector3* p=f.at)fixed(Color* l=f.light)plan.Paint(e.x,e.y,e.z,now,f.seed,f.longer,f.live,f.bend.x,f.bend.y,(float*)p,(float*)l);f.mesh.SetVertices(f.at);f.mesh.SetColors(f.light);}}

 static Texture2D Picture(string name,int wide,int high,bool repeat,Func<int,int,Color> dot){
  var t=new Texture2D(wide,high,TextureFormat.RGBAHalf,true,true){name=name,wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4,hideFlags=HideFlags.DontUnloadUnusedAsset};
  var c=new Color[wide*high];for(int y=0;y<high;y++)for(int x=0;x<wide;x++)c[y*wide+x]=dot(x,y);t.SetPixels(c);t.Apply(true,true);return t;}
 /// The game's glow material for lights, one that only adds, with our own picture
 Material Paint(){
  if(!streaks){var a=FlameShape.Streaks(128,256);streaks=Picture("KR74_flame_streaks",128,256,true,(x,y)=>new Color(1,1,1,a[y*128+x]));}
  if(!burner)burner=Picture("KR74_burner",256,256,false,(x,y)=>{FlameShape.Burner((x-127.5f)/112,(y-127.5f)/94,out var r,out var g,out var b);return new Color(r,g,b,1);});
  var m=new Material(glower.sharedMaterial){name="KR74_flame"};m.DisableKeyword("_COLORCOLOR_ON");m.SetTexture(Map,streaks);m.SetColor(Tint,Color.white);void F(string n,float v){if(m.HasProperty(n))m.SetFloat(n,v);}
  F("_ColorMode",0);F("_Cull",0);F("_SoftParticlesNearFadeDistance",0);F("_SoftParticlesFarFadeDistance",worn.Soft);if(m.HasProperty("_SoftParticleFadeParams"))m.SetVector("_SoftParticleFadeParams",new Vector4(0,1/worn.Soft,0,0));
  if(m.HasProperty("_EmissionColor"))m.SetColor("_EmissionColor",Color.black);if(m.HasProperty(Emission))m.SetTexture(Emission,null);m.renderQueue=3049;return m;}

 /// puts the wanted flame on, or the KR-67's back
 void Wear(){
  worn=Wish;if(row){Destroy(row);row=null;}if(paint){Destroy(paint);paint=null;}if(worn!=null){if(!made.TryGetValue(worn.Shape,out plan))made[worn.Shape]=plan=new FlameShape(worn.Shape);paint=Paint();}
  foreach(var f in fires){if(!f.flame)continue;glow(f.burner)=worn==null||worn.Nozzle<.5f?f.glow:worn.Glow;
   if(f.inside&&f.inside.sharedMaterial.HasProperty(Emission)){var m=f.inside.material;if(!f.picture)f.picture=m.GetTexture(Emission);m.SetTexture(Emission,worn==null||worn.Nozzle<.5f?f.picture:burner);}
   bool game=worn!=null&&worn.Game;dense(f.burner)=f.dense*(game?worn.Thin:1);f.flame.material.SetFloat("_Temperature",game?worn.Hot:f.hot);
   if(worn==null){Gems(f,false);Veil(f,1);f.shape.sharedMesh=f.stock;if(f.mine)f.mine.enabled=false;if(f.lamp)f.lamp.enabled=f.deep.enabled=false;continue;}
   if(game&&worn.Row!=null&&!row)row=FlameDiamonds.Make(worn.Row);f.shape.sharedMesh=game?worn.Row!=null?row:f.stock:null;Gems(f,game&&worn.Row!=null);
   if(!f.mine){
    var g=new GameObject("flame_own"){layer=f.flame.gameObject.layer};g.transform.SetParent(f.flame.transform.parent,false);g.transform.localPosition=f.flame.transform.localPosition;g.transform.localRotation=f.flame.transform.localRotation;f.mine=g.AddComponent<MeshRenderer>();
    f.mine.shadowCastingMode=ShadowCastingMode.Off;f.mine.receiveShadows=false;f.mine.lightProbeUsage=LightProbeUsage.Off;f.mine.reflectionProbeUsage=ReflectionProbeUsage.Off;f.mine.enabled=false;
    Light L(string n){var o=new GameObject(n){layer=g.layer};o.transform.SetParent(g.transform,false);var l=o.AddComponent<Light>();l.type=LightType.Point;l.shadows=LightShadows.None;l.enabled=false;return l;}
    f.lamp=L("flame_light");f.deep=L("flame_light_nozzle");}
   f.mine.sharedMaterial=paint;if(f.mesh)Destroy(f.mesh);int n=plan.Count;f.at=new Vector3[n];f.light=new Color[n];f.drawn=-1;f.longer=1;
   for(int i=0;i<n;i++)f.at[i]=new Vector3(plan.At[3*i],plan.At[3*i+1],plan.At[3*i+2]);
   f.mesh=new Mesh{name="KR74_flame"};f.mesh.MarkDynamic();var uv=new Vector2[n];for(int i=0;i<n;i++)uv[i]=new Vector2(plan.Uv[2*i],plan.Uv[2*i+1]);f.mesh.vertices=f.at;f.mesh.uv=uv;f.mesh.colors=f.light;f.mesh.SetTriangles(plan.Tris,0,false);
   var k=worn.Shape;f.mesh.bounds=new Bounds(new Vector3(0,0,(k.Deep-k.Lip-k.Long*1.3f)/2),new Vector3(k.Wide*2.6f+4,k.High*4+4,k.Deep+k.Lip+k.Long*1.3f));(f.mine.GetComponent<MeshFilter>()??f.mine.gameObject.AddComponent<MeshFilter>()).sharedMesh=f.mesh;
   var c=new Color(worn.Red,worn.Green,worn.Blue);f.lamp.color=f.deep.color=c;f.lamp.range=worn.Reach;f.deep.range=worn.DeepReach;f.lamp.transform.localPosition=new Vector3(0,0,-worn.LampBack);f.deep.transform.localPosition=new Vector3(0,0,-k.Lip*.45f);}}
 /// the diamonds wear their own copy of the game's flame material, because they are not as hot as the gas around them
 void Gems(Fire f,bool on){
  var own=f.flame.material;if(on){if(!f.gems)f.gems=new Material(own){name="KR74_diamonds"};f.gems.SetFloat("_Temperature",worn.InnerHot);f.flame.sharedMaterials=new[]{own,f.gems};}else f.flame.sharedMaterials=new[]{own};}
 /// The game's heat shimmer behind the nozzles shows what lies behind it without the flame, and it is drawn over the flame: it wipes out the first five metres. So it fades away while the burner is lit. 1: as the game has it
 static void Veil(Fire f,float share){
  if(Mathf.Abs(share-f.veil)<.02f&&share!=1&&share!=0||share==f.veil)return;f.veil=share;thin=thin??new MaterialPropertyBlock();thin.SetColor(Tint,new Color(1,1,1,share));foreach(var r in f.shimmer)if(r)r.SetPropertyBlock(share>=1?null:thin);}
 void OnDestroy(){if(row)Destroy(row);if(paint)Destroy(paint);foreach(var f in fires){if(f.mesh)Destroy(f.mesh);if(f.gems)Destroy(f.gems);}}

 void LateUpdate(){
  if(worn!=Wish)Wear();if(worn==null)return;float dt=Time.deltaTime,now=Time.timeSinceLevelLoad,dim=worn.Bright,plume=dim,share=1;var sky=NetworkSceneSingleton<LevelInfo>.i;if(sky&&Daylight!=null){float lit=(float)Daylight.GetValue(sky);share=Mathf.Lerp(Mathf.Lerp(worn.Black,worn.Dark,Mathf.InverseLerp(.03f,.12f,lit)),1,Mathf.Pow(Mathf.InverseLerp(.2f,.38f,lit),2));dim*=Mathf.Lerp(worn.Night,1,Mathf.InverseLerp(.03f,.26f,lit));plume*=Mathf.Lerp(Mathf.Lerp(worn.Night,.6f,Mathf.InverseLerp(.03f,.13f,lit)),worn.Day,Mathf.InverseLerp(.15f,.26f,lit));}
  if(paint)paint.SetTextureOffset(Map,new Vector2(0,Mathf.Repeat(-now*worn.Shape.Speed*.21f,1)));
  foreach(var f in fires){
   if(!f.flame||!f.mine)continue;if(worn.Game)dense(f.burner)=f.dense*worn.Thin*share;float a=amount(f.burner);bool on=f.flame.enabled&&a>.01f;if(f.lamp.enabled!=on){f.lamp.enabled=f.deep.enabled=on;f.mine.enabled=on&&!worn.Game;}
   if(f.gems&&worn.Game){f.gems.SetFloat("_Brightness",dense(f.burner)*worn.Inner*a);f.flame.sharedMaterial.SetFloat("_Temperature",worn.Hot);}Veil(f,on?1-Mathf.Clamp01(a*4)*worn.Clear:1);if(worn.Nozzle>=.5f)glow(f.burner)=worn.Glow*(.5f+.5f*dim/Mathf.Max(.01f,worn.Bright));if(!on){f.was=0;f.flash=0;continue;}
   if(f.was<=.01f){f.flash=dt>0?1:0;f.since=0;}f.since+=dt;f.was=a;f.flash*=Mathf.Exp(-dt/.22f);
   // the flame gets longer and brighter with the burner, flickers a little, and is pushed out when it catches
   float flicker=1+(Mathf.PerlinNoise(now*17,f.seed)-.5f)*(.22f+2*worn.Sputter*Mathf.Exp(-f.since/.7f)),flash=worn.Flash*f.flash;f.longer=Mathf.Lerp(worn.Least,1,Mathf.Pow(a,.8f))*(.97f+.06f*Mathf.PerlinNoise(now*9,f.seed+5))+.2f*f.flash;f.live=plume*flicker*(Mathf.Lerp(.35f,1,a)+flash);
   // the air takes the flame along: pulling hard, she flies lower than her nose points, and the flame bends up behind her
   var air=jet&&jet.rb?f.mine.transform.InverseTransformDirection(jet.rb.linearVelocity):Vector3.zero;var push=air.z>30?Vector2.ClampMagnitude(new Vector2(-air.x,-air.y)/air.z,worn.Most)*worn.Bend*Mathf.InverseLerp(30,110,air.z):Vector2.zero;f.bend=dt>0?Vector2.Lerp(f.bend,push,1-Mathf.Exp(-dt/.08f)):f.bend;
   float light=Mathf.Sqrt(dim)*flicker*(Mathf.Lerp(.25f,1,a)+flash*.8f);f.lamp.intensity=worn.Lamp*light;f.deep.intensity=worn.Game?0:worn.Deep*light;}}
}
}
