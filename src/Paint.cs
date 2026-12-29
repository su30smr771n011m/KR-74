using System;using System.Collections.Generic;using System.IO;using System.IO.Compression;using System.Runtime.InteropServices;using System.Text;using System.Threading;
namespace KR74 {
 /// Puts the KR-74's sheets together on the player's own PC: our paint layers from KR74.paint over the panel detail of the KR-67 that is installed there. Nothing of the game lies in our file.
 /// Knows nothing of Unity, so that it can be tested alone. All pictures have their top row first.
 unsafe sealed partial class Paint:IDisposable {
  /// memory the garbage collector never sees
  public sealed class Block:IDisposable{public byte* P;public readonly long Size;public Block(long n){Size=n;P=(byte*)Marshal.AllocHGlobal((IntPtr)n);}public void Dispose(){if(P!=null)Marshal.FreeHGlobal((IntPtr)P);P=null;GC.SuppressFinalize(this);}~Block(){Dispose();}}
  /// a picture of the game: four bytes a pixel, side a power of two
  public sealed class Game{public Block Data;public int W,H;}
  sealed class Place{public int N,Rows;public double[] M;public float[] Turn;public byte[] Data;public int[] At;}
  sealed class Layer{public int N,Rows,Chan;public byte[] Data;public int[] At;}
  sealed class Stamp{public string File;public bool Full;public int X0,Y0,X1,Y1,BX0,BY0,BX1,BY1;public double[] M=new double[6];public byte[] Al,Sh;public float[] Ink;public Block Art;public int AW,AH;}
  sealed class Hand:IDisposable{public readonly Jpeg J=new Jpeg();public Block Id,A,B,Out,F;public readonly byte[] Buf=new byte[1<<16];
   public static Block Need(ref Block b,long n){if(b==null||b.Size<n){b?.Dispose();b=new Block(n);}return b;}
   public void Dispose(){Id?.Dispose();A?.Dispose();B?.Dispose();Out?.Dispose();F?.Dispose();}}
  readonly string file;readonly Dictionary<string,(long at,int len)> dir=new Dictionary<string,(long,int)>();readonly Dictionary<string,Place> places=new Dictionary<string,Place>();readonly Dictionary<string,Game> game;readonly int crew;readonly ThreadPriority prio;
  public readonly string Id;public volatile int Done,Todo;public volatile bool Stop;static float[] power;
  public Paint(string file,Dictionary<string,Game> game,int crew,ThreadPriority prio=ThreadPriority.BelowNormal){this.file=file;this.game=game;this.crew=Math.Max(1,crew);this.prio=prio;Id=Read(file,dir);}
  static string Read(string file,Dictionary<string,(long,int)> dir){using(var r=new BinaryReader(File.OpenRead(file))){if(new string(r.ReadChars(4))!="KR7P"||r.ReadInt32()!=1)throw new InvalidDataException(Path.GetFileName(file)+" is not readable");var id=r.ReadString();int n=r.ReadInt32();for(int i=0;i<n;i++){var k=r.ReadString();dir[k]=(r.ReadInt64(),r.ReadInt32());}return id;}}
  /// the name of this package, without opening the rest
  public static string Name(string file)=>Read(file,new Dictionary<string,(long,int)>());
  public bool Has(string k)=>dir.ContainsKey(k);
  public BinaryReader Open(string k){var (at,len)=dir[k];var b=new byte[len];using(var f=File.OpenRead(file)){f.Position=at;for(int n=0;n<len;){int q=f.Read(b,n,len-n);if(q<=0)throw new EndOfStreamException(k);n+=q;}}return new BinaryReader(new MemoryStream(b));}
  static byte[] Inflate(byte[] b,int at,int len,int size){var o=new byte[size];using(var d=new DeflateStream(new MemoryStream(b,at,len),CompressionMode.Decompress))for(int n=0;n<size;){int q=d.Read(o,n,size-n);if(q<=0)throw new EndOfStreamException();n+=q;}return o;}
  internal static byte[] Packed(BinaryReader r){int size=r.ReadInt32(),len=r.ReadInt32();return Inflate(r.ReadBytes(len),0,len,size);}
  static int[] Table(BinaryReader r,out byte[] rest){int n=r.ReadInt32();var at=new int[n+1];for(int i=0;i<n;i++)at[i+1]=at[i]+r.ReadInt32();rest=r.ReadBytes(at[n]);return at;}
  Place Where(int n){var k="place"+n;lock(places){if(places.TryGetValue(k,out var p))return p;using(var r=Open(k)){p=new Place{N=r.ReadInt32(),Rows=r.ReadInt32()};int m=r.ReadInt32();p.M=new double[6*m];p.Turn=new float[3*m];for(int i=0;i<6*m;i++)p.M[i]=r.ReadDouble();for(int i=0;i<3*m;i++)p.Turn[i]=r.ReadSingle();p.At=Table(r,out p.Data);}return places[k]=p;}}
  Layer Ours(string k){using(var r=Open(k)){var l=new Layer{N=r.ReadInt32(),Rows=r.ReadInt32(),Chan=r.ReadInt32()};l.At=Table(r,out l.Data);return l;}}
  // ------------------------------------------------ work in bands, every hand takes the next one
  void Crew(int count,Action<int,Hand> work){int next=-1;Exception bad=null;var t=new Thread[Math.Min(crew,count)];
   for(int i=0;i<t.Length;i++){t[i]=new Thread(()=>{using(var h=new Hand())try{for(int k;bad==null&&!Stop&&(k=Interlocked.Increment(ref next))<count;){work(k,h);Interlocked.Increment(ref Done);}}catch(Exception e){bad=e;}}){IsBackground=true,Priority=prio,Name="KR-74 paint"};t[i].Start();}
   foreach(var x in t)x.Join();if(bad!=null)throw new Exception(bad.Message,bad);if(Stop)throw new OperationCanceledException();}
  /// piece of the sheet for every pixel of a band
  static ushort* Ids(Place p,int band,Hand h){int rows=p.Rows,n=p.N;long size=2L*n*rows;var o=(ushort*)Hand.Need(ref h.Id,size).P;
   using(var d=new DeflateStream(new MemoryStream(p.Data,p.At[band],p.At[band+1]-p.At[band]),CompressionMode.Decompress)){byte* b=(byte*)o;long k=0;while(k<size){int q=d.Read(h.Buf,0,(int)Math.Min(h.Buf.Length,size-k));if(q<=0)throw new EndOfStreamException();Marshal.Copy(h.Buf,0,(IntPtr)(b+k),q);k+=q;}}
   for(int y=0;y<rows;y++){var a=o+(long)y*n;for(int x=1;x<n;x++)a[x]^=a[x-1];}return o;}
  /// smooth reading (Catmull-Rom) of chosen channels of a game picture at the places of one row; writes c values per pixel, leaves pixels without a place alone
  static void Row(Game g,ushort* id,double[] M,int n,int y,int c,int ch0,int ch1,int ch2,int ch3,float* o){
   int w=g.W,h=g.H,wm=w-1,hm=h-1;byte* p=g.Data.P;int last=-1;double ax=0,ay=0,bx=0,by=0;int* cx=stackalloc int[4];byte** r=stackalloc byte*[4];float* q=stackalloc float[4];int* ch=stackalloc int[4];ch[0]=ch0;ch[1]=ch1;ch[2]=ch2;ch[3]=ch3;
   for(int x=0;x<n;x++,o+=c){int i=id[x];if(i==0)continue;if(i!=last){last=i;int m=6*i;ax=M[m]*w;bx=(M[m+1]*(y+.5)+M[m+2])*w-.5;ay=-M[m+3]*h;by=(1-M[m+4]*(y+.5)-M[m+5])*h-.5;}
    double sx=ax*(x+.5)+bx,sy=ay*(x+.5)+by;int x0=(int)sx;if(x0>sx)x0--;int y0=(int)sy;if(y0>sy)y0--;float t=(float)(sx-x0),t2=t*t,t3=t2*t,a0=-.5f*t3+t2-.5f*t,a1=1.5f*t3-2.5f*t2+1f,a2=-1.5f*t3+2f*t2+.5f*t,a3=.5f*t3-.5f*t2;
    t=(float)(sy-y0);t2=t*t;t3=t2*t;float b0=-.5f*t3+t2-.5f*t,b1=1.5f*t3-2.5f*t2+1f,b2=-1.5f*t3+2f*t2+.5f*t,b3=.5f*t3-.5f*t2;
    int k0=4*((x0-1)&wm),k1=4*(x0&wm),k2=4*((x0+1)&wm),k3=4*((x0+2)&wm);byte* r0=p+4L*w*((y0-1)&hm),r1=p+4L*w*(y0&hm),r2=p+4L*w*((y0+1)&hm),r3=p+4L*w*((y0+2)&hm);
    for(int j=0;j<c;j++){int d=ch[j],e0=k0+d,e1=k1+d,e2=k2+d,e3=k3+d;o[j]=(r0[e0]*a0+r0[e1]*a1+r0[e2]*a2+r0[e3]*a3)*b0+(r1[e0]*a0+r1[e1]*a1+r1[e2]*a2+r1[e3]*a3)*b1+(r2[e0]*a0+r2[e1]*a1+r2[e2]*a2+r2[e3]*a3)*b2+(r3[e0]*a0+r3[e1]*a1+r3[e2]*a2+r3[e3]*a3)*b3;}}}
  static byte Cut(float v)=>v<=0?(byte)0:v>=255?(byte)255:(byte)v;
  // ------------------------------------------------ packing with all smaller sizes
  /// kind 1 = DXT1 of three channels, 5 = DXT5 of four, 2 = two channel relief
  sealed class Sheet{public int N,Kind,Chan,Levels;public Block Out,Half;public long[] At;}
  static Sheet New(int n,int kind){var s=new Sheet{N=n,Kind=kind,Chan=kind==1?3:kind==5?4:2};s.At=new long[32];long t=12;int l=0;for(int w=n;;w>>=1,l++){s.At[l]=t;long b=(w+3)/4;t+=b*b*(kind==1?8:16);if(w==1)break;}s.Levels=l+1;s.Out=new Block(t);s.Half=new Block((long)(n/2)*(n/2)*s.Chan);
   var o=s.Out.P;o[0]=(byte)'V';o[1]=(byte)'T';o[2]=(byte)'E';o[3]=(byte)'X';var u=(ushort*)(o+4);u[0]=u[1]=(ushort)n;u[2]=(ushort)s.Levels;u[3]=(ushort)(kind==1?10:kind==5?12:27);return s;}
  /// rows y .. y+rows of one size, src holds just these rows
  static void Squeeze(Sheet s,int level,int n,int y,int rows,byte* src){int c=s.Chan,bw=(n+3)/4,size=s.Kind==1?8:16;int* p=stackalloc int[48];int* q=stackalloc int[16];int* e=stackalloc int[16];
   for(int yy=0;yy<rows;yy+=4){int by=(n-1-(y+yy))/4;ulong* o=(ulong*)(s.Out.P+s.At[level]+(long)by*bw*size);
    for(int bx=0;bx<bw;bx++){
     for(int j=0;j<4;j++){int ty=by*4+j;if(ty>n-1)ty=n-1;byte* a=src+(long)(n-1-ty-y)*n*c;for(int i=0;i<4;i++){int x=bx*4+i;if(x>n-1)x=n-1;byte* v=a+x*c;int k=j*4+i;if(c>=3){p[3*k]=v[0];p[3*k+1]=v[1];p[3*k+2]=v[2];if(c==4)q[k]=v[3];}else{q[k]=v[0];e[k]=v[1];}}}
     if(c==3)*o++=Pack.Colour(p);else if(c==4){*o++=Pack.Single(q,false);*o++=Pack.Colour(p);}else{*o++=Pack.Single(q,true);*o++=Pack.Single(e,true);}}}}
  static void Shrink(byte* src,int n,int rows,int c,byte* to){int m=n/2;for(int y=0;y<rows/2;y++){byte* a=src+(long)2*y*n*c,b=a+(long)n*c,o=to+(long)y*m*c;for(int x=0;x<m;x++,a+=2*c,b+=2*c,o+=c){int r=1+((x^y)&1);for(int k=0;k<c;k++)o[k]=(byte)((a[k]+a[k+c]+b[k]+b[k+c]+r)>>2);}}}
  void Smaller(Sheet s){int n=s.N/2,c=s.Chan;var a=s.Half;for(int l=1;l<s.Levels;l++){Block b=n>1?new Block((long)(n/2)*(n/2)*c):null;int rows=Math.Min(64,n),bands=n/rows,w=n,lv=l;var A=a;
     void Do(int k){byte* src=A.P+(long)k*rows*w*c;Squeeze(s,lv,w,k*rows,rows,src);if(b!=null)Shrink(src,w,rows,c,b.P+(long)k*(rows/2)*(w/2)*c);}
     if(bands>2){Todo+=bands;Crew(bands,(k,h)=>Do(k));}else for(int k=0;k<bands;k++)Do(k);
     A.Dispose();a=b;n/=2;}s.Half=null;}
  // ------------------------------------------------ the sheets
  /// a finished .tex in memory: 12 bytes head, then the blocks
  public Block Make(string name){
   switch(name){
    case "KR74_b":return Shared(name,1,"b",new[]{0,1,2,-1},0,new[]{"b"});
    case "KR74_m":return Shared(name,5,"m",new[]{0,-1,-1,3},0,new[]{"m0","m1"});
    case "KR74_n":return Shared(name,2,"n",new[]{3,1,-1,-1},1,new[]{"nx","ny"});
    case "KR74_dmg_b":return Shared(name,5,"db",new[]{0,1,2,3},2,new[]{"db","da"});
    case "KR74_dmg_n":return Shared(name,5,"dn",new[]{3,1,-1,-1},1,new[]{"dx","dy"});
    case "KR74_ao":return Shared(name,1,null,null,0,new[]{"ao"});
    default:return Skin(name);}}
  static byte[] Band(Layer l,int k,Hand h,ref Block b){var o=Hand.Need(ref b,(long)l.N*l.Rows*l.Chan);h.J.Read(l.Data,l.At[k],l.At[k+1]-l.At[k],o.P,l.N*l.Chan);if(h.J.W!=l.N||h.J.H!=l.Rows||h.J.N!=l.Chan)throw new InvalidDataException("a layer has another size");return null;}
  Block Shared(string name,int kind,string src,int[] ch,int rule,string[] layers){
   var L=Array.ConvertAll(layers,Ours);int n=L[0].N,rows=L[0].Rows,bands=n/rows;var pl=src==null?null:Where(n);var g=src==null?null:game[src];var s=New(n,kind);int c=s.Chan,nc=0;if(ch!=null)foreach(var x in ch)if(x>=0)nc++;var fix=Fixes(name,n,rows);
   int d0=0,d1=0,d2=0,d3=0;if(ch!=null){var t=new List<int>();foreach(var x in ch)if(x>=0)t.Add(x);while(t.Count<4)t.Add(0);d0=t[0];d1=t[1];d2=t[2];d3=t[3];}
   Todo+=bands;Crew(bands,(k,h)=>{
    Band(L[0],k,h,ref h.A);if(L.Length>1)Band(L[1],k,h,ref h.B);ushort* id=pl==null?null:Ids(pl,k,h);byte* o=Hand.Need(ref h.Out,(long)n*rows*c).P;float* f=pl==null?null:(float*)Hand.Need(ref h.F,4L*n*4).P;
    for(int y=0;y<rows;y++){byte* w=o+(long)y*n*c,a=h.A.P+(long)y*n*L[0].Chan,b=L.Length>1?h.B.P+(long)y*n:null;ushort* i=id==null?null:id+(long)y*n;if(i!=null)Row(g,i,pl.M,n,k*rows+y,nc,d0,d1,d2,d3,f);
     for(int x=0;x<n;x++,w+=c){int q=i==null?0:i[x];float* v=f+x*nc;
      if(q==0){switch(name){case "KR74_b":w[0]=a[3*x];w[1]=a[3*x+1];w[2]=a[3*x+2];break;case "KR74_m":w[0]=w[1]=w[2]=a[x];w[3]=b[x];break;case "KR74_n":w[0]=a[x];w[1]=b[x];break;case "KR74_dmg_b":w[0]=a[3*x];w[1]=a[3*x+1];w[2]=a[3*x+2];w[3]=b[x];break;case "KR74_dmg_n":w[0]=255;w[1]=w[2]=b[x];w[3]=a[x];break;default:w[0]=w[1]=w[2]=a[x];break;}continue;}
      if(rule==1){float nx=v[0]/127.5f-1f,ny=v[1]/127.5f-1f,cs=pl.Turn[3*q],sn=pl.Turn[3*q+1];if(pl.Turn[3*q+2]>0)ny=-ny;float X=cs*nx-sn*ny,Y=sn*nx+cs*ny,t=(float)Math.Sqrt(X*X+Y*Y);if(t>.94f){t=.94f/t;X*=t;Y*=t;}byte bx=Cut((X*.5f+.5f)*255f+.5f),by=Cut((Y*.5f+.5f)*255f+.5f);if(kind==2){w[0]=bx;w[1]=by;}else{w[0]=255;w[1]=w[2]=by;w[3]=bx;}}
      else if(kind==1){w[0]=Cut(v[0]);w[1]=Cut(v[1]);w[2]=Cut(v[2]);}
      else if(rule==0){w[0]=w[1]=w[2]=Cut(v[0]);w[3]=Cut(v[1]);}
      else{w[0]=Cut(v[0]+.5f);w[1]=Cut(v[1]+.5f);w[2]=Cut(v[2]+.5f);w[3]=Cut(v[3]+.5f);}}}
    if(fix!=null)for(int j=fix.At[k];j<fix.At[k+1];j++){byte* w=o+((long)(fix.Y[j]-k*rows)*n+fix.X[j])*c;for(int q=0;q<c;q++)w[q]=fix.V[j*c+q];}
    Squeeze(s,0,n,k*rows,rows,o);Shrink(o,n,rows,c,s.Half.P+(long)k*(rows/2)*(n/2)*c);});
   Smaller(s);return s.Out;}
  sealed class Fix{public ushort[] Y,X;public byte[] V;public int[] At;}
  Fix Fixes(string name,int n,int rows){if(!Has(name+".fix"))return null;using(var r=Open(name+".fix")){int m=r.ReadInt32(),c=r.ReadInt32();var b=Packed(r);var f=new Fix{Y=new ushort[m],X=new ushort[m],V=new byte[m*c],At=new int[n/rows+1]};Buffer.BlockCopy(b,0,f.Y,0,2*m);Buffer.BlockCopy(b,2*m,f.X,0,2*m);Buffer.BlockCopy(b,4*m,f.V,0,m*c);for(int k=1,j=0;k<f.At.Length;k++){while(j<m&&f.Y[j]<k*rows)j++;f.At[k]=j;}return f;}}
  // finished colour = layer x detail ^ e, detail = panel detail of the KR-67 / its plain paint, e a little less in light paint
  const int PE=64,PS=2048;const float Low=.04f,High=2.2f;
  static float[] Power(){if(power!=null)return power;var t=new float[PE*(PS+1)];for(int e=0;e<PE;e++)for(int i=0;i<=PS;i++)t[e*(PS+1)+i]=(float)Math.Pow(Math.Max(Low,i*High/PS),1-.22*e/(PE-1));return power=t;}
  Block Skin(string name){
   var l=Ours(name);int n=l.N,rows=l.Rows,bands=n/rows;var pl=Where(n);var g=game["b"];var s=New(n,1);var T=Power();var stamps=Stamps(name);Todo+=bands;
   Crew(bands,(k,h)=>{Band(l,k,h,ref h.A);ushort* id=Ids(pl,k,h);byte* o=h.A.P;float* f=(float*)Hand.Need(ref h.F,4L*n*3).P;int y0=k*rows;
    fixed(float* t=T)for(int y=0;y<rows;y++){byte* w=o+(long)y*n*3;ushort* i=id+(long)y*n;Row(g,i,pl.M,n,y0+y,3,0,1,2,0,f);bool art=false;foreach(var q in stamps)art|=y0+y>=q.Y0&&y0+y<q.Y1;
     if(art)foreach(var q in stamps)if(y0+y>=q.Y0&&y0+y<q.Y1)Dab(q,y0+y,w,i,f,t);
     for(int x=0;x<n;x++,w+=3){if(i[x]==0||i[x]==65535)continue;Mix(w,f+3*x,t,w);}}
    Squeeze(s,0,n,y0,rows,o);Shrink(o,n,rows,3,s.Half.P+(long)k*(rows/2)*(n/2)*3);});
   Smaller(s);foreach(var q in stamps)q.Art=null;return s.Out;}
  static void Mix(byte* a,float* v,float* t,byte* w){int m=a[0]+a[1]+a[2];int e=m<=315?0:m>=555?PE-1:(int)((m-315)*((PE-1)/240f)+.5f);float* p=t+e*(PS+1);
   for(int c=0;c<3;c++){float s=v[c]*(c==0?1f/83f:c==1?1f/84f:1f/86.5f);if(s<Low)s=Low;else if(s>High)s=High;w[c]=Cut(a[c]*p[(int)(s*(PS/High)+.5f)]+.5f);}}
  // ------------------------------------------------ the emblems of both sides, taken from the player's game
  Stamp[] Stamps(string skin){var k="stamps/"+skin;if(!Has(k))return new Stamp[0];var L=new List<Stamp>();using(var r=Open(k)){int n=r.ReadInt32();for(int i=0;i<n;i++){var s=new Stamp{File=r.ReadString(),Full=r.ReadByte()!=0,BX0=r.ReadInt32(),BY0=r.ReadInt32(),BX1=r.ReadInt32(),BY1=r.ReadInt32(),X0=r.ReadInt32(),Y0=r.ReadInt32(),X1=r.ReadInt32(),Y1=r.ReadInt32()};for(int j=0;j<6;j++)s.M[j]=r.ReadDouble();s.Ink=new float[7];for(int j=0;j<7;j++)s.Ink[j]=r.ReadSingle();var mask="mask/"+r.ReadString();using(var q=Open(mask)){s.Al=Packed(q);s.Sh=Packed(q);}if(!game.TryGetValue(s.File,out var g))continue;Art(s,g);L.Add(s);}}return L.ToArray();}
  /// the emblem as the artist wants it: full colours with their cover, or one ink with the pattern cut out. Four numbers a pixel, colours already times cover
  static void Art(Stamp s,Game g){int w=s.AW=s.BX1-s.BX0,h=s.AH=s.BY1-s.BY0;s.Art=new Block(16L*w*h);var o=(float*)s.Art.P;for(int y=0;y<h;y++)for(int x=0;x<w;x++,o+=4){byte* p=g.Data.P+4*((long)(s.BY0+y)*g.W+s.BX0+x);float a=p[3]/255f;if(s.Full){o[0]=p[0]*a;o[1]=p[1]*a;o[2]=p[2]*a;o[3]=a;}else{float l=Math.Max(p[0],Math.Max(p[1],p[2]))/255f;o[0]=o[1]=o[2]=0;o[3]=l<=.16f?0:a*(l>.6f?1f:l>.3f?.62f:.34f);}}}
  static void Dab(Stamp s,int y,byte* w,ushort* id,float* f,float* t){
   int bw=s.X1-s.X0;long row=(long)(y-s.Y0)*bw;float* c=stackalloc float[4];float* v=(float*)s.Art.P;int W=s.AW,H=s.AH;
   for(int x=s.X0;x<s.X1;x++){int al=s.Al[row+x-s.X0];if(al==0)continue;double u=s.M[0]*(x+.5)+s.M[1]*(y+.5)+s.M[2],q=s.M[3]*(x+.5)+s.M[4]*(y+.5)+s.M[5];double sx=u*W-.5,sy=q*H-.5;int x0=(int)Math.Floor(sx),y0=(int)Math.Floor(sy);float fx=(float)(sx-x0),fy=(float)(sy-y0);c[0]=c[1]=c[2]=c[3]=0;
    for(int j=0;j<2;j++)for(int i=0;i<2;i++){int X=x0+i,Y=y0+j;if(X<0||Y<0||X>=W||Y>=H)continue;float k=(i==0?1f-fx:fx)*(j==0?1f-fy:fy);float* p=v+4L*((long)Y*W+X);c[0]+=k*p[0];c[1]+=k*p[1];c[2]+=k*p[2];c[3]+=k*p[3];}
    byte* o=w+3*x;int d=id[x];if(d!=0&&d!=65535)Mix(o,f+3*x,t,o);
    float a=c[3]*al/255f,sh=s.Sh[row+x-s.X0]*(2f/255f);if(d!=0&&sh==0){float l=(Cut(f[3*x])+Cut(f[3*x+1])+Cut(f[3*x+2]))/3f/84f;l=l<.1f?.1f:l>1.5f?1.5f:l;sh=(float)Math.Pow(l,.75);}id[x]=65535;if(a<=0)continue;
    if(s.Full){float z=1f/Math.Max(c[3],1e-4f);for(int k=0;k<3;k++)o[k]=Cut(o[k]*(1-a)+(c[k]*z*.86f+8f)*sh*a+.5f);}
    else{float m=s.Ink[6]<=0?0:((o[0]+o[1]+o[2])/3f-s.Ink[6])/12f+.5f;m=m<0?0:m>1?1:m;for(int k=0;k<3;k++)o[k]=Cut(o[k]*(1-a)+(s.Ink[k]*(1-m)+s.Ink[3+k]*m)*sh*a+.5f);}}}
  // ------------------------------------------------ the game's own pictures
  /// takes the KR-67's coarse lettering out of its sheets, our numbers and warnings go there
  public void Clean(){if(!Has("clean"))return;using(var r=Open("clean")){int n=r.ReadInt32(),m=r.ReadInt32();var b=Packed(r);var g=game["b"];for(int i=0;i<n;i++){byte* p=g.Data.P+4*((long)(b[2*i]|b[2*i+1]<<8)*g.W+(b[2*n+2*i]|b[2*n+2*i+1]<<8));p[0]=b[4*n+3*i];p[1]=b[4*n+3*i+1];p[2]=b[4*n+3*i+2];}int q=7*n;g=game["m"];for(int i=0;i<m;i++){byte* p=g.Data.P+4*((long)(b[q+2*i]|b[q+2*i+1]<<8)*g.W+(b[q+2*m+2*i]|b[q+2*m+2*i+1]<<8));p[3]=b[q+4*m+i];}}}
  /// how sharp a picture is, in 8 x 8 fields: tells a new version of the game's sheet and one that is only there in half its size
  public static float[] Sharp(Game g){var o=new float[64];int s=g.W/8;for(int j=0;j<8;j++)for(int i=0;i<8;i++){long t=0;for(int y=j*s+1;y<(j+1)*s;y+=3){byte* p=g.Data.P+4*((long)y*g.W+i*s+1);byte* q=p-4L*g.W;for(int x=1;x<s;x++,p+=4,q+=4)for(int c=0;c<4;c++)t+=Math.Abs(p[c]-p[c-4])+Math.Abs(p[c]-q[c]);}o[j*8+i]=t/(float)(s*s/3);}return o;}
  /// 1 = as expected, below about .8 = blurred, another picture: 0
  public float Fits(string k){if(!Has("sharp/"+k))return 1;var a=Sharp(game[k]);double ab=0,bb=0,aa=0;using(var r=Open("sharp/"+k))for(int i=0;i<64;i++){float b=r.ReadSingle();ab+=a[i]*b;bb+=b*b;aa+=a[i]*a[i];}double like=ab/Math.Sqrt(Math.Max(aa*bb,1e-9));return like<.97?0:(float)(ab/bb);}
  public void Dispose(){places.Clear();}
 }
}
