using System;using System.Collections.Generic;using HarmonyLib;using Newtonsoft.Json.Linq;using UnityEngine;using Obj=UnityEngine.Object;
namespace KR74 {
/// The KR-74's flares. 120 on board and one for each press, large calibre, each worth two of the usual ones, and a quicker row of single pops.
/// One of them does what two of the game's do. A heat seeker is thrown off by every heat source that comes on, so this flare simply brings a second one along. Burn time, fall, doors, reloading and what computer pilots do with it stay the game's.
/// Sits on a copy of the game's own flare that only this jet has. Every other aircraft keeps the stock one.
public sealed class BigFlare:MonoBehaviour {
 public float fire=2.1f,heat=1.5f,core=.5f;       // flame: size and glow against the stock flare, and the white-hot middle in metres
 public float sparks=46,burst=16,ember=15;        // glowing bits that it loses: per second, at once when it lights, and how bright they are
 public float light=2.2f,reach=1.5f;              // what it lights up: strength and distance against the stock flare
 public float smoke=1.45f,start=.21f,dense=.35f;  // smoke: width against the stock flare, the share of it at the flare, and how long it stays thick (share of its life)
 public float night=.22f;                         // share of the flame's glow that is left in the dark. The game's own glow effect is six times as strong there, the jet would vanish behind its own flares. With .22 the glow adds up to twice the stock flare's
 public float low=.6f,high=.74f;                  // pitch of the pop. The game rolls .8 to 1.2 for each side
 static readonly AccessTools.FieldRef<IRFlare,IRSource> Source=AccessTools.FieldRefAccess<IRFlare,IRSource>("IR");
 static readonly AccessTools.FieldRef<IRFlare,Aircraft> Owner=AccessTools.FieldRefAccess<IRFlare,Aircraft>("aircraft");
 static readonly AccessTools.FieldRef<IRFlare,bool> Near=AccessTools.FieldRefAccess<IRFlare,bool>("nearAircraft");
 static readonly AccessTools.FieldRef<Aircraft,CountermeasureManager> Manager=AccessTools.FieldRefAccess<Aircraft,CountermeasureManager>("countermeasureManager");
 static readonly AccessTools.FieldRef<FlareEjector,FlareEjector.EjectionPoint[]> Points=AccessTools.FieldRefAccess<FlareEjector,FlareEjector.EjectionPoint[]>("ejectionPoints");
 static readonly System.Reflection.FieldInfo Daylight=AccessTools.Field(typeof(LevelInfo),"ambientIntensity");
 public Material flameGlow,coreGlow;public Color flameDay,coreDay;
 IRFlare flare;Aircraft jet;IRSource first,second;
 public static void Make(FlareEjector e,Transform bank,JObject v){
  var o=Obj.Instantiate(Graft.Get<GameObject>(e,"flarePrefab"),bank,false);o.name="KR74_flare";var b=o.AddComponent<BigFlare>();foreach(var f in v)Graft.Put(b,f.Key,f.Value,null);b.Build();Graft.Set(e,"flarePrefab",o);}
 static ParticleSystem.MinMaxCurve Times(ParticleSystem.MinMaxCurve c,float f)=>c.mode==ParticleSystemCurveMode.TwoConstants?new ParticleSystem.MinMaxCurve(c.constantMin*f,c.constantMax*f):new ParticleSystem.MinMaxCurve(c.constant*f);
 static ParticleSystem.MinMaxGradient Fade(params (float a,float t)[] k){var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},Array.ConvertAll(k,q=>new GradientAlphaKey(q.a,q.t)));return new ParticleSystem.MinMaxGradient(g);}
 static ParticleSystem.MinMaxCurve Shrink()=>new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1,0,0),new Keyframe(1,0,-2,-2)));
 static Material Glow(Material m,string name,Color c){m=new Material(m){name=name};m.SetColor("_EmissionColor",c);return m;}
 /// another small flame that burns and stops with the flare's own
 ParticleSystem Child(string name,Material m,float rate,float life0,float life1,float size0,float size1){
  var g=new GameObject(name);g.layer=gameObject.layer;g.transform.SetParent(transform,false);var p=g.AddComponent<ParticleSystem>();p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  var i=p.main;i.loop=true;i.playOnAwake=true;i.duration=5;i.simulationSpace=ParticleSystemSimulationSpace.Local;i.startSpeed=0;i.startLifetime=new ParticleSystem.MinMaxCurve(life0,life1);i.startSize=new ParticleSystem.MinMaxCurve(size0,size1);i.maxParticles=80;
  var w=p.emission;w.rateOverTime=rate;var s=p.shape;s.enabled=false;var z=p.sizeOverLifetime;z.enabled=true;z.size=Shrink();var r=g.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return p;}
 void Build(){
  var f=GetComponent<IRFlare>();var flame=Graft.Get<ParticleSystem>(f,"flareParticles");var trail=Graft.Get<ParticleSystem>(f,"smokeParticles");var lamp=Graft.Get<Light>(f,"flareLight");
  lamp.intensity*=light;lamp.range*=reach;
  var fr=flame.GetComponent<ParticleSystemRenderer>();var stock=fr.sharedMaterial;var c=stock.GetColor("_EmissionColor");var m=flame.main;m.startSize=Times(m.startSize,fire);flameDay=new Color(c.r*heat,c.g*heat*1.25f,c.b*heat*1.4f,1);fr.sharedMaterial=flameGlow=Glow(stock,"KR74_flare_fire",flameDay);
  if(core>0){coreDay=new Color(1500,1150,820,1);coreGlow=Glow(stock,"KR74_flare_core",coreDay);var p=Child("core",coreGlow,16,.22f,.34f,core*.8f,core);var q=p.colorOverLifetime;q.enabled=true;q.color=Fade((0,0),(1,.2f),(1,.6f),(0,1));p.GetComponent<ParticleSystemRenderer>().sortingFudge=-2;}
  if(sparks>0){
   var p=Child("sparks",Glow(stock,"KR74_flare_sparks",new Color(ember,ember*.27f,ember*.05f,1)),sparks,.2f,.65f,.025f,.06f);var i=p.main;i.startSpeed=new ParticleSystem.MinMaxCurve(2,9);i.gravityModifier=.6f;var w=p.emission;w.SetBursts(new[]{new ParticleSystem.Burst(0,(short)burst)});
   var s=p.shape;s.enabled=true;s.shapeType=ParticleSystemShapeType.Sphere;s.radius=.08f;var d=p.velocityOverLifetime;d.enabled=true;d.space=ParticleSystemSimulationSpace.Local;d.x=new ParticleSystem.MinMaxCurve(0,0);d.y=new ParticleSystem.MinMaxCurve(0,0);d.z=new ParticleSystem.MinMaxCurve(-30,-5);
   var r=p.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Stretch;r.velocityScale=.03f;r.lengthScale=1;r.sortingFudge=-1;}
  var t=trail.main;t.startSize=Times(t.startSize,smoke);var o=trail.sizeOverLifetime;o.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,start,1.05f,1.05f),new Keyframe(1,1,.08f,.08f)));
  var a=trail.colorOverLifetime;a.color=Fade((0,0),(1,.02f),(.85f,dense),(0,1));}
 void Start(){                                      // right after the game has launched it
  var sky=NetworkSceneSingleton<LevelInfo>.i;if(sky&&Daylight!=null){float t=Mathf.InverseLerp(.03f,.26f,(float)Daylight.GetValue(sky));if(flameGlow)flameGlow.SetColor("_EmissionColor",flameDay*Mathf.Lerp(night,1,t));if(coreGlow)coreGlow.SetColor("_EmissionColor",Color.Lerp(new Color(1360,590,270,1)*night,coreDay,t));}
  flare=GetComponent<IRFlare>();jet=Owner(flare);first=Source(flare);if(!jet||first==null)return;second=new IRSource(transform,first.intensity,true);jet.AddIRSource(second);
  if(Manager(jet)!=null&&Manager(jet).TryGetFlareEjector(out var e)&&e)foreach(var p in Points(e))if(p.sound&&p.sound.pitch>=.8f)p.sound.pitch=UnityEngine.Random.Range(low,high);}
 void Update(){                                     // the second source goes the way of the first: off the jet once the flare is 100 m away, cold when it has burned out
  if(second==null)return;second.intensity=first.intensity;if(first.intensity>0&&Near(flare))return;if(jet)jet.RemoveIRSource(second);if(first.intensity<=0)second=null;}
}
}
