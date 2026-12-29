using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading;using Unity.Collections.LowLevel.Unsafe;using UnityEngine;using UnityEngine.Experimental.Rendering;using UnityEngine.Rendering;using UnityEngine.UI;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// The release brings nothing of the game. What the KR-74 shares with the KR-67 is made at the first start from the game that is installed on this PC, and kept in BepInEx/cache. Never in the mod's own folder: whoever passes that folder on must not pass on anything of the game.
 /// A folder that already holds the finished files (KR74.mesh, KR74_*.tex) needs none of this, then this class only hands them out.
 static unsafe class Kitchen {
  const string Round="1";                                      // goes up when the same recipe would give another result
  static string At(string n)=>Path.Combine(Files.Folder,n);static string Made(string n)=>Path.Combine(BepInEx.Paths.CachePath,Plugin.Id,n);
  static GameObject donor;static string stamp;static bool disk=true;static readonly Dictionary<string,(long size,ulong sum)> kept=new Dictionary<string,(long,ulong)>();
  sealed class Dish{public Texture2D To;public bool Linear;}
  // todo: sheets that have to be made. wait: those that something on the screen already uses. Both are locked by todo, the thread that works reads them too
  static readonly Dictionary<string,Dish> wait=new Dictionary<string,Dish>();static readonly List<string> todo=new List<string>();static readonly Queue<(string name,Paint.Block data)> ready=new Queue<(string,Paint.Block)>();
  static readonly string[] Shared={"KR74_b","KR74_ao","KR74_m","KR74_n","KR74_dmg_b","KR74_dmg_n"};
  static Paint paint;static Dictionary<string,Paint.Game> game;static List<(string name,Texture from,bool color)> pics;static int phase,pause,tries,limit=-1,all;static volatile bool working;static bool broken;static volatile string failed;static System.Diagnostics.Stopwatch clock;static Word word;
  // the livery kit: a folder with everything for painting a skin. ask: the setting that wants it, kit: it is being written now
  static BepInEx.Configuration.ConfigEntry<bool> ask;static volatile bool kit;static volatile string wrote,kitError;static byte[] body;
  public static void Ask(BepInEx.Configuration.ConfigEntry<bool> e)=>ask=e;
  /// only in the main menu, and only when nothing else is left to do
  static void Kit(){
   if(!donor||GameManager.gameState!=GameState.Menu)return;ask.Value=false;wrote=kitError=null;
   if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||!File.Exists(At("KR74.paint")))return;
   try{body=Meshes();kit=true;}catch(Exception e){Plugin.Log.LogError("The livery kit could not be written. "+e);Word.Tell("KR-74: the livery kit could not be written, see BepInEx/LogOutput.log");}}
  static void WriteKit(){
   string part=null;
   try{var root=BepInEx.Paths.BepInExRootPath;string name="KR-74 livery kit";for(int i=2;Directory.Exists(Path.Combine(root,name));i++)name="KR-74 livery kit "+i;                       // never over a folder somebody may have painted in
    var to=Path.Combine(root,name);part=to+".part";if(Directory.Exists(part))Directory.Delete(part,true);
    Livery.Write(paint,body,n=>{var b=Sheet(n);if(b!=null)return b;using(var q=paint.Make(n)){b=new byte[q.Size];System.Runtime.InteropServices.Marshal.Copy((IntPtr)q.P,b,0,b.Length);return b;}},part);Directory.Move(part,to);wrote=name;}
   catch(OperationCanceledException){Drop(part);}catch(Exception e){kitError=e.ToString();Drop(part);}}
  static void Drop(string part){try{if(part!=null&&Directory.Exists(part))Directory.Delete(part,true);}catch(Exception){}}
  /// sheets still have to be made
  public static bool Busy=>!broken&&(phase>0||todo.Count>0);
  // ------------------------------------------------ what is kept
  static ulong Sum(byte* p,long n){ulong s=0;var q=(ulong*)p;long m=n/8;for(long i=0;i<m;i++)s=unchecked(s+q[i]*((ulong)i*2654435762UL+1UL));for(long i=8*m;i<n;i++)s=unchecked(s*31+p[i]);return s;}
  static ulong Sum(byte[] b){fixed(byte* p=b)return Sum(p,b.LongLength);}
  /// before the first file is asked for. kr67: the game's own jet
  public static void Open(GameObject kr67){
   donor=kr67;if(stamp!=null||File.Exists(At("KR74.mesh")))return;var r=File.ReadAllBytes(At("KR74.recipe"));stamp=$"{Round} {Plugin.Version} {r.Length}-{Sum(r):x} {Paint.Name(At("KR74.paint"))} {Application.version}";
   try{
    Directory.CreateDirectory(Made(""));foreach(var f in Directory.GetFiles(Made(""),"*.part"))File.Delete(f);var l=File.Exists(Made("stamp.txt"))?File.ReadAllLines(Made("stamp.txt")):new string[0];
    if(l.Length>0&&l[0]==stamp){foreach(var x in l.Skip(1)){var q=x.Split(' ');if(q.Length==3)kept[q[0]]=(long.Parse(q[1]),ulong.Parse(q[2]));}}
    else{
     foreach(var f in Directory.GetFiles(Made(""),"KR74*"))File.Delete(f);File.WriteAllText(Made("stamp.txt"),stamp+"\n");}
    // everything at once at the first start, so that no skin has to be waited for later
    if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)foreach(var n in Shared.Concat(Show.Skins.Select(s=>"KR74_"+s)))if(!kept.ContainsKey(n+".tex"))todo.Add(n);}
   catch(Exception e){disk=false;Plugin.Log.LogWarning("The folder "+Made("")+" cannot be written. The KR-74 has to be made again at every start. "+e.Message);}}
  /// a file made earlier, null if there is none or if it is damaged
  static byte[] Kept(string n){(long size,ulong sum) k;lock(kept)if(!kept.TryGetValue(n,out k))return null;try{var f=new FileInfo(Made(n));if(f.Exists&&f.Length==k.size){var b=File.ReadAllBytes(f.FullName);if(Sum(b)==k.sum)return b;}Plugin.Log.LogWarning(n+" in the cache is damaged and gets made again");}catch(Exception e){Plugin.Log.LogWarning(n+" cannot be read. "+e.Message);}lock(kept)kept.Remove(n);return null;}
  static void Keep(string n,byte* p,long size){if(!disk)return;try{var t=Made(n+".part");using(var f=File.Create(t)){var b=new byte[1<<20];for(long k=0;k<size;k+=b.Length){int m=(int)Math.Min(b.Length,size-k);System.Runtime.InteropServices.Marshal.Copy((IntPtr)(p+k),b,0,m);f.Write(b,0,m);}}if(File.Exists(Made(n)))File.Delete(Made(n));File.Move(t,Made(n));var sum=Sum(p,size);File.AppendAllText(Made("stamp.txt"),$"{n} {size} {sum}\n");lock(kept)kept[n]=(size,sum);}catch(Exception e){disk=false;Plugin.Log.LogWarning(n+" could not be kept, it gets made again at the next start. "+e.Message);}}
  // ------------------------------------------------ meshes
  public static byte[] Meshes(){
   if(File.Exists(At("KR74.mesh")))return File.ReadAllBytes(At("KR74.mesh"));var b=Kept("KR74.mesh");if(b!=null)return b;
   if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Without a graphics card the game cannot read its own models. Start the game once with this mod on a PC with a screen, then copy the folder BepInEx/cache/"+Plugin.Id+" from there to the same place on this server");
   var w=System.Diagnostics.Stopwatch.StartNew();var have=donor.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).Where(m=>m).Distinct().ToLookup(m=>m.name);ILookup<string,Mesh> all=null;
   IEnumerable<Recipe.Body> Named(string n){foreach(var m in have[n])yield return Read(m);all=all??Resources.FindObjectsOfTypeAll<Mesh>().ToLookup(m=>m.name);foreach(var m in all[n])yield return Read(m);}      // the second search is for a KR-67 that another mod has given new parts
   b=Recipe.Cook(File.ReadAllBytes(At("KR74.recipe")),Named);fixed(byte* p=b)Keep("KR74.mesh",p,b.Length);Plugin.Log.LogInfo($"KR-74: model made from the KR-67 of this game in {w.ElapsedMilliseconds} ms");return b;}
  /// The game keeps no readable copy of its models, so they come back from the graphics card, bit for bit.
  static Recipe.Body Read(Mesh m){
   int nv=m.vertexCount;var raw=new Dictionary<int,byte[]>();var o=new Recipe.Body{Name=m.name,Points=nv};
   int[] Of(VertexAttribute k,int c){if(m.GetVertexAttributeFormat(k)!=VertexAttributeFormat.Float32||m.GetVertexAttributeDimension(k)!=c)return new int[c*nv];int s=m.GetVertexAttributeStream(k),at=m.GetVertexAttributeOffset(k),step=m.GetVertexBufferStride(s);if(!raw.TryGetValue(s,out var b))using(var g=m.GetVertexBuffer(s)){b=raw[s]=new byte[g.count*g.stride];g.GetData(b);}var r=new int[c*nv];for(int i=0;i<nv;i++)for(int j=0;j<c;j++)r[i*c+j]=BitConverter.ToInt32(b,i*step+at+4*j);return r;}
   o.V=Of(VertexAttribute.Position,3);o.N=Of(VertexAttribute.Normal,3);o.UV=Of(VertexAttribute.TexCoord0,2);byte[] x;using(var g=m.GetIndexBuffer()){x=new byte[g.count*g.stride];g.GetData(x);}
   bool wide=m.indexFormat==IndexFormat.UInt32;var t=new List<int>();for(int s=0;s<m.subMeshCount;s++){var q=m.GetSubMesh(s);if(q.topology!=MeshTopology.Triangles)continue;for(int i=0;i<q.indexCount;i++)t.Add(q.baseVertex+(wide?BitConverter.ToInt32(x,4*(q.indexStart+i)):BitConverter.ToUInt16(x,2*(q.indexStart+i))));}o.T=t.ToArray();return o;}
  // ------------------------------------------------ sheets
  /// the bytes of a finished sheet, null if it has to be made
  public static byte[] Sheet(string n)=>File.Exists(At(n+".tex"))?File.ReadAllBytes(At(n+".tex")):Kept(n+".tex");
  /// a small plain picture that turns into the real sheet as soon as that is made
  public static Texture2D Later(string n,bool linear){
   if(stamp==null)throw new FileNotFoundException(n+".tex is missing");var t=new Texture2D(4,4,TextureFormat.RGBA32,false,linear);
   var c=n.EndsWith("_dmg_n")?new Color32(255,128,128,128):n.EndsWith("_n")?new Color32(128,128,255,255):n.EndsWith("_m")?new Color32(0,0,0,90):n.EndsWith("_ao")?new Color32(255,255,255,255):n.EndsWith("_dmg_b")?new Color32(70,70,70,128):new Color32(100,103,107,255);
   t.SetPixels32(Enumerable.Repeat(c,16).ToArray());t.Apply(false,false);lock(todo){wait[n]=new Dish{To=t,Linear=linear};if(!todo.Contains(n))todo.Add(n);}return t;}
  static Paint.Game Read(Texture t,bool color){
   int w=t.width,h=t.height;var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,color?RenderTextureReadWrite.sRGB:RenderTextureReadWrite.Linear);var o=RenderTexture.active;var x=new Texture2D(w,h,TextureFormat.RGBA32,false,!color);
   try{Graphics.Blit(t,rt);RenderTexture.active=rt;x.ReadPixels(new Rect(0,0,w,h),0,0,false);
    var g=new Paint.Game{W=w,H=h,Data=new Paint.Block(4L*w*h)};var p=(byte*)x.GetRawTextureData<byte>().GetUnsafeReadOnlyPtr();for(int y=0;y<h;y++)Buffer.MemoryCopy(p+4L*w*(h-1-y),g.Data.P+4L*w*y,4L*w,4L*w);return g;}
   finally{RenderTexture.active=o;RenderTexture.ReleaseTemporary(rt);Obj.Destroy(x);}}
  /// the game's own pictures that are needed: the five sheets of the KR-67 and one emblem of each side
  static List<(string,Texture,bool)> Pictures(){
   var L=new List<(string,Texture,bool)>();var m=donor.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(x=>x&&x.name.StartsWith("Multirole1_skin")).OrderBy(x=>x.name.Length).First();
   foreach(var (k,p,c) in new[]{("b","_Basecolor",true),("m","_Metallic",false),("n","_Normal",false),("db","_BasecolorDmg",true),("dn","_NormalDmg",false)})L.Add((k,m.GetTexture(p),c));
   foreach(var f in donor.GetComponent<Aircraft>().GetAircraftParameters().liveries.Select(l=>l.faction).Where(f=>f).Distinct())if(f.factionName.StartsWith("Bos"))L.Add(("BDF_roundel_gray",f.factionGrayscaleLogo.texture,true));else L.Add(("PALA_roundel",f.factionColorLogo.texture,true));
   return L;}
  /// The next sheet: first what is on the screen, then the shared sheets, then the skins. Nothing is made ahead when it cannot be kept.
  static string Next(){lock(todo){if(!disk)todo.RemoveAll(n=>!wait.ContainsKey(n));if(todo.Count==0||paint.Stop){working=false;return null;}return todo.OrderBy(n=>(wait.ContainsKey(n)?0:20)+(Array.IndexOf(Shared,n) is int k&&k>=0?k:10)).First();}}
  static void Work(){
   try{if(kit)WriteKit();
    for(string n;(n=Next())!=null;){
     var b=paint.Make(n);Keep(n+".tex",b.P,b.Size);lock(todo){todo.Remove(n);if(wait.ContainsKey(n))lock(ready)ready.Enqueue((n,b));else b.Dispose();}
     for(;;){lock(ready)if(ready.Count<2)break;if(paint.Stop)break;Thread.Sleep(5);}}}      // not further ahead of the screen than two sheets
   catch(OperationCanceledException){working=false;}catch(Exception e){failed=e.ToString();working=false;}}
  /// Once per frame while there is something to do. The work itself is done by other threads, this only hands pictures over.
  public static void Step(){
   if(broken)return;if(phase==0&&todo.Count==0){if(ask==null||!ask.Value)return;Kit();if(!kit)return;}
   try{
    if(failed!=null)throw new Exception(failed);
    switch(phase){
     case 0:if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){todo.Clear();return;}          // a server without a picture needs no paint
      clock=System.Diagnostics.Stopwatch.StartNew();all=todo.Count;tries=0;if(word)Obj.Destroy(word.gameObject);word=Word.Make();if(kit)word.Say="KR-74: writing the livery kit";pics=Pictures();game=new Dictionary<string,Paint.Game>();Full();phase=1;break;
     case 1:if(--pause>0)break;
      if(pics.Count>game.Count){var (n,t,c)=pics[game.Count];game[n]=Read(t,c);break;}
      if(paint==null)paint=new Paint(At("KR74.paint"),game,Math.Max(1,Math.Min(6,Environment.ProcessorCount/2)));
      var fit=new[]{"b","m","n","db","dn"}.Select(k=>(k,v:paint.Fits(k))).ToArray();
      if(fit.Any(f=>f.v>0&&f.v<.9f)&&tries++<20){foreach(var g in game.Values)g.Data.Dispose();game.Clear();Full();pause=30;break;}              // the game still shows them in a smaller size
      Back();if(fit.Any(f=>f.v<.9f)){disk=false;Plugin.Log.LogWarning("The sheets of the KR-67 look different from the ones this version was made for, the KR-74 may look a little off: "+string.Join(", ",fit.Select(f=>$"{f.k} {f.v:F2}")));}
      Plugin.Log.LogInfo($"KR-74: sheets of the KR-67 read after {clock.ElapsedMilliseconds} ms ({string.Join(" ",fit.Select(f=>$"{f.k} {f.v:F3}"))}), {(kit?"writing the livery kit":$"making {all} sheets")}");
      paint.Clean();phase=2;Begin();break;
     case 2:(string name,Paint.Block data) d=default;lock(ready)if(ready.Count>0)d=ready.Dequeue();
      if(d.data==null){if(working)break;lock(ready)if(ready.Count>0)break;if(todo.Count>0)Begin();else Done();break;}
      Dish to;lock(todo){wait.TryGetValue(d.name,out to);wait.Remove(d.name);}var u=(ushort*)(d.data.P+4);
      if(to!=null&&to.To){to.To.Reinitialize(u[0],u[1],GraphicsFormatUtility.GetGraphicsFormat((TextureFormat)u[3],!to.Linear),true);to.To.LoadRawTextureData((IntPtr)(d.data.P+12),(int)(d.data.Size-12));to.To.Apply(false,true);}
      d.data.Dispose();break;}}
   catch(Exception e){broken=true;lock(todo)todo.Clear();phase=0;failed=null;Back();if(paint!=null)paint.Stop=true;Plugin.Log.LogError("The paint of the KR-74 could not be made, it stays plain grey. "+e);Word.Tell("KR-74: the paint could not be made, see BepInEx/LogOutput.log");}}
  static void Begin(){working=true;new Thread(Work){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal,Name="KR-74 kitchen"}.Start();}
  static void Done(){phase=0;bool k=kit;kit=false;body=null;if(!k)Plugin.Log.LogInfo($"KR-74: all {all} sheets made in {clock.Elapsed.TotalSeconds:F1} s{(disk?", kept in BepInEx/cache for the next start":"")}");foreach(var g in game.Values)g.Data.Dispose();game=null;pics=null;paint.Dispose();paint=null;if(word)Obj.Destroy(word.gameObject);word=null;
   if(!k)return;if(kitError!=null){Plugin.Log.LogError("The livery kit could not be written. "+kitError);Word.Tell("KR-74: the livery kit could not be written, see BepInEx/LogOutput.log");}
   else if(wrote!=null){Plugin.Log.LogInfo($"KR-74: livery kit written to BepInEx/{wrote} in {clock.Elapsed.TotalSeconds:F1} s");Word.Tell($"KR-74: your livery kit is ready in BepInEx/{wrote}. Start with README.txt");}}
  /// With lower texture settings the game has its pictures only in half or a quarter of their size. For a moment they are needed whole.
  static void Full(){int now=QualitySettings.globalTextureMipmapLimit;if(now>0){limit=now;QualitySettings.globalTextureMipmapLimit=0;pause=10;}}
  static void Back(){if(limit>0&&QualitySettings.globalTextureMipmapLimit==0)QualitySettings.globalTextureMipmapLimit=limit;limit=-1;}
  public static void Quit(){if(paint!=null)paint.Stop=true;}
  /// there is no KR-74 after all, so it needs no paint
  public static void Leave(){lock(todo){todo.Clear();wait.Clear();}if(phase==0)broken=true;}
  /// One line at the lower edge of the screen, only at the first start. It looks like the menus of the game.
  public sealed class Word:MonoBehaviour{
   string say,now;internal string Say{set{say=value;}}float until=-1,next;TMPro.TextMeshProUGUI text;RectTransform box,bar;bool dressed,corner;
   static RectTransform Part(string n,Transform on,Color c){var g=new GameObject(n){layer=5};g.transform.SetParent(on,false);var i=g.AddComponent<Image>();i.color=c;i.raycastTarget=false;return i.rectTransform;}
   internal static Word Make(){
    var g=new GameObject("KR74_word"){layer=5};DontDestroyOnLoad(g);var c=g.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=30000;
    var s=g.AddComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);s.matchWidthOrHeight=1;var w=g.AddComponent<Word>();
    w.box=Part("box",g.transform,new Color(0,0,0,.7f));
    w.bar=Part("bar",w.box,new Color(1,1,1,.85f));w.bar.anchorMin=w.bar.anchorMax=w.bar.pivot=Vector2.zero;w.bar.anchoredPosition=Vector2.zero;
    var t=new GameObject("text"){layer=5};t.transform.SetParent(w.box,false);w.text=t.AddComponent<TMPro.TextMeshProUGUI>();w.text.fontSize=20;w.text.color=new Color(1,1,1,.92f);w.text.alignment=TMPro.TextAlignmentOptions.Center;w.text.raycastTarget=false;w.text.textWrappingMode=TMPro.TextWrappingModes.Normal;
    var r=w.text.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;return w;}
   /// a message that goes away by itself
   public static void Tell(string s){if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;var w=word?word:word=Make();w.say=s;w.until=Time.realtimeSinceStartup+60;}
   /// the typeface that most of the menu uses. The menu may come a little later than this line
   void Dress(){var f=FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t=>t!=text&&t.font&&!t.font.name.Contains("Symbols")).GroupBy(t=>t.font).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();if(!f)return;text.font=f;dressed=true;now=null;}
   void Update(){
    if(until>0&&Time.realtimeSinceStartup>until){Destroy(gameObject);return;}
    if(!dressed&&Time.realtimeSinceStartup>next){next=Time.realtimeSinceStartup+.5f;Dress();}
    int done=Mathf.Clamp(all-todo.Count,0,all);
    var s=say??$"KR-74: painting it from your own game's files, {done} of {all}. "+(disk?"Only at the first start.":"The folder BepInEx/cache cannot be written, so this comes again at every start.");
    // at the bottom in the middle. The main menu has its tips there, so in the menu the message stands in the free corner to the right of them
    bool menu=GameManager.gameState==GameState.Menu;
    if(s!=now||menu!=corner){corner=menu;now=text.text=s;float most=menu?440:1060,rim=menu?12:22;var q=text.GetPreferredValues(s,most,Mathf.Infinity);
     box.anchorMin=box.anchorMax=box.pivot=new Vector2(menu?1:.5f,0);box.anchoredPosition=new Vector2(menu?-8:0,8);box.sizeDelta=new Vector2(Mathf.Min(q.x,most)+2*rim+2,q.y+20);text.rectTransform.offsetMin=new Vector2(rim,0);text.rectTransform.offsetMax=new Vector2(-rim,0);}
    bar.sizeDelta=new Vector2(say==null&&all>0?box.sizeDelta.x*done/all:0,3);}}
 }
}
