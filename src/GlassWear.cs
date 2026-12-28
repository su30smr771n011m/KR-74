using System.Collections.Generic;using System.Linq;using UnityEngine;
namespace KR74 {
/// The canopy glass as the crew sees it from inside. The game's own glass shader throws the light of the sun about where the glass is scratched or dirty; up to preview 18 it did so with the KR-67's pictures,
/// made for other panes: their dark rim ran right through the view as a curved edge, and the specks were stretched. This glass gets its own three pictures (Source\Glass\glass.py): fine scratches and pits, wipe marks, dirt along the frame.
/// The pictures lie on the glass by true length, so a scratch is as fine at the side as on top.
public static class GlassWear {
 public const float Sheet=4.6f,Tile=.46f;                  // metres across the sheet and across the repeating tile, as in glass.py
 public static float Strength=.3f,Wide=40,Narrow=6;       // how much light the scratches throw, and how far around the sun

 public static void Make(GameObject g){
  var old=g.GetComponent<Renderer>().sharedMaterial;var plain=g.GetComponent<MeshFilter>().sharedMesh;var laid=Lay(plain);
  var worn=new Material(old){name="KR74_glass_int",hideFlags=HideFlags.DontUnloadUnusedAsset};worn.SetTexture("Texture2D_15033af04b7f42909945f09cd1b851a9",Files.Tex("KR74_glass_b",false,TextureWrapMode.Clamp));
  worn.SetTexture("_Transmission_Strength",Files.Tex("KR74_glass_s",true));worn.SetTexture("_Transmission_Roughness",Files.Tex("KR74_glass_r",true));
  foreach(var k in new[]{"_Flecks_Tiling","_Grime_Tiling"})worn.SetFloat(k,Sheet/Tile);worn.SetFloat("_Strength_Mult",Strength);worn.SetFloat("_PowerMin",Wide);worn.SetFloat("_PowerMax",Narrow);worn.SetVector("_Cracks_Tiling",new Vector4(4,4));
  g.AddComponent<Pane>().Set(plain,laid,old,worn);}
 /// Every point gets its place by the way along the glass: from the middle to the side, and along the middle from the rear edge to the tip.
 static Mesh Lay(Mesh a){
  var v=a.vertices;var uv=a.uv;var place=new Vector2[v.Length];
  var rows=Enumerable.Range(0,v.Length).GroupBy(i=>Mathf.RoundToInt(uv[i].y*4000)).Select(q=>q.OrderBy(i=>uv[i].x).ToArray()).OrderBy(q=>q.Average(i=>v[i].z)).ToArray();
  float along=0;Vector3 last=default;bool first=true;
  foreach(var r in rows){
   int m=0;for(int i=1;i<r.Length;i++)if(Mathf.Abs(v[r[i]].x)<Mathf.Abs(v[r[m]].x))m=i;var mid=v[r[m]];if(!first)along+=(mid-last).magnitude;last=mid;first=false;
   float s=0;for(int i=m;i<r.Length;i++){if(i>m)s+=(v[r[i]]-v[r[i-1]]).magnitude;place[r[i]]=new Vector2(.5f+s/Sheet,(along+.05f)/Sheet);}
   s=0;for(int i=m-1;i>=0;i--){s+=(v[r[i]]-v[r[i+1]]).magnitude;place[r[i]]=new Vector2(.5f-s/Sheet,(along+.05f)/Sheet);}}
  var b=Object.Instantiate(a);b.name="KR74_glass_int";b.hideFlags=HideFlags.DontUnloadUnusedAsset;b.uv=place;b.RecalculateTangents();return b;}
}
/// Switches between the worn glass and the game's.
public sealed class Pane:MonoBehaviour {
 [SerializeField] Mesh plain,laid;[SerializeField] Material old,worn;
 public void Set(Mesh p,Mesh l,Material o,Material w){plain=p;laid=l;old=o;worn=w;Changed(null,null);}
 void Awake(){Plugin.Worn.SettingChanged+=Changed;if(laid)Changed(null,null);}
 void OnDestroy(){Plugin.Worn.SettingChanged-=Changed;}
 void Changed(object s,System.EventArgs e){bool on=Plugin.Worn.Value;GetComponent<MeshFilter>().sharedMesh=on?laid:plain;GetComponent<Renderer>().sharedMaterial=on?worn:old;}
}
}
