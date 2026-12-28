using System;using System.Collections.Generic;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.UI;using UnityEngine.Video;
namespace KR74 {
 /// Her own start-up movie on the cockpit screen, white lines on grey like the game's: built up from tail to nose, turned to the front, then to the side. Nothing is played back, it is drawn live from a small line model (Source/Boot, movie.py shows the same pictures outside the game).
 /// The game's movie keeps running behind it and nothing in the game's start-up changes. Switched off, or if anything goes wrong here, that one is on the screen.
 public sealed class BootMovie:MonoBehaviour {
  const int W=1024,H=512;const float Half=1.7f,Bias=.08f;
  static Vector3[] points;static short[] tris,lines;static byte[] grey;
  RawImage image;VideoPlayer theirs;Texture stock;RenderTexture target;Mesh mesh;Material mat;CommandBuffer cb;float time;bool raw;
  readonly List<Vector3> v=new List<Vector3>();readonly List<Color> c=new List<Color>();readonly List<int> t=new List<int>();
  /// picture number, 1 to 240, for looking at one picture in a test
  public static float Still=-1;
  static void Load(){
   if(points!=null)return;short[] S(string s){var b=Convert.FromBase64String(s);var a=new short[b.Length/2];Buffer.BlockCopy(b,0,a,0,b.Length);return a;}
   var p=S(BootShape.Points);tris=S(BootShape.Triangles);lines=S(BootShape.Lines);grey=Convert.FromBase64String(BootShape.Grey);var q=new Vector3[p.Length/3];for(int i=0;i<q.Length;i++)q[i]=new Vector3(p[3*i],p[3*i+1],p[3*i+2])*.005f;points=q;}
  /// puts it on our copy of the cockpit screen, beside the player of the game's movie
  public static void On(GameObject screen){
   try{var h=screen.GetComponentInChildren<BootHandler>(true);Graft.Get<VideoPlayer>(h,"bootVideoPlayer").gameObject.AddComponent<BootMovie>();}
   catch(Exception e){Plugin.Log.LogWarning("no start-up movie of her own: "+e.Message);}}
  void OnEnable(){
   if(!Plugin.OwnMovie.Value)return;
   try{
    Load();time=0;if(!image){var h=GetComponentInParent<BootHandler>(true);image=Graft.Get<RawImage>(h,"bootVideoImage");stock=image.texture;theirs=GetComponent<VideoPlayer>();}
    if(!target){
     // same colour format as the picture it stands in for, so the greys come out the same
     raw=stock is RenderTexture s&&!s.sRGB;target=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32,raw?RenderTextureReadWrite.Linear:RenderTextureReadWrite.sRGB){antiAliasing=8,name="KR74_boot"};target.Create();
     mat=new Material(Shader.Find("Hidden/Internal-Colored")){hideFlags=HideFlags.HideAndDontSave};mat.SetInt("_SrcBlend",(int)BlendMode.One);mat.SetInt("_DstBlend",(int)BlendMode.Zero);mat.SetInt("_Cull",(int)CullMode.Off);mat.SetInt("_ZWrite",1);mat.SetInt("_ZTest",(int)CompareFunction.LessEqual);
     mesh=new Mesh{name="KR74_boot",indexFormat=IndexFormat.UInt32};mesh.MarkDynamic();cb=new CommandBuffer{name="KR74 start-up movie"};}
    Draw(1);image.texture=target;}
   catch(Exception e){Fail(e);}}
  void Fail(Exception e){Plugin.Log.LogWarning("start-up movie: "+e.Message);if(image)image.texture=stock;enabled=false;}
  void OnDisable(){if(image&&stock)image.texture=stock;}
  void OnDestroy(){if(target){target.Release();Destroy(target);}if(mesh)Destroy(mesh);if(mat)Destroy(mat);cb?.Release();}
  void LateUpdate(){if(!target||image.texture!=target)return;float pace=theirs.playbackSpeed;time+=Time.deltaTime*(pace>.2f&&pace<4?pace:1);try{          // the game stretches its movie to the length of the start-up
   Draw(Still>0?Still:Mathf.Min(240,1+time*60));}catch(Exception e){Fail(e);}}

  static float Sweep(float x){x=Mathf.Clamp01(x);return .6f*x+.4f*x*x*(3-2*x);}          // nearly even, only a soft start and end
  static float Ease(float x){x=Mathf.Clamp01(x);return x*x*x*(x*(6*x-15)+10);}
  // rows: right, up and towards the eye, for a jet with x to her left
  static readonly Quaternion Above=Turn(new Vector3(0,0,-1),new Vector3(-1,0,0)),Front=Quaternion.identity,Side=Turn(new Vector3(0,0,-1),new Vector3(0,1,0));
  static Quaternion Turn(Vector3 right,Vector3 up){
   // the turn that takes the direction right to x and up to y
   var m=Matrix4x4.identity;m.SetRow(0,right);m.SetRow(1,up);m.SetRow(2,Vector3.Cross(right,up));return m.rotation;}
  void Draw(float f){
   const float lo=-9.35f,hi=13.3f;float wire=f<91?lo+(hi-lo)*Sweep(.03f+.97f*(f-1)/90):99,fill=f<106?lo+(hi-lo)*Sweep((f-14)/92):99;
   var r=f<205?Quaternion.Slerp(Above,Front,Ease((f-120)/62)):Quaternion.Slerp(Front,Side,Ease((f-205)/30));float scale=24.6f*(1+.4f*Ease((f-140)/45));
   var mid=r*new Vector3(0,.35f,2);mid.x+=24/scale*(1-Ease((f-120)/62));mid.z=0;Vector3 To(Vector3 p){var q=r*p-mid;return new Vector3(q.x*scale,q.y*scale,q.z);}
   v.Clear();c.Clear();t.Clear();float G(float g){g*=89/255f;return raw?g:Mathf.GammaToLinearSpace(g);}
   void Line(Vector3 a,Vector3 b){
    a=To(a);b=To(b);a.z+=Bias;b.z+=Bias;var d=(Vector2)(b-a);d=d.sqrMagnitude>1e-6f?d.normalized*Half:new Vector2(Half,0);var n=new Vector2(-d.y,d.x);int k=v.Count;
    void P(Vector3 p,Vector2 o){v.Add(new Vector3(p.x+o.x,p.y+o.y,p.z));c.Add(Color.white);}
    P(a,-d-n);P(a,-d+n);P(b,d+n);P(b,d-n);t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+3);}
   Vector3 At(Vector3 a,Vector3 b,float z)=>a+(b-a)*((z-a.z)/(b.z-a.z));
   for(int i=0;i<grey.Length;i++){
    // what is left of a face behind the plane that runs along her, and the cut itself as a line
    int k=v.Count,n=0;var cut=Vector3.zero;bool one=false;float g=G(grey[i]*.01f);var col=new Color(g,g,g,1);
    for(int j=0;j<3;j++){
     var a=points[tris[3*i+j]];var b=points[tris[3*i+(j+1)%3]];if(a.z<=fill){v.Add(To(a));c.Add(col);n++;}
     if(a.z<=fill!=b.z<=fill){var p=At(a,b,fill);v.Add(To(p));c.Add(col);n++;if(one)pending.Add((cut,p));else{cut=p;one=true;}}}
    for(int j=1;j<n-1;j++){t.Add(k);t.Add(k+j);t.Add(k+j+1);}}
   foreach(var (a,b) in pending)Line(a,b);pending.Clear();
   for(int i=0;i<lines.Length;i+=2){
    var a=points[lines[i]];var b=points[lines[i+1]];if(a.z>b.z){var x=a;a=b;b=x;}
    // faces follow the lines, so all lines up to the leading plane are drawn
    if(a.z<wire)Line(a,b.z<=wire?b:At(a,b,wire));}
   mesh.Clear();mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0,false);mesh.bounds=new Bounds(Vector3.zero,Vector3.one*5000);
   cb.Clear();cb.SetRenderTarget(target);cb.ClearRenderTarget(true,true,Color.black);cb.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.Ortho(-W/2,W/2,-H/2,H/2,-50,50));cb.DrawMesh(mesh,Matrix4x4.identity,mat,0,0);Graphics.ExecuteCommandBuffer(cb);}
  readonly List<(Vector3,Vector3)> pending=new List<(Vector3,Vector3)>();
 }
}
