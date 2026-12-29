using System;using System.Collections.Generic;using UnityEngine;
namespace KR74 {
/// The shape of the KR-74's flame for the game's own flame material: a row of flat shock diamonds in a very thin skin, for a nozzle that is wide and low.
/// Every diamond is two bowls whose open sides face away from each other: bright at the rim, fading to nothing in the middle. Where two diamonds meet, their rims cross, and that is the bright spot one sees.
/// How strong a surface is stands in its vertex colour. The material turns little into violet and pink and much into orange.
public static class FlameDiamonds {
 public sealed class Plan{
  public float Lip=1.31f,Deep=.45f,Wide=.59f,High=.3f;             // where the nozzle ends behind the game's nozzle point, how far inside the flame starts, half width and half height there
  public float Cells=6,First=1.25f,Closer=.9f,Cross=.1f;            // diamonds, length of the first, each next one shorter by this, how far two neighbours cross (share of the length)
  public float Taper=.9f,TaperHigh=1.1f,Neck=0;                    // width and height left at the last one, how much a bowl is drawn in towards its middle
  public float Cone=.23f,Last=.012f,Skin=.05f,Tail=2.6f,Gas=1.2f,Core=.034f,Fade=.85f,Uneven=.25f,Back=.7f,Soft=.6f,Fall=1.8f,Side=.6f,Keen=.62f,Bulge=.45f,Fill=.4f,Close=.05f,Hold=.15f,Copies=4,Blur=.16f,Slide=.15f,Band=.6f,Pink=.03f,Even=1,Across=30,Rear=.016f,Tilt=38,Calm=.15f,Beat=1.5f,Reach=.5f;   // strength of the first and the last diamond and of the skin, metres of skin behind the last diamond, how much stronger the skin is at the nozzle, strength of a second, narrower body of gas inside that joins the diamonds, how fast the diamonds lose strength at first (below 1: at once), how unlike each other they are, strength of the half that opens backwards, share of a bowl over which its rim fades in, how fast it fades towards the middle, how much weaker every surface is at its left and right edge (seen from above or below the edges would stand there as thin lines), the same for the diamonds, which one still wants to see from the side, how long a bowl stays wide before it closes (small: long), strength of the inner layers of gas against the outermost, how much the gas narrows at its end, share of its length over which it stays as strong. Copies: every bowl is drawn this many times, each fainter, a little smaller or larger and a little shifted (size, share of the length), so that its edge melts away. Band: how much brighter the gas is where a diamond sits, seen from every side, also from straight above, where the bowls hardly show; Pink: strength of the same bands in the diamonds' colour; Even 1: all layers of gas end together and wide, 0: the narrowest runs on alone as a needle
 }
static readonly float[] Odd={.2f,1,-.5f,.35f,-1,.6f,-.25f,.1f};
 const int Round=40,Steps=14;
 public static void Build(Plan k,List<Vector3> at,List<Vector3> nor,List<float> dense,List<Vector2> place,List<int> tri,List<int> gas=null){var all=tri;
  float end=k.Lip;{float d=k.First;for(int i=0;i<(int)k.Cells;i++){end+=d;d*=k.Closer;}}float from=k.Lip-k.Deep;
  float Share(float s)=>Mathf.Clamp01((s-k.Lip)/(end-k.Lip));
  // a rounded box at the nozzle that turns into an oval
  Vector2 Edge(float s,float a){float x=Share(s),p=Mathf.Lerp(4.2f,2.2f,Mathf.Sqrt(x)),c=Mathf.Cos(a),n=Mathf.Sin(a);
   return new Vector2(Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),2/p)*k.Wide*Mathf.Lerp(1,k.Taper,x),Mathf.Sign(n)*Mathf.Pow(Mathf.Abs(n),2/p)*k.High*Mathf.Lerp(1,k.TaperHigh,x));}
  float Side(float a,float much){float w=Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),.6f);return 1-much*Mathf.SmoothStep(0,1,Mathf.InverseLerp(much>=1?.2f:.45f,1,w));}
  void Sheet(int rows,Func<int,float,Vector3> point,Func<int,float> strength,float much,bool turn=false){
   int b=at.Count;for(int r=0;r<rows;r++)for(int i=0;i<=Round;i++){
    float a=2*Mathf.PI*i/Round;var q=point(r,a);Vector3 u=point(r,a+.02f)-point(r,a-.02f),v=point(Mathf.Min(rows-1,r+1),a)-point(Mathf.Max(0,r-1),a),n=Vector3.Cross(u,v);if(n.sqrMagnitude<1e-14f)n=Vector3.forward;n.Normalize();
    if(n.x*q.x+n.y*q.y<0)n=-n;float s=strength(r)*Side(a,much);at.Add(q);nor.Add(n);dense.Add(s);place.Add(new Vector2(-q.z/8,.5f+q.x*.133f));}
   for(int r=0;r<rows-1;r++)for(int i=0;i<Round;i++){int p=b+r*(Round+1)+i,w=p+Round+1;int x=turn?p+1:w,y=turn?w:p+1;tri.Add(p);tri.Add(x);tri.Add(y);tri.Add(w+1);tri.Add(y);tri.Add(x);}}
  float z=from,len=k.First+k.Deep*.5f;
  for(int c=0;c<(int)k.Cells;c++){
   float x=c/Mathf.Max(1,(int)k.Cells-1f),power=Mathf.Lerp(k.Cone,k.Last,Mathf.Pow(x,k.Fade))*(1+k.Uneven*Odd[c%Odd.Length]),a0=z-len*k.Cross*.5f,a1=z+len*(1+k.Cross*.5f);if(c==0)a0=from;
   foreach(bool back in new[]{false,true}){
    int times=Mathf.Max(1,(int)k.Copies);for(int o=0;o<times;o++){float off=times>1?2f*o/(times-1)-1:0,size=1+k.Blur*(off-1)*.5f+(times>1?.04f:0),part=times>1?1.25f*(1-.45f*off*off)/times/.8f:1;
    float rim=(back?a1:a0)+(back?1:-1)*off*k.Slide*len*.5f,reach=len*.62f*(back?-1:1);if(rim<from)rim=from;
    // t 0: the rim, 1: the closed middle. The bowl runs nearly straight along the flame first and then closes
    Sheet(Steps,(r,a)=>{float t=r/(Steps-1f),s=rim+reach*(1-Mathf.Pow(1-t,1.6f));var e=Edge(rim,a)*size*Mathf.Pow(Mathf.Max(0,1-t),k.Bulge)*(1-k.Neck*t*.5f);return new Vector3(e.x,e.y,-s);},r=>{float t=r/(Steps-1f);return part*power*(back?k.Back:1)*Mathf.SmoothStep(0,1,t/k.Soft)*Mathf.Pow(1-t,k.Fall);},k.Keen,back);}}
   z+=len;len=k.First*Mathf.Pow(k.Closer,c+1)*(1+k.Uneven*.4f*Odd[(c+3)%Odd.Length]);}
  const int long_=14,fine=44;float stop=z+k.Tail;
  // where the diamonds sit along the flame, as soft waves without an edge: 1 in the middle of one, 0 between two
  float Wave(float s){float a=k.Lip,l=k.First;for(int c=0;c<(int)k.Cells;c++){if(s<a+l)return s<a?1:Mathf.Pow(.5f+.5f*Mathf.Cos(2*Mathf.PI*(s-a)/l),1.5f)*(1-.8f*Mathf.InverseLerp(0,k.Cells-1,c+(s-a)/l));a+=l;l=k.First*Mathf.Pow(k.Closer,c+1);}return 0;}
  // the gas around the diamonds: several layers inside each other, so that it is a filled body and no hollow tube. The outer ones end first, so it thins out towards the end
  tri=gas??tri;var shells=new[]{1.12f,.86f,.58f,.3f};for(int n=0;n<shells.Length;n++){float size=shells[n],far=Mathf.Lerp(from,stop,Mathf.Lerp(.72f+.28f*n/(shells.Length-1f),1-.16f*n/(shells.Length-1f),k.Even)),power=n==0?k.Skin:k.Skin*k.Fill;
   Sheet(fine,(r,a)=>{float s=Mathf.Lerp(from,far,r/(fine-1f)),t=Share(s);var e=Edge(s,a)*size*(1-k.Close*Mathf.Pow(Mathf.InverseLerp(k.Lip,stop,s),2));return new Vector3(e.x,e.y,-s);},r=>{float t=r/(fine-1f);float s=Mathf.Lerp(from,far,t);return power*(n==0?1:1+k.Band*(2*Wave(s)-.7f))*Mathf.Lerp(k.Gas,1,Mathf.Clamp01(t*2.2f))*Mathf.SmoothStep(.35f,1,t*9)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(k.Hold,1,t)));},n==0?k.Side:1);}
  // The material lets a surface vanish when one looks along it, and everything above runs along the flame: from behind it was gone. So soft layers lie across it, seen from behind and edge on from the side.
  // Their normals lean to four sides in turn, because the material is also weak where one looks straight at a surface
  // Reach: they end after this share of the flame. Those near the end came so close to a camera behind the jet that they spread out below the nozzles like headlight beams
  for(int n=0;n<(int)k.Across;n++){float s=Mathf.Lerp(k.Lip*.9f,stop,Mathf.Pow((n+.5f)/k.Across,1.25f)),t=Mathf.InverseLerp(from,stop,s),power=k.Rear*(k.Calm+k.Beat*Wave(s))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f*k.Reach,k.Reach,t)));if(power<=1e-5f)continue;int b=at.Count;const int rings=7;
   float lean=k.Tilt*Mathf.Deg2Rad,way=n*Mathf.PI/2+Mathf.PI/4;var nn=new Vector3(Mathf.Cos(way)*Mathf.Sin(lean),Mathf.Sin(way)*Mathf.Sin(lean),-Mathf.Cos(lean));
   for(int r=0;r<rings;r++)for(int i=0;i<=Round;i++){float x=r/(rings-1f);var e=Edge(s,2*Mathf.PI*i/Round)*1.1f*x;at.Add(new Vector3(e.x,e.y,-s));nor.Add(nn);dense.Add(power*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,x))));place.Add(new Vector2(s/8+e.y*.2f,.5f+e.x*.133f));}
   for(int r=0;r<rings-1;r++)for(int i=0;i<Round;i++){int p=b+r*(Round+1)+i,w=p+Round+1;tri.Add(p);tri.Add(w+1);tri.Add(w);tri.Add(p);tri.Add(p+1);tri.Add(w+1);}}
  tri=all;
  if(k.Pink>0)for(int n=0;n<3;n++){float size=.95f-.2f*n;Sheet(fine,(r,a)=>{float s=Mathf.Lerp(from,z,r/(fine-1f));var e=Edge(s,a)*size*(.8f+.2f*Wave(s));return new Vector3(e.x,e.y,-s);},r=>{float t=r/(fine-1f);return k.Pink*Wave(Mathf.Lerp(from,z,t))*Mathf.SmoothStep(.35f,1,t*9)*(1-t);},1);}
  if(k.Core>0)for(int n=0;n<2;n++){float size=n==0?.78f:.5f;Sheet(long_,(r,a)=>{float s=Mathf.Lerp(from,z,r/(long_-1f));var e=Edge(s,a)*size;return new Vector3(e.x,e.y,-s);},r=>{float t=r/(long_-1f);return k.Core*Mathf.SmoothStep(.35f,1,t*9)*Mathf.Pow(1-t,1.3f);},k.Side);}
}
 /// Two parts, because the material has one temperature: the gas (blue) and the diamonds (pale pink). The material multiplies the vertex colour with the first coordinate and looks up its flicker at the second one
 public static Mesh Make(Plan k){
  var at=new List<Vector3>();var nor=new List<Vector3>();var d=new List<float>();var place=new List<Vector2>();var tri=new List<int>();var gas=new List<int>();Build(k,at,nor,d,place,tri,gas);var one=new List<Vector2>();var col=new List<Color>();foreach(var v in d){one.Add(new Vector2(1,.5f));col.Add(new Color(v,v,v,1));}
  var m=new Mesh{name="KR74_flame_diamonds",hideFlags=HideFlags.DontUnloadUnusedAsset};m.SetVertices(at);m.SetNormals(nor);m.SetColors(col);m.SetUVs(0,one);m.SetUVs(1,place);m.subMeshCount=2;m.SetTriangles(gas,0);m.SetTriangles(tri,1);m.RecalculateTangents();m.RecalculateBounds();return m;}
}
}
