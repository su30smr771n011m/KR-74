using System;using System.Globalization;using System.Linq;using TMPro;using UnityEngine;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// Fuel on board, and what this flight began with: the tanks at the start, or after the last refuelling. Sits on the jet, so that every display shows the same.
 public sealed class FuelLoad:MonoBehaviour {
  Aircraft air;float born=-1,next;public float Now{get;private set;}public float Began{get;private set;}
  void Update(){
   if(Time.time<next)return;next=Time.time+.25f;if(!air&&!(air=GetComponent<Aircraft>()))return;if(born<0)born=Time.time;
   // the tanks are filled to the chosen level just after the jet has appeared
   float q=air.GetFuelQuantity();if(Time.time-born<2||q>Now+5)Began=q;Now=q;}
 }
 /// The fuel in kilograms, like 8,400 / 12,000 kg: a line under FUEL on both kinds of head-up display, and a row above MASS on the cockpit screen. It goes with the game's own label beside it: same colour, same size setting, gone when the gauges are switched off.
 public sealed class FuelText:MonoBehaviour {
  public TMP_Text like;public float size=.9f,below=1.02f;public bool tint=true;TMP_Text me;FuelLoad load;float next;Vector2 home;
  public static string Write(float now,float began){
   // steps of ten, single kilograms only flicker
   bool lb=PlayerSettings.unitSystem!=0;float k=lb?2.20462f:1;string S(float x)=>(Mathf.Round(x*k/10)*10).ToString("#,0",CultureInfo.InvariantCulture);
   return S(now)+" / "+S(began)+(lb?" lb":" kg");}
  void LateUpdate(){
   if(!me){me=GetComponent<TMP_Text>();if(!me){enabled=false;return;}home=like?like.rectTransform.anchoredPosition:me.rectTransform.anchoredPosition;}
   if(like){me.enabled=like.enabled;if(tint){me.color=like.color;me.fontSize=like.fontSize*size;
     // one line further down, in the units of this display
     me.rectTransform.anchoredPosition=home+Vector2.down*(like.fontSize*(me is TextMeshPro?.1f:like.rectTransform.localScale.y)*below);}}
   if(Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;
   if(!load){if(!GameManager.GetLocalAircraft(out Aircraft a)||!a||!a.TryGetComponent(out load)){me.text="";return;}}
   me.text=Write(load.Now,load.Began);}
  static TMP_Text Twin(TMP_Text from,string name){
   var t=Obj.Instantiate(from.gameObject,from.transform.parent,false).GetComponent<TMP_Text>();t.name=name;
   foreach(var c in t.GetComponents<MonoBehaviour>())if(c!=t)Obj.DestroyImmediate(c);                                  // the colours of the theme come over from the label
   t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;t.raycastTarget=false;return t;}
  /// our own copy of a head-up display, with one line more under its fuel gauge
  public static GameObject Hud(GameObject src,Transform bank){
   if(!src)return src;var g=Obj.Instantiate(src,bank,false);g.name=src.name+"_KR74";
   try{
    var gauge=g.GetComponentsInChildren<MonoBehaviour>(true).First(x=>x&&(x.GetType().Name=="FuelGauge"||x.GetType().Name=="PhysicalFuelGauge"));var label=(TMP_Text)Graft.Field(gauge.GetType(),"fuelLabel").GetValue(gauge);
    var t=Twin(label,"fuelKg");t.text="";t.gameObject.AddComponent<FuelText>().like=label;return g;}
   catch(Exception e){Plugin.Log.LogWarning("no fuel in kilograms on "+src.name+": "+e.Message);Obj.Destroy(g);return src;}}
  /// cockpit screen: the rows MASS and TWR move a little closer together and FUEL gets one of its own above them, right below the fuel bar
  public static void Screen(GameObject page){
   try{
    var s=page.GetComponentInChildren<StatusGauges>(true).transform;var mass=(RectTransform)s.Find("Mass");var twr=(RectTransform)s.Find("TWR");var fuel=(RectTransform)Obj.Instantiate(mass.gameObject,s,false).transform;fuel.name="FuelKg";
    fuel.SetSiblingIndex(mass.GetSiblingIndex());float x=mass.anchoredPosition.x;fuel.anchoredPosition=new Vector2(x,-82);mass.anchoredPosition=new Vector2(x,-130);twr.anchoredPosition=new Vector2(x,-178);
    var t=fuel.GetComponentsInChildren<TMP_Text>(true);t[0].text="FUEL";t[1].text="";t[1].fontSize*=.77f;t[1].textWrappingMode=TextWrappingModes.NoWrap;t[1].overflowMode=TextOverflowModes.Overflow;var w=t[1].gameObject.AddComponent<FuelText>();w.tint=false;}
   catch(Exception e){Plugin.Log.LogWarning("no fuel in kilograms on the cockpit screen: "+e.Message);}}
 }
}
