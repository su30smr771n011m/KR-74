using System.Collections.Generic;using UnityEngine;
namespace KR74 {
/// A thin strip of plain black tape on the inside of the canopy glass, exactly in the middle, from its rear edge over the front pilot's head to a little ahead of it, still above the view ahead. Its front end is round. Whoever looks up and back sees by it which way the nose points.
/// It is cut from the glass itself, so it follows its curve, and it opens and flies off with the canopy.
public sealed class CanopyLine:MonoBehaviour {
 public static float End=.69f,Wide=.0045f,Gap=.004f;        // where it ends (0 rear edge, 1 front edge of the glass), width and distance from the glass, metres
 public static Renderer Make(GameObject glass,Shader lit){
  var g=new GameObject("canopy_line"){layer=14};g.transform.SetParent(glass.transform.parent,false);g.transform.localPosition=glass.transform.localPosition;g.transform.localRotation=glass.transform.localRotation;
  g.AddComponent<MeshFilter>().sharedMesh=Strip(glass.GetComponent<MeshFilter>().sharedMesh);var r=g.AddComponent<MeshRenderer>();
  var m=new Material(lit){name="KR74_canopy_line",hideFlags=HideFlags.DontUnloadUnusedAsset};m.SetColor("_BaseColor",new Color(.018f,.018f,.019f));m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.22f);
  r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.enabled=Plugin.Line.Value;g.AddComponent<CanopyLine>();return r;}
 void Awake(){Plugin.Line.SettingChanged+=Changed;Changed(null,null);}
 void OnDestroy(){Plugin.Line.SettingChanged-=Changed;}
 void Changed(object s,System.EventArgs e){GetComponent<Renderer>().enabled=Plugin.Line.Value;}
 /// where the middle plane cuts the glass: height over place along the jet
 static Mesh Strip(Mesh glass){
  var v=glass.vertices;var t=glass.triangles;var cut=new List<Vector2>();
  for(int i=0;i<t.Length;i+=3)for(int k=0;k<3;k++){var a=v[t[i+k]];var b=v[t[i+(k+1)%3]];if(Mathf.Abs(a.x)<1e-5f)cut.Add(new Vector2(a.z,a.y));else if(a.x*b.x<0){var p=Vector3.Lerp(a,b,a.x/(a.x-b.x));cut.Add(new Vector2(p.z,p.y));}}
  cut.Sort((a,b)=>a.x.CompareTo(b.x));var row=new List<Vector2>();
  foreach(var p in cut){int n=row.Count-1;if(n>=0&&p.x-row[n].x<.004f){if(p.y<row[n].y)row[n]=new Vector2(row[n].x,p.y);}else row.Add(p);}      // the inner side counts
  float back=row[0].x,front=back+(row[row.Count-1].x-back)*End;const int parts=40;var at=new List<Vector3>();var no=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
  // round over the few points of the glass, or the line would show its corners
  float High(float z){int i=1;while(i<row.Count-1&&row[i].x<z)i++;Vector2 a=row[i-1],b=row[i],o=i>1?row[i-2]:a*2-b,c=i<row.Count-1?row[i+1]:b*2-a;float h=b.x-a.x,s=(z-a.x)/h,ma=(b.y-o.y)/(b.x-o.x)*h,mb=(c.y-a.y)/(c.x-a.x)*h,s2=s*s,s3=s2*s;return (2*s3-3*s2+1)*a.y+(s3-2*s2+s)*ma+(3*s2-2*s3)*b.y+(s3-s2)*mb;}
  float Low(float z){int i=1;while(i<row.Count-1&&row[i].x<z)i++;return Mathf.Lerp(row[i-1].y,row[i].y,(z-row[i-1].x)/(row[i].x-row[i-1].x));}
  const int tip=8;float half=Wide/2;                          // the last half width is a half circle
  for(int side=0;side<2;side++)for(int i=0;i<=parts+tip;i++){
   float turn=i<=parts?0:(i-parts)*Mathf.PI/2/tip,z=i<=parts?Mathf.Lerp(back,front-half,i/(float)parts):front-half+half*Mathf.Sin(turn),wide=Wide*Mathf.Cos(turn),e=.01f,y=Mathf.Min(High(z),Low(z));var up=new Vector3(0,2*e,-(High(z+e)-High(z-e))).normalized;var p=new Vector3(0,y,z)-up*Gap;
   for(int k=0;k<2;k++){at.Add(p+Vector3.right*(k-.5f)*wide);no.Add(side==0?-up:up);uv.Add(new Vector2(k,.5f));}
   if(i==parts+tip)continue;int f=at.Count-2;tri.AddRange(side==0?new[]{f,f+1,f+2,f+1,f+3,f+2}:new[]{f,f+2,f+1,f+1,f+2,f+3});}
  var m=new Mesh{name="KR74_canopy_line",hideFlags=HideFlags.DontUnloadUnusedAsset};m.SetVertices(at);m.SetNormals(no);m.SetUVs(0,uv);m.SetTriangles(tri,0);m.RecalculateBounds();return m;}
}
}
