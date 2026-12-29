using System;using System.Collections.Generic;using System.IO;using System.Linq;using BepInEx;using BepInEx.Configuration;using BepInEx.Logging;using HarmonyLib;using Mirage;using NuclearOption.SavedMission;using Newtonsoft.Json.Linq;using UnityEngine;using UnityEngine.SceneManagement;
using Obj=UnityEngine.Object;
namespace KR74 {
 [BepInPlugin(Id,"KR-74",Version)]
 // the AAM-30 goes into the game after these have done their part, if they are there
 [BepInDependency(Blue,BepInDependency.DependencyFlags.SoftDependency)][BepInDependency(Ifrit,BepInDependency.DependencyFlags.SoftDependency)]
 [BepInDependency("local.su30r.runtime",BepInDependency.DependencyFlags.SoftDependency)][BepInDependency("local.sukhoi.su35s",BepInDependency.DependencyFlags.SoftDependency)]
 public sealed class Plugin:BaseUnityPlugin {
  public const string Id="com.rvaleworks.kr74",Version="1.0.1";const string Blue="com.nikkorap.blueprinter",Ifrit="local.ifrit.modernization";internal static ManualLogSource Log;internal static ConfigEntry<float> Sheen,EngineVolume;internal static ConfigEntry<bool> EngineSound,Limits,Heavier,OwnComputer,OwnFlame,OwnMovie,Line,Worn,Sight;static ConfigEntry<bool> everywhere;static bool wait;public static AircraftDefinition Definition;static GameObject bank;
  void Awake(){
   Log=Logger;Files.Folder=Path.GetDirectoryName(Info.Location);
   Sheen=Config.Bind("Look","CanopySheen",.6f,new ConfigDescription("Strength of the purple, green and yellow sheen on the canopy. 0 turns it off.",new AcceptableValueRange<float>(0,1)));
   EngineSound=Config.Bind("Sound","OwnEngineSound",true,"The KR-74's own engine sound. Off: it sounds like the KR-67. Takes effect after a restart.");
   EngineVolume=Config.Bind("Sound","EngineVolume",1f,new ConfigDescription("How loud the KR-74's own engine sound is. 1 fits next to the game's other jets.",new AcceptableValueRange<float>(0,1.5f)));
   everywhere=Config.Bind("AAM-30","OtherAircraft",true,"Offer the AAM-30 on every aircraft that carries the AAM-29. Off: only on the KR-74.");
   Limits=Config.Bind("Missions","SameLimitsAsTheKR67",true,"Some missions forbid aircraft or weapons. On: where the KR-67 is forbidden the KR-74 is too, and its launchers follow the stock racks they stand in for. Off: such limits do not touch the KR-74. In multiplayer the host's setting counts.");
   Heavier=Config.Bind("Flight","HeavierFeel",true,"How the KR-74 flies. On: she shows more angle of attack, loses more speed in turns, needs more runway when heavy and rolls a little slower. Off: as she flew up to preview 12. Counts for the next KR-74 you take from a hangar, no restart needed.");
   Heavier.SettingChanged+=(s,e)=>{try{Feel.Apply(Heavier.Value);Log.LogInfo("Heavier feel "+(Heavier.Value?"on":"off")+" for the next KR-74");}catch(Exception x){Log.LogError(x);}};
   OwnComputer=Config.Bind("Flight","OwnFlyByWire",true,"The KR-74's own fly-by-wire. On: the nose goes where you point it and stays there, a short tap moves it only a little, and a roll stops when you let go. Off: the game's fly-by-wire, as up to preview 15. Works right away, also in the air. Computer pilots always use the game's.");
   OwnFlame=Config.Bind("Look","BurnerFlame",true,"The KR-74's own afterburner flame: a row of flat shock diamonds that fit the square nozzles, in blue-violet gas, pale pink inside. Off: the KR-67's flame, as up to now. Works right away.");
   OwnMovie=Config.Bind("Look","OwnStartupMovie",true,"The cockpit screen draws the KR-74 while she starts up. Off: the KR-67's movie. Works from the next start-up on.");
   Line=Config.Bind("Look","CanopyLine",true,"A strip of black tape on the middle of the canopy glass, from its rear edge to just ahead of the pilot's head. Looking up and back it shows which way the nose points. Works right away.");
   Worn=Config.Bind("Look","WornGlass",true,"Fine scratches, wipe marks and dirt along the frame on the canopy glass, seen from inside, most of all around the sun. Off: the plain glass of the KR-67. Works right away.");
   var chute=Config.Bind("Flight","BrakeChuteFromKmh",130f,new ConfigDescription("Slowest speed in km/h at which the brake chutes open on a runway: wheels on the ground, brakes held for half a second, throttle all the way back. They never open on a ship. 400 or more: they stay packed.",new AcceptableValueRange<float>(60,400)));BrakeChute.FromKmh=chute.Value;chute.SettingChanged+=(a,b)=>BrakeChute.FromKmh=chute.Value;
   Sight=Config.Bind("Look","GunSight",true,"The KR-74's own gunsight, after the F-16's EEGS: a funnel without a lock, a ring with a dot from 3.5 km with one, and a plain cross where the gun points. Off: the game's own sight. Works right away.");
   Kitchen.Ask(Config.Bind("Livery","WriteLiveryKit",false,"Paint your own skin: set this to true and go to the main menu. The mod writes a folder BepInEx/KR-74 livery kit with the model, the texture sheets, a layered file for image editors, a map with the names of the parts and a how-to, about 110 MB, then sets this back to false. A folder that is already there is never touched."));
   Gunsight.On=Sight.Value;Sight.SettingChanged+=(x,e)=>Gunsight.On=Sight.Value;
   OwnFlame.SettingChanged+=(s,e)=>Flame.Wish=OwnFlame.Value?new Flame.Look():null;if(OwnFlame.Value)Flame.Wish=new Flame.Look();
   var h=new Harmony(Id);
   h.Patch(AccessTools.Method(typeof(Encyclopedia),"AfterLoad",Type.EmptyTypes),postfix:new HarmonyMethod(typeof(Plugin),nameof(Loaded)){priority=Priority.First});
   h.Patch(AccessTools.Method(typeof(Hangar),"GetAvailableAircraft"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Offer)));
   h.Patch(AccessTools.Method(typeof(Hangar),"CanSpawnAircraft"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Offer)),postfix:new HarmonyMethod(typeof(Plugin),nameof(Room)));
   h.Patch(AccessTools.Method(typeof(Hangar),"TrySpawnAircraft"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Who)),finalizer:new HarmonyMethod(typeof(Plugin),nameof(Done)));
   h.Patch(AccessTools.Method(typeof(Hangar),"SpawnAircraft"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Forward)),finalizer:new HarmonyMethod(typeof(Plugin),nameof(Back)));
   h.Patch(AccessTools.Method(typeof(LiveryBehaviour),"SetLivery"),prefix:new HarmonyMethod(typeof(Show),nameof(Show.Swap)));
   Rack.Hook(h);Arms.Hook(h);Show.Hook(h);RadarFaces.Hook(h);EngineMap.Hook(h);Spool.Hook(h);Irst.Hook(h);Taxi.Hook(h);FlightComputer.Hook(h);PodStore.Hook(h);try{Gunsight.Hook(h);}catch(Exception x){Log.LogError("The KR-74 keeps the game's own gunsight. "+x);}
   // with Blueprinter the AAM-30 waits for the aircraft that it loads. An older Ifrit mod that still brings the missile goes first
   if(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Blue,out var bp)&&bp.Instance){
    var ops=AccessTools.Method(bp.Instance.GetType().Assembly.GetType("Blueprinter.PatchRunner"),"ApplyAllOps");
    // a finalizer runs after everything else, also when a broken aircraft file stops Blueprinter halfway
    if(ops!=null){h.Patch(ops,finalizer:new HarmonyMethod(typeof(Plugin),nameof(Late)));wait=true;}}
   SceneManager.sceneLoaded+=(s,m)=>{try{int n=Arms.Follow();if(n>0)Log.LogInfo(n+" more stores of the KR-67 taken over");}catch(Exception e){Log.LogError(e);}};
  }
  bool told;
  void OnApplicationQuit()=>Kitchen.Quit();
  /// The engine sound gets ready while the menu is open, then this has nothing more to do.
  void Update(){
   Kitchen.Step();if(told||!Definition)return;EngineVoice.Bank.Step();
   if(EngineVoice.Bank.Error!=null){told=true;Log.LogError("The KR-74's own engine sound could not be loaded, it sounds like the KR-67. "+EngineVoice.Bank.Error);}
   else if(EngineVoice.Bank.Ready||!EngineSound.Value){told=true;if(EngineSound.Value)Log.LogInfo("KR-74 engine sound ready");}}
  static void Loaded(Encyclopedia __instance){
   var w=System.Diagnostics.Stopwatch.StartNew();
   try{Make(__instance);Log.LogInfo($"KR-74 ready after {w.ElapsedMilliseconds} ms. Empty mass {Definition.mass:F0} kg");if(!wait)Late(__instance);}
   catch(Recipe.Changed e){Log.LogError("The KR-74 is not in the game: "+e.Message+". The game was probably updated, look for a new version of this mod.");Kitchen.Word.Tell("KR-74: this version of the mod does not fit this version of the game. Look for an update of the mod.");Kitchen.Leave();if(bank&&!Definition)Obj.Destroy(bank);}
   catch(Exception e){Log.LogError("The KR-74 could not be built, the rest of the game is unaffected. "+e);if(!Definition)Kitchen.Leave();if(bank&&!Definition)Obj.Destroy(bank);}}
  /// The AAM-30 is a part of this mod. If an older Ifrit mod has already brought the same missile, that one is used and nothing is there twice.
  static void Late(Encyclopedia __0){
   if(!Definition)return;
   try{if(Arms.Heat())Log.LogInfo("IRM-S5 of the weapons pack fits the side bays and the wing tips");}catch(Exception e){Log.LogError("The IRM-S5 could not be added. "+e);}
   try{int n=Arms.Theirs();if(n>0)Log.LogInfo(n+" launchers for weapons of other mods");}catch(Exception e){Log.LogError(e);}
   try{
    bool own=Aam30.Module.Add(__0,Log,everywhere.Value);if(!Arms.Late())return;Loads(Definition.aircraftParameters);
    Log.LogInfo(own?"AAM-30 ready, with its launchers and pods for the KR-74":"The AAM-30 was already there, brought by the Ifrit mod. The KR-74 uses that one");}
   catch(Exception e){Log.LogError("The AAM-30 could not be added, the KR-74 flies with its other weapons. "+e);}}
  static void Make(Encyclopedia enc){
   if(!Encyclopedia.Lookup.TryGetValue("Multirole1",out var u)||!(u is AircraftDefinition q))throw new KeyNotFoundException("the KR-67 is missing");
   Definition=null;if(bank)Obj.Destroy(bank);bank=new GameObject("KR74_bank");bank.SetActive(false);Obj.DontDestroyOnLoad(bank);bank.hideFlags=HideFlags.HideAndDontSave;
   Kitchen.Open(q.unitPrefab);if(Files.Data==null)Files.Load();
   EngineMap.Read(Files.Data["engine"]);
   var j=new Jet(q.unitPrefab,bank.transform);var air=j.Root.GetComponent<Aircraft>();
   Arms.Make(enc,bank.transform,j,q.unitPrefab);Show.Page(j,bank.transform);
   var id=j.Root.GetComponent<NetworkIdentity>();int hash=0x4b523734;var used=new HashSet<int>(Resources.FindObjectsOfTypeAll<NetworkIdentity>().Where(n=>n!=id).Select(n=>n.PrefabHash));while(used.Contains(hash))hash++;id.PrefabHash=hash;id.ClearSceneId();
   var d=Obj.Instantiate(q);var p=Obj.Instantiate(q.aircraftParameters);
   foreach(var f in Files.Data["definition"]){var n=(string)f["field"];if(n=="m_Name"||n=="mapIcon"||n=="unitPrefab"||n=="aircraftParameters"||n=="mass")continue;Graft.Put(d,n,f["new"],null);}
   foreach(var f in Files.Data["parameters"])if((string)f["field"]!="m_Name")Graft.Put(p,(string)f["field"],f["new"],null);
   d.name="KR74";p.name="KR74_parameters";d.unitPrefab=j.Root;d.aircraftParameters=p;d.mapIcon=Files.Pic("KR74_mapicon.png");d.RichPresenceOverride="";p.StatusDisplay=Show.Status(p.StatusDisplay,bank.transform);
   var bdf=p.liveries.First(l=>l.faction&&l.faction.factionName.StartsWith("Bos"));var pala=p.liveries.First(l=>l.faction&&!l.faction.factionName.StartsWith("Bos"));
   p.liveries=Show.Names.Select((n,k)=>new AircraftParameters.Livery{name=n,faction=(k<4?bdf:pala).faction,assetReference=(k<4?bdf:pala).assetReference}).ToList();
   Feel.Make(j.Root,p);j.Root.AddComponent<FlightComputer>();j.Root.AddComponent<FuelLoad>();j.Root.AddComponent<Flame>();p.HUDExtras=FuelText.Hud(p.HUDExtras,bank.transform);p.physicalHUDExtras=FuelText.Hud(p.physicalHUDExtras,bank.transform);
   Loads(p);((Unit)air).definition=d;air.unitName=d.unitName;
   enc.aircraft.RemoveAll(x=>x&&x.jsonKey==d.jsonKey);((INetworkDefinition)d).LookupIndex=enc.IndexLookup.Count;enc.IndexLookup.Add(d);enc.aircraft.Add(d);Encyclopedia.Lookup[d.jsonKey]=d;Graft.Set(enc,"aircraftAndVehiclesCache",null);d.CacheMass();Definition=d;}
  static WeaponMount M(string k)=>string.IsNullOrEmpty(k)?null:Encyclopedia.WeaponLookup.TryGetValue(k,out var m)?m:null;
  /// One entry per station, in the order of the stations. What the game does not have stays empty.
  static Loadout Load(JToken q){var l=new Loadout(Arms.Sets.Select(s=>{var m=M((string)q["mounts"][s.name]);return m?Loadout.Mount.FromWeaponMountSafe(m):Loadout.Mount.Empty;}).ToList());l.DebugCopyRuntimeToInspector();return l;}
  /// The load a player finds in the menu, and the ones the computer pilots choose from. Again as soon as the AAM-30 is there.
  static void Loads(AircraftParameters p){
   var q=Files.Data["stations"]["loadouts"];bool All(JToken l)=>((JObject)l["mounts"]).Properties().All(x=>M((string)x.Value));
   p.DefaultPlayerLoadout=Load(q.First(l=>(bool?)l["default"]==true));
   p.StandardLoadouts=q.Where(l=>(bool)l["ai"]&&All(l)).Select(l=>new StandardLoadout{Name=(string)l["name"],loadout=Load(l),FuelRatio=(float)l["fuel"]}).ToArray();}
  static readonly HashSet<int> seen=new HashSet<int>();
  /// The back wall of the small underground hangar is 10.3 m behind the spot, the jet's tail reaches 11.6 m back: it would break off there. In this hangar the jet comes out 2.5 m further forward.
  /// Everywhere else the spot of the definition fits. On the carrier's lift only 24 cm are left in front of the nose, so it must not move there
  static void Forward(Hangar __instance,AircraftDefinition definition,out Vector3? __state){
   __state=null;if(!Definition||definition!=Definition)return;var k=Kind(__instance);float f=k=="hangar_underground_small"?2.5f:k==Small?Ahead-definition.spawnOffset.z:0;if(f==0)return;
   __state=definition.spawnOffset;definition.spawnOffset+=Vector3.forward*f;}
  static void Back(AircraftDefinition definition,Vector3? __state){if(__state.HasValue)definition.spawnOffset=__state.Value;}
  /// The small concrete shelter is shorter than the jet. There it starts in front of the door, which folds down to 16 m ahead of the shelter's middle, and only while no bigger hangar of the base is free and nothing stands in the way.
  const string Small="shelter1";const float Ahead=27f;
  static string Kind(Hangar h){var u=Graft.Get<Unit>(h,"attachedUnit");return u&&u.definition?u.definition.jsonKey:null;}
  /// Only a player gets that start. A computer pilot is not used to so little room up to the taxiway: at one shelter it rolled straight over it into the sand and broke its nose leg.
  static bool robot;static void Who(object __0)=>robot=!(__0 as UnityEngine.Object);static void Done()=>robot=false;
  static void Room(Hangar __instance,AircraftDefinition definition,ref bool __result){
   if(!__result||!Definition||definition!=Definition||Kind(__instance)!=Small)return;if(robot){__result=false;return;}
   var b=Graft.Get<Airbase>(__instance,"parentAirbase");if(b&&b.hangars.Any(h=>h&&Kind(h)!=Small&&h.CanSpawnAircraft(Definition))){__result=false;return;}
   var s=Graft.Get<Transform>(__instance,"spawnTransform");__result=!Physics.CheckBox(s.position+s.up*3.4f+s.forward*(Ahead+2),new Vector3(9.4f,2.4f,11.7f),s.rotation,~0,QueryTriggerInteraction.Ignore);}
  static void Offer(Hangar __instance){
   if(!Definition||!seen.Add(__instance.GetInstanceID()))return;
   var a=Graft.Get<AircraftDefinition[]>(__instance,"availableAircraft");
   if(a==null||a.Contains(Definition)||!a.Any(x=>x&&x.jsonKey=="Multirole1"))return;
   Graft.Set(__instance,"availableAircraft",a.Concat(new[]{Definition}).ToArray());}
 }
}
