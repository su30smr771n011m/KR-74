using HarmonyLib;using UnityEngine;
namespace KR74 {
 /// The radar has three faces and sees one round cone, as every radar of the game does. The big face in front reaches further than the two small ones at its sides:
 /// up to "front" degrees off the nose the radar has its full range, from there to the edge of the cone the range divided by "reach".
 public sealed class RadarFaces:MonoBehaviour {
  public float front=60,reach=1.3f;
  /// the game compares the distance with the range. For the side faces the target counts as "reach" times further away, everything else in the radar stays the game's own
  static void Before(Radar __instance,IRadarReturn radarReturn,ref float dist){
   if(!__instance.TryGetComponent(out RadarFaces f)||!(radarReturn is Component c)||!c)return;
   var eye=__instance.GetScanPoint();if(Vector3.Angle(c.transform.position-eye.position,eye.forward)>f.front)dist*=f.reach;}
  public static void Hook(Harmony h)=>h.Patch(AccessTools.Method(typeof(Radar),"CanSeeRadarReturn"),prefix:new HarmonyMethod(typeof(RadarFaces),nameof(Before)));
 }
}
