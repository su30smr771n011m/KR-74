using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KR74.Aam30
{
    internal static class Module
    {
        internal const string Id = "com.rvaleworks.kr74.aam30";
        internal const string Aam = "IFRIT_AAM30";
        const string Text = "A development of the Scythe, the AAM-30 uses a second burst of thrust to catch maneuvering aircraft at beyond visual range";
        static readonly Dictionary<WeaponMount,WeaponMount> Parents = new Dictionary<WeaponMount,WeaponMount>();
        static ManualLogSource log;
        static Action<Aircraft,Loadout.Mount,HardpointSet,GameObject> fitVentral;
        static Harmony harmony;
        static bool everywhere;

        /// KR-74: called once the weapons of the game and of the other mods are there. False when the missile already exists, because an older Ifrit mod has brought it, or when it could not be made.
        internal static bool Add(Encyclopedia book, ManualLogSource logger, bool all)
        {
            log = logger;
            everywhere = all;
            if (Encyclopedia.Lookup.ContainsKey(Aam)) return false;
            harmony = new Harmony(Id);
            try {
                AamDynamics.Install(harmony,log);
                AamFinClearance.Install(harmony);
                RotaryFit.Install(harmony);
                harmony.Patch(AccessTools.Method(typeof(MountedMissile),"AttachToHardpoint"),
                    prefix:new HarmonyMethod(typeof(Module),nameof(PlaceRound)),
                    postfix:new HarmonyMethod(typeof(Module),nameof(BayInterval)));
                harmony.Patch(AccessTools.Method(AccessTools.Inner(typeof(Hardpoint),"HardpointPylon"),"MatchesMount"),
                    prefix:new HarmonyMethod(typeof(Module),nameof(MatchPylon)));
                harmony.Patch(AccessTools.Method(typeof(WeaponChecker),"MountAllowedHQ"),
                    postfix:new HarmonyMethod(typeof(Module),nameof(RespectRestrictions)));
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("local.sukhoi.su35s",out var installed) && installed.Instance) {
                    var tunnel=installed.Instance.GetType().Assembly.GetType("Sukhoi.Tunnel");
                    var fit=tunnel?.GetMethod("Fit",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static,
                        null,new[]{typeof(Aircraft),typeof(Loadout.Mount),typeof(HardpointSet),typeof(GameObject)},null);
                    if(fit!=null && fit.ReturnType==typeof(void)) {
                        fitVentral=(Action<Aircraft,Loadout.Mount,HardpointSet,GameObject>)Delegate.CreateDelegate(
                            typeof(Action<Aircraft,Loadout.Mount,HardpointSet,GameObject>),fit);
                        harmony.Patch(AccessTools.Method(typeof(Hardpoint),"SpawnMount"),
                            postfix:new HarmonyMethod(typeof(Module),nameof(Flanker)){after=new[]{"local.sukhoi.su35s"}});
                    }
                }
                Register(book);
                AamSmoke.Warm();
                if (Encyclopedia.Lookup.ContainsKey(Aam)) return true;
                harmony.UnpatchSelf();
            } catch(Exception ex) {
                harmony.UnpatchSelf();
                log.LogError(ex);
            }
            return false;
        }

        // Three-round keys already exist in saved missions.
        static string BayKey(int bay, int count) =>
            Aam + (bay == 1 ? "_fore" : "_aft") + (count == 3 ? "" : "_" + count);

        static void PlaceRound(MountedMissile __instance, Aircraft __0, Hardpoint __1, WeaponMount __2,
            ref float ___railDelay, ref BayDoor[] ___bayDoors, ref float ___doorOpenDuration)
        {
            if(!__2 || !Parents.TryGetValue(__2,out var donor) ||
               !__0 || !__0.definition || __1==null || !__1.transform)return;
            var t=__instance.transform;
            if(__0.definition.jsonKey=="P_Trisurface1" && donor.jsonKey=="AAM2_single")
            {
                // Shift the Ternion saddle along with its entire launcher.
                // Keep the child seated on its guide throughout gear travel.
                var rack=__1.GetSpawnedPrefab();
                if(rack && rack.transform.parent==__1.transform && t.IsChildOf(rack.transform))
                {
                    switch(__1.transform.name)
                    {
                        case "hardpoint_HFL":
                        case "hardpoint_HFR": rack.transform.localPosition=new Vector3(0,-.045f,0); break;
                        case "hardpoint_HRL": rack.transform.localPosition=new Vector3(-.095f,-.030f,0); break;
                        case "hardpoint_HRR": rack.transform.localPosition=new Vector3( .095f,-.030f,0); break;
                    }
                }
                return;
            }
            if(__1.bayDoors==null || __1.bayDoors.Length==0)return;
            var local=t.localPosition;
            if(!BayFit.Place(__0.definition.jsonKey,__1.transform.name,donor.jsonKey,ref local,
                             out float delay,out float hold))return;
            foreach(var door in __1.bayDoors)if(!door)return;
            t.localPosition=local;
            // One Revoker seat per side has about 2 cm less travel clearance.
            // Only its mounted display is shortened. The projectile is shared.
            if(__0.definition.jsonKey=="Fighter1" && Mathf.Abs(local.x)<.10f)
            {
                var scale=t.localScale;
                scale.z=.994f;
                t.localScale=scale;
            }
            ___railDelay=delay;
            ___bayDoors=__1.bayDoors;
            ___doorOpenDuration=hold;
        }

        // A stock 0.70 s hold starts closing the doors before the adjusted
        // outer rails finish their travel. Bind only the new mounted instance
        // to its own two doors. Hardpoint defaults and other stores stay intact.
        static void BayInterval(Hardpoint __1, WeaponMount __2,
            ref BayDoor[] ___bayDoors, ref float ___doorOpenDuration)
        {
            if (!__2 || !Parents.ContainsKey(__2) || __1?.bayDoors==null || __1.bayDoors.Length!=2) return;
            var key=__2.jsonKey;
            if(key!=BayKey(1,__2.ammo) && key!=BayKey(2,__2.ammo)) return;
            if(!__1.bayDoors[0] || !__1.bayDoors[1]) return;
            ___bayDoors=__1.bayDoors;
            ___doorOpenDuration=1.05f;
        }

        // The Su-35S ventral adapter uses a literal key list. Let its own Fit,
        // Fire and release-preview hooks handle the new variant of each rail.
        static void Flanker(Aircraft __0,Loadout.Mount __1,HardpointSet __2,GameObject __result)
        {
            if (!__result || !__0 || !__0.definition || __0.definition.jsonKey!="SU35S" ||
                !__1.WeaponMount || !Parents.TryGetValue(__1.WeaponMount,out var donor)) return;
            if (donor.jsonKey=="AAM2_single" || donor.jsonKey=="AAM2_double")
                fitVentral(__0,Loadout.Mount.FromWeaponMountSafe(donor),__2,__result);
        }

        // HardpointPylon uses identity rather than geometry. Only substitute the
        // argument used for this one comparison. The actual loadout keeps its key.
        static void MatchPylon(ref Loadout.Mount __0)
        {
            if (__0.WeaponMount && Parents.TryGetValue(__0.WeaponMount,out var parent))
                __0 = Loadout.Mount.FromWeaponMountSafe(parent);
        }

        // Both the selector and host vet each mount by Unity name. A mission
        // can restrict the new option directly or restrict its Scythe rack.
        static void RespectRestrictions(WeaponMount __0,FactionHQ __1,ref bool __result)
        {
            if(__result && __0 && __1 && Parents.TryGetValue(__0,out var donor) &&
               __1.restrictedWeapons.Contains(donor.name))__result=false;
        }

        static void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        // Stock internal triple: one LOD, three independent downward-launch
        // objects, no separate rail geometry. Only extend that exact layout.
        static bool CanExpandTriple(WeaponMount donor)
        {
            var root=donor.prefab;
            var rounds=root.GetComponentsInChildren<MountedMissile>(true);
            var group=root.GetComponent<LODGroup>();
            if (!donor.missileBay || !group || group.lodCount!=1 || rounds.Length!=3 ||
                root.transform.childCount!=3 || root.GetComponentInChildren<NetworkIdentity>(true)) return false;
            var renderers=group.GetLODs()[0].renderers;
            var direction=AccessTools.Field(typeof(MountedMissile),"railDirection");
            var length=AccessTools.Field(typeof(MountedMissile),"railLength");
            var speed=AccessTools.Field(typeof(MountedMissile),"railSpeed");
            return renderers.Length==3 && rounds.All(r =>
                r.gameObject.activeSelf && r.enabled && r.transform.parent==root.transform &&
                r.transform.localRotation==Quaternion.identity && r.transform.localScale==Vector3.one &&
                renderers.Contains(r.GetComponent<MeshRenderer>()) &&
                (MountedMissile.RailDirection)direction.GetValue(r)==MountedMissile.RailDirection.Down &&
                (float)length.GetValue(r)==1f && (float)speed.GetValue(r)==3f);
        }

        static MountedMissile[] ExpandTriple(GameObject root, MountedMissile[] rounds, int count)
        {
            // Hardpoint.SpawnMount registers one weapon per active child. Clone
            // the complete mounted object before applying the shared folded mesh.
            // Native priority and sorting remain in control of launch and rearm.
            int original=rounds.Length;
            Array.Resize(ref rounds,count);
            for(int i=original;i<count;i++) {
                rounds[i]=Object.Instantiate(rounds[0],root.transform,false);
                rounds[i].name=rounds[0].name;
            }
            return rounds;
        }

        // The quad stacks two inverted launchpylon1 pairs. Each guide reaches
        // into the opposite round. Refit the private copy around the saddles.
        static void FitQuad(GameObject rack)
        {
            var upper=rack.transform.Find("doubleAdapter");
            var beam=rack.transform.Find("AAM2_double(Clone)/doubleAdapter");
            var post=rack.transform.Find("pylon2(Clone)");
            var rounds=rack.GetComponentsInChildren<MountedMissile>(true);
            bool Matches(Transform store)
            {
                var guide=store.parent;
                bool inverted=guide.parent==upper;
                return (inverted || guide.parent==beam) && guide.childCount==1 &&
                    Mathf.Abs(guide.localScale.y-.83f)<.001f &&
                    Mathf.Abs(guide.localPosition.y+(inverted ? .375f : .125f))<.001f &&
                    Mathf.Abs(inverted ? guide.localRotation.z : guide.localRotation.w)>.99999f &&
                    Mathf.Abs(store.localPosition.y+.178f)<.001f &&
                    Mathf.Abs(store.localRotation.w)>.99999f;
            }
            if(!upper || !beam || !post || upper.childCount!=2 || beam.childCount!=2 || post.childCount!=0 ||
               Mathf.Abs(upper.localPosition.y-.1f)>.001f || Mathf.Abs(upper.localScale.y-1.2f)>.001f ||
               Mathf.Abs(beam.localPosition.y+.2f)>.001f || Mathf.Abs(beam.localScale.y-1.2f)>.001f ||
               Mathf.Abs(post.localPosition.y+.1f)>.001f || Mathf.Abs(post.localScale.y-1.5f)>.001f ||
               Quaternion.Angle(upper.localRotation,Quaternion.identity)>.01f ||
               Quaternion.Angle(beam.localRotation,Quaternion.identity)>.01f ||
               Quaternion.Angle(post.localRotation,Quaternion.identity)>.01f ||
               rounds.Length!=4 || !rounds.All(r=>Matches(r.transform))) {
                log.LogWarning("Different SU30Q_AAM2_quad geometry. Retaining original bracket.");
                return;
            }

            // The forward-launch quad carries open blades. Center its brace
            // between the two tip envelopes and retain the post's upper seat.
            // Store origins, scales, colliders and rearm poses stay unchanged.
            const float braceDepth=.19f, offset=.035f, depth=.38f;
            var positions=rounds.Select(r=>r.transform.position).ToArray();
            var lift=-.3185f-beam.localPosition.y;
            beam.localPosition+=Vector3.up*lift;
            beam.localScale=Vector3.Scale(beam.localScale,new Vector3(1,braceDepth,1));
            var extension=new Vector3(1,1.52f,1);
            post.localScale=Vector3.Scale(post.localScale,extension);
            post.localPosition=Vector3.Scale(post.localPosition,extension);
            for(int i=0;i<rounds.Length;i++){
                var store=rounds[i].transform;
                var guide=store.parent;
                bool inverted=guide.parent==upper;
                float parentFactor=inverted ? 1f : braceDepth;
                float dy=inverted ? offset : -offset-lift;
                var pos=guide.localPosition;
                pos.y=pos.y/parentFactor+dy/guide.parent.localScale.y;
                guide.localPosition=pos;
                guide.localScale=Vector3.Scale(guide.localScale,new Vector3(1,depth/parentFactor,1));
                store.localScale=Vector3.Scale(store.localScale,new Vector3(1,1/depth,1));
                store.position=positions[i];
            }
        }

        static void Register(Encyclopedia __0)
        {
            if (Encyclopedia.Lookup.ContainsKey(Aam)) return;
            GameObject bank = null;
            try {
                bank = new GameObject("AAM-30 • inactive prototypes");
                bank.SetActive(false);
                Object.DontDestroyOnLoad(bank);
                Prepare(__0, bank.transform);
            } catch(Exception ex) {
                if (bank) Object.Destroy(bank);
                log.LogError("Could not register AAM-30. " + ex);
            }
        }

        static void Prepare(Encyclopedia book, Transform bank)
        {
            var hashes = new HashSet<int>(Resources.FindObjectsOfTypeAll<NetworkIdentity>().Select(n=>n.PrefabHash));
            int hash = 0x4B670030;
            GameObject Clone(GameObject old, string name)
            {
                var copy = Object.Instantiate(old,bank,false);
                copy.name = name;
                foreach(var n in copy.GetComponentsInChildren<NetworkIdentity>(true)) {
                    n.ClearSceneId();
                    while (!hashes.Add(hash)) ++hash;
                    n.PrefabHash=hash++;
                }
                copy.SetActive(true);
                return copy;
            }

            var lookup = Encyclopedia.WeaponLookup;
            var ifrit = (AircraftDefinition)Encyclopedia.Lookup["Multirole1"];
            var sets = ifrit.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
            var triple = lookup["AAM2_triple_internal"];
            Check(sets[1].weaponOptions.Contains(triple) && sets[2].weaponOptions.Contains(triple), "Unexpected Ifrit bay layout");
            var original = lookup["AAM2_single"].info;
            var template = original.weaponPrefab.GetComponent<Missile>();
            Check(template && template.GetWeaponInfo()==original && original.shortName=="AAM-29", "Unexpected Scythe");
            var info = Object.Instantiate(original);
            var def = Object.Instantiate((MissileDefinition)template.definition);
            var projectile = Clone(original.weaponPrefab,Aam);
            var missile = projectile.GetComponent<Missile>();
            def.name = def.jsonKey = Aam;
            def.unitName = def.code = def.bogeyName = missile.unitName = info.shortName = info.weaponName = "AAM-30";
            def.description = info.description = Text;
            info.name = Aam+"_Info";
            info.maxSpeed = -1; // A live UI may have cached the donor's speed.
            def.unitPrefab = info.weaponPrefab = projectile;
            ((Unit)missile).definition=def;
            AccessTools.Field(typeof(Missile),"info").SetValue(missile,info);
            AamArt.Apply(projectile);
            info.weaponIcon=AamArt.Icon(original.weaponIcon);
            var bounds=AamArt.DeployedBounds;
            def.length=bounds.size.z; def.width=bounds.size.x; def.height=bounds.size.y;
            AamDynamics.Configure(missile,info);
            AamAudio.Configure(missile);
            AamExhaust.Configure(missile);
            def.value=info.costPerRound;
            def.CacheMass();
            Check(def.mass==180f && missile.GetMass()==180f && template.GetMass()==160f &&
                template.GetWeaponInfo()==original && info.weaponIcon && info.weaponIcon!=original.weaponIcon &&
                missile.GetWeaponInfo()==info && missile.definition==def, "Projectile validation failed");

            var mounts=new Dictionary<WeaponMount,WeaponMount>();
            var ordered=new List<WeaponMount>();
            var aliases=new Dictionary<WeaponMount,WeaponMount>();
            var additions=new List<KeyValuePair<List<WeaponMount>,WeaponMount>>();
            void AddTo(HardpointSet slot, WeaponMount mount)
            {
                if(!additions.Any(a=>a.Key==slot.weaponOptions && a.Value==mount))
                    additions.Add(new KeyValuePair<List<WeaponMount>,WeaponMount>(slot.weaponOptions,mount));
            }
            WeaponMount Make(WeaponMount donor, string key, int bay=0, int count=3)
            {
                Check(!lookup.ContainsKey(key) && !ordered.Any(w=>w.jsonKey==key), "Duplicate key "+key);
                var rack = Object.Instantiate(donor);
                rack.name=rack.jsonKey=key;
                rack.prefab=Clone(donor.prefab,key);
                if(donor.jsonKey=="SU30Q_AAM2_quad")FitQuad(rack.prefab);
                var rounds=rack.prefab.GetComponentsInChildren<MountedMissile>(true);
                Check(rounds.Length>0 && rounds.Length==donor.ammo, "Round count "+key);
                if(donor.jsonKey=="AAM2x8" && !RotaryFit.Configure(rack.prefab.transform,rounds))
                    log.LogWarning("Different AAM2x8 geometry. Keeping original rotary layout.");
                if(bay!=0 && count>3) rounds=ExpandTriple(rack.prefab,rounds,count);
                rack.info=info;
                rack.ammo=rounds.Length;
                rack.mountName=rack.info.weaponName+(rack.ammo>1 ? " x"+rack.ammo : "");
                rack.description=rack.info.description;
                for(int i=0;i<rounds.Length;i++)
                {
                    var r=rounds[i];
                    r.info=rack.info;
                    if(donor.jsonKey=="Aryx_KingRaptor_StealthPod_AAM2_2x")
                    {
                        // These rails travel with the pod doors and fire
                        // forward. Keep their two original hinge references.
                        var pos=r.transform.localPosition;
                        pos.x=Mathf.Sign(pos.x)*.2411326f;
                        r.transform.localPosition=pos;
                        AccessTools.Field(typeof(MountedMissile),"railDelay").SetValue(r,.40f);
                        AccessTools.Field(typeof(MountedMissile),"doorOpenDuration").SetValue(r,.75f);
                    }
                    AamArt.Apply(r.gameObject);
                    if (bay!=0)
                    {
                        r.transform.localPosition=BayLayouts.Position(bay,count,i);
                        AccessTools.Field(typeof(MountedMissile),"railDelay").SetValue(r,.45f);
                    }
                }
                if(bay!=0 && count>3) {
                    // LODGroup keeps an explicit list. New children otherwise
                    // remain visible beyond the distance where the donor culls.
                    var group=rack.prefab.GetComponent<LODGroup>();
                    var levels=group.GetLODs();
                    levels[0].renderers=rounds.Select(r=>r.GetComponent<Renderer>()).ToArray();
                    group.SetLODs(levels);
                    group.RecalculateBounds();
                }
                rack.Initialize();
                // Inactive parents prevent Initialize's active-only child count.
                rack.mass=rack.emptyMass+rack.info.massPerRound*rack.ammo;
                Check(rack.ammo==rounds.Length && rack.info.massPerRound>0 && rounds.All(r=>r.info==rack.info) &&
                      rack.info==info, "Invalid mounted info "+key);
                ordered.Add(rack);
                aliases.Add(rack,donor);
                return rack;
            }

            var donors=book.weaponMounts.Where(w=>w && w.info==original && w.prefab && w.ammo>0 &&
                w.prefab.GetComponentsInChildren<MountedMissile>(true).Length==w.ammo)
                .OrderBy(w=>w.jsonKey,StringComparer.Ordinal).ToArray();
            foreach(var old in donors) mounts.Add(old,Make(old,Aam+"_"+old.jsonKey));
            Check(mounts.ContainsKey(triple) && mounts.ContainsKey(lookup["AAM2_single"]), "Missing Scythe racks");
            var fore=Make(triple,BayKey(1,3),bay:1);
            var aft=Make(triple,BayKey(2,3),bay:2);
            foreach (var aircraft in book.aircraft)
            {
                if(!aircraft || !aircraft.unitPrefab) continue;
                var plane=aircraft.unitPrefab.GetComponent<Aircraft>();
                if(!plane || !plane.weaponManager) continue;
                bool kr74 = aircraft.jsonKey=="KR74";
                if(!everywhere && !kr74) continue;
                foreach(var s in plane.weaponManager.hardpointSets)
                {
                    if(s?.weaponOptions==null || (kr74 && (s.name==Arms.Front || s.name==Arms.Rear))) continue;
                    foreach(var w in s.weaponOptions)
                        if(w && mounts.TryGetValue(w,out var copy))
                            AddTo(s, w==triple && aircraft==ifrit && s==sets[2] ? aft :
                                w==triple && aircraft==ifrit && s==sets[1] ? fore : copy);
                }
            }
            // Each new rack belongs only to its measured KR-67 bay.
            if(CanExpandTriple(triple)) {
                for(int count=4;count<=5;count++)
                    for(int bay=1;bay<=2;bay++)
                        if(count<=BayLayouts.CountLimit(bay))
                            AddTo(sets[bay],Make(triple,BayKey(bay,count),bay:bay,count:count));
            } else log.LogWarning("Unexpected internal triple. Skipping higher-capacity Ifrit racks.");

            // Append after existing indices so all original preset and mission keys survive.
            var start=book.IndexLookup.Count;
            void Index(INetworkDefinition item) {
                item.LookupIndex=book.IndexLookup.Count;
                book.IndexLookup.Add(item);
            }
            try {
                Index(def);
                book.missiles.Add(def);
                Encyclopedia.Lookup.Add(Aam,def);
                foreach(var m in ordered) {
                    Index(m);
                    book.weaponMounts.Add(m);
                    lookup.Add(m.jsonKey,m);
                    Parents.Add(m,aliases[m]);
                }
                foreach(var pair in additions) pair.Key.Add(pair.Value);
                // The Su-35S front/rear interlock snapshots eligible rear stores
                // at registration. Only extend the rules on this aircraft.
                var flanker=book.aircraft.FirstOrDefault(x=>x && x.jsonKey=="SU35S");
                if(flanker && flanker.unitPrefab &&
                   BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("local.su30r.runtime",out var su30) &&
                   su30.Instance && su30.Instance.GetType().Assembly.GetType("SU30R.Runtime.SU30RLoadoutRules") is Type type &&
                   flanker.unitPrefab.GetComponent(type) is Component rules)
                {
                    int count=MountRules.Extend(rules,mounts.ToDictionary(p=>p.Key.jsonKey,p=>p.Value.jsonKey));
                    log.LogInfo($"AAM-30 inherited {count} Su-35S loadout conflicts.");
                }
            } catch {
                foreach(var pair in additions) pair.Key.Remove(pair.Value);
                foreach(var m in ordered) {
                    if(lookup.TryGetValue(m.jsonKey,out var found) && found==m) lookup.Remove(m.jsonKey);
                    Parents.Remove(m);
                    book.weaponMounts.Remove(m);
                }
                book.IndexLookup.RemoveRange(start,book.IndexLookup.Count-start);
                book.missiles.Remove(def);
                Encyclopedia.Lookup.Remove(Aam);
                throw;
            }
            log.LogInfo($"Registered {def.unitName}, {def.mass} kg, {ordered.Count} mounts, {additions.Count} station options. "+
                string.Join(", ",ordered.Select(m=>m.jsonKey)));
        }
    }
}
