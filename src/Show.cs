using System;using System.Collections;using System.Collections.Generic;using System.Linq;using HarmonyLib;using Newtonsoft.Json.Linq;using UnityEngine;using UnityEngine.UI;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// Damage picture, weapon page and skins.
 static class Show {
  public static GameObject Status(GameObject src,Transform bank){
   var q=Files.Data["status"];var g=Obj.Instantiate(src,bank,false);g.name="StatusDisplay_KR74";var d=g.GetComponent<StatusDisplay>();
   var back=Graft.Get<Image>(d,"aircraftBackground");back.sprite=Files.Pic((string)q["background"]);
   var list=Graft.Get<List<PartStatusDisplay>>(d,"statusDisplays");
   foreach(var p in (JObject)q["parts"]){
    var s=list.FirstOrDefault(x=>x.partImage&&x.partImage.name==p.Key);if(s==null){Plugin.Log.LogWarning("damage picture without "+p.Key);continue;}
    var i=s.partImage;i.sprite=Files.Pic((string)p.Value["file"]);var r=i.rectTransform;r.anchoredPosition=new Vector2((float)p.Value["anchoredPosition"][0],(float)p.Value["anchoredPosition"][1]);r.sizeDelta=new Vector2((float)p.Value["sizeDelta"][0],(float)p.Value["sizeDelta"][1]);
    if(p.Key=="Multirole1")i.name="KR74";}
   return g;}
  /// The weapon page has nine symbols. The wing tips get two more, copies of the square of the outer pylons set further out. Number 11, the joined bay, stays without a picture of its own, see Joined.
  public static void Page(Jet j,Transform bank){
   var c=j.Root.GetComponentInChildren<Cockpit>(true);var g=Obj.Instantiate(Graft.Get<GameObject>(c,"tacScreenUIPrefab"),bank,false);g.name="tacScreen_KR74";
   var p=g.GetComponentInChildren<PylonIndicator>(true);var f=Graft.Field(typeof(PylonIndicator),"pylonElementSets");var a=(Array)f.GetValue(p);
   var r=Array.CreateInstance(a.GetType().GetElementType(),12);Array.Copy(a,r,a.Length);
   Vector3 At(object s)=>Graft.Get<Image[]>(s,"pylonImages")[0].rectTransform.anchoredPosition3D;
   foreach(var (from,inner,to) in new[]{(7,6,9),(1,2,10)}){                      // left 9, right 10
    var s=a.GetValue(from);var step=At(s)-At(a.GetValue(inner));var n=Activator.CreateInstance(s.GetType());
    T Move<T>(T x) where T:Graphic{var y=Obj.Instantiate(x.gameObject,x.transform.parent,false).GetComponent<T>();y.name=x.name+"_tip";y.rectTransform.anchoredPosition3D=x.rectTransform.anchoredPosition3D+step;return y;}
    // only the small square under the wing: there is no room for a third box beside it, and the box carries its label as a child
    Graft.Set(n,"pylonImages",Graft.Get<Image[]>(s,"pylonImages").Where(x=>!x.GetComponentInChildren<TMPro.TMP_Text>(true)).Take(1).Select(Move).ToArray());Graft.Set(n,"pylonTexts",new TMPro.TextMeshProUGUI[0]);
    foreach(var x in Graft.Get<TMPro.TextMeshProUGUI[]>(s,"pylonTexts"))x.text=x.text.Replace("TIP","OUTER");
    r.SetValue(n,to);}
   var none=Activator.CreateInstance(r.GetType().GetElementType());Graft.Set(none,"pylonImages",new Image[0]);Graft.Set(none,"pylonTexts",new TMPro.TextMeshProUGUI[0]);r.SetValue(none,11);
   // number eight and nine keep their own places, nothing may stay empty in between
   for(int i=0;i<r.Length;i++)if(r.GetValue(i)==null)throw new InvalidOperationException("weapon page has "+a.Length+" symbols, number "+i+" is missing");
   f.SetValue(p,r);Fan(g);FuelText.Screen(g);BootMovie.On(g);Graft.Set(c,"tacScreenUIPrefab",g);}
  /// The green fan on the map: the game's own picture is the narrow one of a single face, ours has the three faces with their ranges (Source/radarfan.py, the map shows 80 km on 235 units).
  static void Fan(GameObject g){
   var i=Graft.Get<Image>(g.GetComponentInChildren<TacScreen>(true),"radarCone");i.sprite=Files.Pic("KR74_radarfan.png");var r=i.rectTransform;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition3D=Vector3.zero;r.sizeDelta=new Vector2(480,480);
   // the line ends at the outermost ring (40 km). The game's own is longer, but it never points to the sides, where the next display begins
   var l=Graft.Get<Image>(g.GetComponentInChildren<TacScreen>(true),"scanLine").rectTransform;l.sizeDelta=new Vector2(l.sizeDelta.x,117.5f);}
  /// The line of the map sweeps over the whole fan. One way takes four seconds, as long as the radar needs for one look.
  static void Sweep(TacScreen __instance,Aircraft ___aircraft,Image ___scanLine){
   if(___aircraft&&___scanLine&&___aircraft.radar is Radar r&&r&&r.TryGetComponent(out RadarFaces _))___scanLine.transform.localEulerAngles=new Vector3(0,0,Mathf.Sin(Time.timeSinceLevelLoad*Mathf.PI/4)*(Graft.Get<float>(r,"radarCone")-1));}
  /// A load in the joined bay fills both bays, so it lights the two symbols of the front (3) and rear (5) bay together.
  static void Joined(PylonIndicator __instance){
   var a=(Array)Graft.Field(typeof(PylonIndicator),"pylonElementSets").GetValue(__instance);
   if(a.Length<12||!GameManager.GetLocalAircraft(out Aircraft me)||!me||!((IDictionary)Graft.Get<object>(me.weaponManager,"HardpointsIndexes")).Contains(11))return;
   object front=a.GetValue(3),rear=a.GetValue(5),none=a.GetValue(11),both=Activator.CreateInstance(none.GetType());
   Graft.Set(both,"pylonImages",Graft.Get<Image[]>(front,"pylonImages").Concat(Graft.Get<Image[]>(rear,"pylonImages")).ToArray());Graft.Set(both,"pylonTexts",Graft.Get<TMPro.TextMeshProUGUI[]>(front,"pylonTexts").Concat(Graft.Get<TMPro.TextMeshProUGUI[]>(rear,"pylonTexts")).ToArray());
   a.SetValue(both,11);a.SetValue(none,3);a.SetValue(none,5);}
  public static void Hook(Harmony h){h.Patch(AccessTools.Method(typeof(PylonIndicator),"Start"),prefix:new HarmonyMethod(typeof(Show),nameof(Joined)));h.Patch(AccessTools.Method(typeof(TacScreen),"ScanRadar"),postfix:new HarmonyMethod(typeof(Show),nameof(Sweep)));}
  public static readonly string[] Skins={"BDF_Sea","BDF_Forest","BDF_Desert","BDF_Mountain","PALA_Sea","PALA_Forest","PALA_Desert","PALA_Mountain"},Names={"Boscali Sea","Boscali Forest","Boscali Desert","Boscali Mountain","PALA Sea","PALA Forest","PALA Desert","PALA Mountain"};
  static readonly Dictionary<int,LiveryData> made=new Dictionary<int,LiveryData>();
  static LiveryData Skin(int i){
   if(made.TryGetValue(i,out var d)&&d)return d;d=ScriptableObject.CreateInstance<LiveryData>();d.name="KR74_"+Skins[i];d.hideFlags=HideFlags.DontUnloadUnusedAsset;d.Texture=Files.Tex("KR74_"+Skins[i],false);d.Glossiness=.25f;
   LiveryData.TextureColor C(byte v){var c=new LiveryData.TextureColor();c.Color=new Color32(v,v,v,255);c.Count=1;return c;}d.Colors=new[]{C(120),C(77)};return made[i]=d;}
  /// Our eight skins lie next to the DLL, so the game's loader hands over a stand-in and we swap it here. Workshop skins pass through.
  public static void Swap(LiveryBehaviour __instance,ref LiveryData livery){
   try{var a=Graft.Get<Aircraft>(__instance,"aircraft");if(!a||!Plugin.Definition||((Unit)a).definition!=Plugin.Definition)return;var k=Graft.Get<LiveryKey>(__instance,"key");
    if(k.Type!=LiveryKey.KeyType.Builtin)return;livery=Skin(k.Index>=0&&k.Index<Skins.Length?k.Index:0);}catch(Exception e){Plugin.Log.LogError(e);}}
 }
}
