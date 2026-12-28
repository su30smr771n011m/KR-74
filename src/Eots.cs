using System.Collections.Generic;using NuclearOption.Jobs;using UnityEngine;
namespace KR74 {
/// The window under the nose. The game's own rule for finding things by eye (visibility of the target times a factor, never more than a cap, free line of sight),
/// so weather plays no part. Only with a better glass and only for what stands on the ground or swims. Wanted: a tank at about 16 km, the jet's own laser reaches 15.
/// The camera every aircraft has stays as it is and looks all round. Nothing to aim and nothing to press: what it finds shows up and can be selected.
public sealed class Eots:TargetDetector {
 public float every=2,factor=2.5f,cap=16000;                              // seconds, times the visibility of the target, metres
 public float side=30;                                                   // degrees to each side of the nose, no limit up or down. Beyond that only the all-round camera
 public float slow=40,low=6;                                              // an aircraft slower than that (m/s) and lower than that (m) counts as standing on the ground
 readonly List<Unit> near=new List<Unit>(200);
 protected override void Awake(){Graft.Set(this,"checkInterval",every);Graft.Set(this,"alertCheckInterval",every);base.Awake();}
 protected override void TargetDetector_OnApplyDamage(UnitPart.OnApplyDamage e){if(e.detached||e.hitPoints<=0)DisableTargetDetector();}
 public bool Wanted(Unit u)=>u&&!u.disabled&&!(u is Scenery)&&!(u is Missile)&&!(u is Aircraft a&&(a.speed>slow||a.radarAlt>low));
 public bool Looks(Vector3 way){var to=attachedUnit.transform.InverseTransformDirection(way);return Mathf.Abs(Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg)<=side;}
 /// up to how many metres it finds this one
 public float Reach(Unit u)=>Mathf.Min(cap,u.GetVisibility()*factor);
 protected override void TargetSearch(){
  var own=attachedUnit.NetworkHQ;var eye=scanner.position;var ask=DetectorManager.GetLoSRequests();
  BattlefieldGrid.GetUnitsInRangeNonAlloc(eye.ToGlobalPosition(),cap,near);
  for(int i=0;i<near.Count;i++){var u=near[i];
   if(!Wanted(u)||u.NetworkHQ==own)continue;
   var way=u.transform.position-eye;float r=Reach(u),far=way.sqrMagnitude;
   if(far>r*r||far<1||!Looks(way))continue;
   ask.Add(new DetectionRequest(this,u,null,0,0));}}
}
}
