using UnityEngine;

namespace KR74.Aam30
{
    // A Scythe rack can serve several entirely different bays. Only change a
    // spawned AAM-30 at a measured socket, before the game saves its rearm pose.
    internal static class BayFit
    {
        internal static bool Place(string aircraft, string socket, string rack,
                                   ref Vector3 pos, out float delay, out float hold)
        {
            delay=hold=0f;
            switch(aircraft)
            {
                case "UCAV1":
                    if(rack!="AAM2_single_internal" || (socket!="weaponBay_L1" && socket!="weaponBay_R1"))return false;
                    delay=.10f; hold=.50f;
                    return true;
                case "SmallFighter1":
                    if(rack!="AAM2_single_internal" ||
                      (socket!="weaponBayMount_L" && socket!="weaponBayMount_R" &&
                       socket!="weaponBayMount_LL" && socket!="weaponBayMount_RR"))return false;
                    pos=new Vector3(0,-.067f,.236f);
                    delay=.10f; hold=.80f;
                    return true;
                case "Fighter1":
                    if(rack!="AAM2_double_internal" ||
                       (socket!="weaponbayMount_L" && socket!="weaponbayMount_R"))return false;
                    float side=socket=="weaponbayMount_L" ? 1f : -1f;
                    // Both the stock (-.162/.184) and adjusted seats select
                    // the same branch if registration runs a second time.
                    pos=pos.x*side<.10f ? new Vector3(.055f*side,-.192f,.239f)
                                        : new Vector3(.295f*side,-.192f,.234f);
                    delay=.15f; hold=.70f;
                    return true;
                case "Aryx_Interceptor1":
                    if(rack!="Aryx_Interceptor1_AAM2_Quad_Internal" ||
                       (socket!="Pylon_Weaponbay_Front" && socket!="Pylon_Weaponbay_Rear"))return false;
                    pos.x=Mathf.Sign(pos.x)*(Mathf.Abs(pos.x)<.25f ? .120f : .360f);
                    if(socket=="Pylon_Weaponbay_Rear"){pos.y=-.012f;pos.z=.296f;}
                    delay=.24f; hold=.80f;
                    return true;
                case "Aryx_F22E_StrikeRaptor":
                    if(rack=="Aryx_KingRaptor_AAM2_x3_Internal_Compact" &&
                       (socket=="Pylon_Weaponbay_L" || socket=="Pylon_Weaponbay_R"))
                        pos=new Vector3(Mathf.Abs(pos.x)>.1f ? Mathf.Sign(pos.x)*.28f : 0f,-.30f,.059f);
                    else if(rack=="Aryx_KingRaptor_AAM2_x2_Internal_Compact" &&
                       (socket=="Pylon_Weaponbay_L_Outer" || socket=="Pylon_Weaponbay_R_Outer"))
                        pos=new Vector3(Mathf.Sign(pos.x)*.14f,-.30f,.16f);
                    else if(rack=="AAM2_single_internal" &&
                       (socket=="Pylon_Weaponbay_L_Inner" || socket=="Pylon_Weaponbay_R_Inner"))
                        pos=new Vector3(0,-.288f,.067f);
                    else return false;
                    delay=.24f; hold=1f;
                    return true;
                case "Aryx_LightFighter1":
                    if(socket!="Pylon_Weaponbay" || rack!="AAM2_double_internal")return false;
                    pos.y=-.079f;
                    delay=.20f; hold=.75f;
                    return true;
                case "P_Trisurface1":
                    if(rack!="AAM2_triple_internal" || (socket!="weaponBay_F" && socket!="weaponBay_R"))return false;
                    if(socket=="weaponBay_R" && Mathf.Abs(pos.x)<.05f)pos=new Vector3(0,-.128f,.316f);
                    delay=.52f; hold=1f;
                    return true;
                default:
                    return false;
            }
        }
    }
}
