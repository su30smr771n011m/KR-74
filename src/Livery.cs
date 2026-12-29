using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.IO.Compression;using System.Linq;using System.Text;using System.Threading;
namespace KR74 {
 /// Writes a folder for people who want to paint their own skin: the model, the sheets, a layered file and a map with the names of the parts. Only when somebody asks for it.
 /// Everything in it that comes from the KR-67 is taken from the game on this PC at that moment, our own file holds only masks, names and a list of faces.
 /// Knows nothing of Unity, so that it can be tested alone. All pictures have their top row first.
 static unsafe class Livery {
  const int N=4096;
  // ------------------------------------------------ files
  static uint[] crc;static uint Crc(uint c,byte[] b,int n){if(crc==null){var t=new uint[256];for(uint i=0;i<256;i++){uint k=i;for(int j=0;j<8;j++)k=(k&1)!=0?0xedb88320u^(k>>1):k>>1;t[i]=k;}crc=t;}for(int i=0;i<n;i++)c=crc[(c^b[i])&255]^(c>>8);return c;}
  static void Big(Stream f,uint v){f.WriteByte((byte)(v>>24));f.WriteByte((byte)(v>>16));f.WriteByte((byte)(v>>8));f.WriteByte((byte)v);}
  static void Chunk(Stream f,string k,byte[] b,int n){Big(f,(uint)n);var t=Encoding.ASCII.GetBytes(k);f.Write(t,0,4);f.Write(b,0,n);Big(f,Crc(Crc(0xffffffffu,t,4),b,n)^0xffffffffu);}
  /// c = 1 grey, 3 colour, 4 colour and cover
  static void Png(string file,byte* p,int n,int c){using(var f=File.Create(file)){
    f.Write(new byte[]{137,80,78,71,13,10,26,10},0,8);var h=new MemoryStream();Big(h,(uint)n);Big(h,(uint)n);h.Write(new byte[]{8,(byte)(c==1?0:c==3?2:6),0,0,0},0,5);Chunk(f,"IHDR",h.ToArray(),13);
    var z=new MemoryStream();z.WriteByte(0x78);z.WriteByte(0x9c);uint a=1,b=0;int w=n*c;var r=new byte[w+1];r[0]=1;                                   // every row as differences to the pixel on the left
    using(var d=new DeflateStream(z,CompressionLevel.Optimal,true))for(int y=0;y<n;y++){byte* q=p+(long)y*w;for(int x=0;x<w;x++)r[x+1]=(byte)(q[x]-(x<c?0:q[x-c]));for(int x=0;x<=w;){int e=Math.Min(w+1,x+3800);for(;x<e;x++){a+=r[x];b+=a;}a%=65521;b%=65521;}d.Write(r,0,w+1);}
    Big(z,b<<16|a);Chunk(f,"IDAT",z.GetBuffer(),(int)z.Length);Chunk(f,"IEND",new byte[0],0);}}
  // ------------------------------------------------ the finished sheets of the mod, blocks of a graphics card back to pixels
  static void Colours(byte* b,byte* o){int a=b[0]|b[1]<<8,c=b[2]|b[3]<<8;int* p=stackalloc int[12];for(int k=0;k<2;k++){int v=k==0?a:c,r=v>>11,g=v>>5&63,l=v&31;p[3*k]=r<<3|r>>2;p[3*k+1]=g<<2|g>>4;p[3*k+2]=l<<3|l>>2;}for(int k=0;k<3;k++){p[6+k]=a>c?(2*p[k]+p[3+k])/3:(p[k]+p[3+k])/2;p[9+k]=a>c?(p[k]+2*p[3+k])/3:0;}uint i=*(uint*)(b+4);for(int q=0;q<16;q++,i>>=2){int s=3*(int)(i&3);o[3*q]=(byte)p[s];o[3*q+1]=(byte)p[s+1];o[3*q+2]=(byte)p[s+2];}}
  static void Values(byte* b,byte* o){int a=b[0],c=b[1];int* p=stackalloc int[8];p[0]=a;p[1]=c;for(int k=1;k<7;k++)p[k+1]=a>c?((7-k)*a+k*c)/7:k<5?((5-k)*a+k*c)/5:k==5?0:255;ulong i=*(ulong*)b>>16;for(int q=0;q<16;q++,i>>=3)o[q]=(byte)p[i&7];}
  /// kind 10: three channels, 12: three and one, 27: two
  static Paint.Block Flat(byte* t,out int n,out int c){var u=(ushort*)(t+4);n=u[0];int kind=u[3];c=kind==10?3:kind==12?4:2;var o=new Paint.Block((long)n*n*c);int bw=n/4;byte* b=t+12;byte* q=stackalloc byte[48];byte* v=stackalloc byte[16];byte* w=stackalloc byte[16];
   for(int by=0;by<bw;by++)for(int bx=0;bx<bw;bx++){if(kind==10){Colours(b,q);b+=8;}else if(kind==12){Values(b,v);Colours(b+8,q);b+=16;}else{Values(b,v);Values(b+8,w);b+=16;}
     for(int j=0;j<4;j++){byte* r=o.P+((long)(n-1-(by*4+j))*n+bx*4)*c;for(int i=0;i<4;i++,r+=c){int k=4*j+i;if(c==2){r[0]=v[k];r[1]=w[k];}else{r[0]=q[3*k];r[1]=q[3*k+1];r[2]=q[3*k+2];if(c==4)r[3]=v[k];}}}}
   return o;}
  // ------------------------------------------------ the model
  sealed class Mesh{public float[] V,N,U;public int[] T;}
  static Dictionary<string,Mesh> Meshes(byte[] b){var D=new Dictionary<string,Mesh>();using(var r=new BinaryReader(new MemoryStream(b))){r.ReadInt32();int n=r.ReadInt32();float[] F(int c){var o=new float[c];Buffer.BlockCopy(r.ReadBytes(4*c),0,o,0,4*c);return o;}
    for(;n>0;n--){var k=Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));int nv=r.ReadInt32();bool two=r.ReadByte()!=0;int ns=r.ReadInt32();var m=new Mesh{V=F(3*nv),N=F(3*nv),U=F(2*nv)};r.ReadBytes(4*nv);if(two)r.ReadBytes(8*nv);for(int s=0;s<ns;s++){int q=r.ReadInt32();var t=new int[q];Buffer.BlockCopy(r.ReadBytes(4*q),0,t,0,4*q);if(s==0)m.T=t;}D[k]=m;}}return D;}
  sealed class Group{public string Name;public byte[] Colour;public readonly List<float> P=new List<float>(),N=new List<float>(),U=new List<float>();public readonly List<int> Piece=new List<int>();}
  /// the faces that wear a livery, standing where they stand on the jet, the loose parts below their place
  static List<Group> Faces(byte[] list,byte[] mesh){var D=Meshes(mesh);var L=new List<Group>();using(var r=new BinaryReader(new MemoryStream(list))){
    for(int n=r.ReadInt32();n>0;n--)L.Add(new Group{Name=r.ReadString(),Colour=r.ReadBytes(3)});var glass=new Group{Name="Canopy_glass"};
    int count=r.ReadInt32();for(int piece=0;piece<count;piece++){
     var m=D[r.ReadString()];int gi=r.ReadByte();var g=gi==255?glass:L[gi];var M=new double[12];for(int i=0;i<12;i++)M[i]=r.ReadSingle();int nt=r.ReadInt32();var on=r.ReadBytes((nt+7)/8);if(m.T.Length!=3*nt)throw new InvalidDataException("the list of faces does not fit the model");
     // turning of the normals: the cofactors, their sign says if the piece is mirrored
     var C=new double[9];for(int i=0;i<3;i++)for(int j=0;j<3;j++){int a=(i+1)%3,b=(i+2)%3,c=(j+1)%3,d=(j+2)%3;C[3*i+j]=M[4*a+c]*M[4*b+d]-M[4*a+d]*M[4*b+c];}double det=M[0]*C[0]+M[1]*C[1]+M[2]*C[2];
     for(int t=0;t<nt;t++){if((on[t>>3]>>(t&7)&1)==0)continue;g.Piece.Add(piece);for(int k=0;k<3;k++){int v=m.T[3*t+(det<0?2-k:k)];double x=m.V[3*v],y=m.V[3*v+1],z=m.V[3*v+2],nx=m.N[3*v],ny=m.N[3*v+1],nz=m.N[3*v+2];
       var w=new double[3];for(int i=0;i<3;i++){g.P.Add((float)(M[4*i]*x+M[4*i+1]*y+M[4*i+2]*z+M[4*i+3]));w[i]=(C[3*i]*nx+C[3*i+1]*ny+C[3*i+2]*nz)*Math.Sign(det);}double l=Math.Max(1e-12,Math.Sqrt(w[0]*w[0]+w[1]*w[1]+w[2]*w[2]));for(int i=0;i<3;i++)g.N.Add((float)(w[i]/l));g.U.Add(m.U[2*v]);g.U.Add(m.U[2*v+1]);}}}
    L.Add(glass);}return L;}
  static void Model(string file,List<Group> L){var I=CultureInfo.InvariantCulture;using(var f=new StreamWriter(file+".obj",false,new UTF8Encoding(false))){f.NewLine="\n";
    f.WriteLine("# KR-74 paint model, metres, y up, nose along -z\nmtllib "+Path.GetFileName(file)+".mtl");int v0=1,t0=1,n0=1;
    foreach(var g in L){f.WriteLine("o "+g.Name);var V=new Dictionary<(int,int,int,int,int),int>();var T=new Dictionary<(float,float),int>();var Q=new Dictionary<(int,int,int),int>();var two=new Dictionary<(int,(int,int,int),(int,int,int),(int,int,int)),int>();var faces=new StringBuilder();
     for(int t=0;t<g.Piece.Count;t++){
      // both sides of a thin sheet keep corners of their own, or a program that joins equal corners loses one of them
      var c=new (int,int,int)[3];for(int k=0;k<3;k++){int a=9*t+3*k;c[k]=((int)Math.Round(g.P[a]*1e4),(int)Math.Round(g.P[a+1]*1e4),(int)Math.Round(g.P[a+2]*1e4));}if(c[0]==c[1]||c[1]==c[2]||c[0]==c[2])continue;var s=((int,int,int)[])c.Clone();Array.Sort(s);var key=(g.Piece[t],s[0],s[1],s[2]);two.TryGetValue(key,out int side);two[key]=side+1;
      faces.Append('f');for(int k=0;k<3;k++){int a=9*t+3*k,u=6*t+2*k;var vk=(g.Piece[t],side,c[k].Item1,c[k].Item2,c[k].Item3);if(!V.TryGetValue(vk,out int vi)){V[vk]=vi=V.Count;f.WriteLine(string.Format(I,"v {0:0.#####} {1:0.#####} {2:0.#####}",g.P[a],g.P[a+1],g.P[a+2]));}
       var tk=(g.U[u],g.U[u+1]);if(!T.TryGetValue(tk,out int ti)){T[tk]=ti=T.Count;f.WriteLine(string.Format(I,"vt {0:0.######} {1:0.######}",tk.Item1,tk.Item2));}
       var nk=((int)Math.Round(g.N[a]*1e4),(int)Math.Round(g.N[a+1]*1e4),(int)Math.Round(g.N[a+2]*1e4));if(!Q.TryGetValue(nk,out int ni)){Q[nk]=ni=Q.Count;f.WriteLine(string.Format(I,"vn {0:0.####} {1:0.####} {2:0.####}",nk.Item1/1e4,nk.Item2/1e4,nk.Item3/1e4));}
       faces.Append(' ').Append(v0+vi).Append('/').Append(t0+ti).Append('/').Append(n0+ni);}faces.Append('\n');}
     f.WriteLine("usemtl "+(g.Colour==null?"Canopy_not_painted":"KR74")+"\ns 1");f.Write(faces);v0+=V.Count;t0+=T.Count;n0+=Q.Count;}}
   File.WriteAllText(file+".mtl","newmtl KR74\nKd 1 1 1\nmap_Kd Textures/KR74_BaseColor.png\n\nnewmtl Canopy_not_painted\nKd 0.012 0.011 0.009\n");}
  // ------------------------------------------------ the map
  /// tint: every part in the colour of its group over the grey sheet. lines: the outlines, colour and cover
  static void Map(List<Group> L,byte* tint,byte* on,byte* lines){
   foreach(var g in L){if(g.Colour==null)continue;var E=new Dictionary<(int,int,int,int),int>();int K(float v)=>(int)Math.Round(v*2e4);
    for(int t=0;t<g.Piece.Count;t++){double[] x=new double[3],y=new double[3];for(int k=0;k<3;k++){x[k]=g.U[6*t+2*k]*(double)N;y[k]=(1-(double)g.U[6*t+2*k+1])*N;}
     for(int k=0;k<3;k++){int a=6*t+2*k,b=6*t+2*((k+1)%3);var p=(K(g.U[a]),K(g.U[a+1]));var q=(K(g.U[b]),K(g.U[b+1]));var e=p.CompareTo(q)<=0?(p.Item1,p.Item2,q.Item1,q.Item2):(q.Item1,q.Item2,p.Item1,p.Item2);E.TryGetValue(e,out int c);E[e]=c+1;}
     double A=(x[1]-x[0])*(y[2]-y[0])-(y[1]-y[0])*(x[2]-x[0]);if(Math.Abs(A)<1e-6)continue;double sg=Math.Sign(A);int x0=(int)Math.Max(0,x.Min()-1),x1=(int)Math.Min(N-1,x.Max()+1),y0=(int)Math.Max(0,y.Min()-1),y1=(int)Math.Min(N-1,y.Max()+1);
     for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){bool inside=true;for(int k=0;k<3&&inside;k++){int m=(k+1)%3;double dx=x[m]-x[k],dy=y[m]-y[k];inside=sg*(dx*(j+.5-y[k])-dy*(i+.5-x[k]))>=-.6*Math.Sqrt(dx*dx+dy*dy);}
       if(!inside)continue;long o=(long)j*N+i;on[o]=1;for(int k=0;k<3;k++)tint[3*o+k]=g.Colour[k];}}
    foreach(var e in E){if(e.Value!=1)continue;var (ax,ay,bx,by)=e.Key;double px=ax/2e4*N,py=(1-ay/2e4)*N,qx=bx/2e4*N,qy=(1-by/2e4)*N,dx=qx-px,dy=qy-py,l=dx*dx+dy*dy;
     for(int j=(int)Math.Max(0,Math.Min(py,qy)-2);j<=Math.Min(N-1,Math.Max(py,qy)+2);j++)for(int i=(int)Math.Max(0,Math.Min(px,qx)-2);i<=Math.Min(N-1,Math.Max(px,qx)+2);i++){double u=l<=0?0:((i+.5-px)*dx+(j+.5-py)*dy)/l;u=u<0?0:u>1?1:u;double d=Math.Sqrt(Math.Pow(i+.5-px-u*dx,2)+Math.Pow(j+.5-py-u*dy,2));int a=(int)(255*(2-d)+.5);if(a<=0)continue;if(a>255)a=255;byte* o=lines+4*((long)j*N+i);o[0]=20;o[1]=22;o[2]=26;if(a>o[3])o[3]=(byte)a;}}}}
  /// lays b over a, both with cover
  static void Over(byte* a,byte* b,long n){for(long i=0;i<n;i++,a+=4,b+=4){int t=b[3];if(t==0)continue;int s=a[3]*(255-t)/255,w=t+s;for(int k=0;k<3;k++)a[k]=(byte)((b[k]*t+a[k]*s+w/2)/w);a[3]=(byte)w;}}
  // ------------------------------------------------ the layered file
  static int Bits(byte* p,int step,int n,byte[] o){int k=0,i=0;while(i<n){int r=1;while(i+r<n&&r<128&&p[(i+r)*step]==p[i*step])r++;if(r>1){o[k++]=(byte)(257-r);o[k++]=p[i*step];i+=r;continue;}int s=i;while(i<n&&i-s<128&&!(i+2<n&&p[i*step]==p[(i+1)*step]&&p[i*step]==p[(i+2)*step]))i++;o[k++]=(byte)(i-s-1);for(;s<i;s++)o[k++]=p[s*step];}return k;}
  static void Short(Stream f,int v){f.WriteByte((byte)(v>>8));f.WriteByte((byte)v);}
  static (byte[] len,byte[] data) Rows(byte* p,int step){var l=new MemoryStream();var d=new MemoryStream();var o=new byte[2*N+16];for(int y=0;y<N;y++){int k=Bits(p+(long)y*N*step,step,N,o);Short(l,k);d.Write(o,0,k);}return (l.ToArray(),d.ToArray());}
  sealed class Sheet{public string Name;public byte* P;public int C;public bool Mul,Hide,Lock;}             // C = 1 grey, 3 colour, 4 colour and cover, 0 empty
  static void Psd(string file,Sheet[] L){using(var f=File.Create(file)){
    void Tag(Stream s,string t){var b=Encoding.ASCII.GetBytes(t);s.Write(b,0,b.Length);}
    var flat=new Paint.Block((long)N*N);var none=new Paint.Block((long)N*N);try{for(long i=0;i<flat.Size;i++){flat.P[i]=255;none.P[i]=0;}
     var head=new MemoryStream();var parts=new List<byte[]>();long size=0;Short(head,L.Length);(byte[],byte[])[] first=null;
     foreach(var s in L){for(int k=0;k<2;k++)Big(head,0);Big(head,N);Big(head,N);Short(head,4);var ch=new (byte[] len,byte[] data)[4];ch[0]=s.C==4?Rows(s.P+3,4):Rows(s.C==0?none.P:flat.P,1);for(int k=0;k<3;k++)ch[k+1]=s.C==0?Rows(none.P,1):s.C==1&&k>0?ch[1]:Rows(s.P+(s.C==1?0:k),s.C);if(first==null)first=ch;
      for(int k=0;k<4;k++){int n=2+ch[k].len.Length+ch[k].data.Length,odd=n&1;Short(head,k==0?-1:k-1);Big(head,(uint)(n+odd));parts.Add(new byte[]{0,1});parts.Add(ch[k].len);parts.Add(ch[k].data);if(odd>0)parts.Add(new byte[1]);size+=n+odd;}
      Tag(head,"8BIM"+(s.Mul?"mul ":"norm"));head.Write(new byte[]{255,0,(byte)(8|(s.Hide?2:0)),0},0,4);var x=new MemoryStream();Big(x,0);Big(x,0);x.WriteByte((byte)s.Name.Length);Tag(x,s.Name);while((x.Length&3)!=0)x.WriteByte(0);
      var u=new MemoryStream();Big(u,(uint)s.Name.Length);foreach(var c in s.Name)Short(u,c);while((u.Length&3)!=0)u.WriteByte(0);Tag(x,"8BIMluni");Big(x,(uint)u.Length);u.WriteTo(x);if(s.Lock){Tag(x,"8BIMlspf");Big(x,4);Big(x,2);}Big(head,(uint)x.Length);x.WriteTo(head);}
     long all=head.Length+size;int pad=(int)(all&1);Tag(f,"8BPS");Short(f,1);f.Write(new byte[6],0,6);Short(f,3);Big(f,N);Big(f,N);Short(f,8);Short(f,3);Big(f,0);Big(f,0);Big(f,(uint)(all+pad+8));Big(f,(uint)(all+pad));head.WriteTo(f);foreach(var b in parts)f.Write(b,0,b.Length);f.Write(new byte[pad],0,pad);Big(f,0);
     Short(f,1);for(int k=1;k<4;k++)f.Write(first[k].Item1,0,first[k].Item1.Length);for(int k=1;k<4;k++)f.Write(first[k].Item2,0,first[k].Item2.Length);
    }finally{flat.Dispose();none.Dispose();}}}
  // ------------------------------------------------ all of it
  static byte Cut(float v)=>v<=0?(byte)0:v>=255?(byte)255:(byte)v;
  /// folder: a new one. mesh: the finished model of the mod. sheet: the bytes of a finished sheet
  public static void Write(Paint paint,byte[] mesh,Func<string,byte[]> sheet,string folder){
   string T(string n)=>Path.Combine(folder,"Textures","KR74_"+n+".png");Directory.CreateDirectory(Path.Combine(folder,"Textures"));long n2=(long)N*N;var own=new List<Paint.Block>();Paint.Block New(long n){var b=new Paint.Block(n);for(long i=0;i<n;i++)b.P[i]=0;own.Add(b);return b;}
   void Stop(){if(paint.Stop)throw new OperationCanceledException();}
   try{
    var L=Faces(paint.Unpack("kit/faces"),mesh);Model(Path.Combine(folder,"KR74_Livery"),L);Stop();
    // weathering, start paint, fixed parts, and the three together
    Paint.Block we=New(n2),pa=New(3*n2),fi=New(4*n2),ba=New(3*n2);
    paint.Kit((y,c,g,k,r)=>{for(long x=0,o=(long)y*N;x<N;x++,o++){
      float kp=k[x]<5?0:k[x]>250?1:k[x]/255f,W=g[x],hi=(W-1.03f)*1.08f*110f/145f;hi=hi<0?0:hi>1?1:hi;hi*=1-kp;float a=kp+hi,rv=r[x]<4?0:r[x]/255f;W=W<0?0:W>1?1:W;if(kp>.5f&&W<.6f)W=.6f;we.P[o]=Cut(W*255+.5f);W=we.P[o]/255f;byte A=Cut(a*255+.5f);fi.P[4*o+3]=A;
      for(int q=0;q<3;q++){float col=(int)((q==0?132:q==1?136:139)*(1-rv)+(q==0?66:q==1?69:73)*rv+.5f),F=A==0?0:(c[3*x+q]*kp+255*hi)/a;pa.P[3*o+q]=(byte)col;fi.P[4*o+q]=Cut(F+.5f);ba.P[3*o+q]=Cut(col*W*(1-a)+F*a+.5f);}}});Stop();
    // the map
    Paint.Block gu=New(3*n2),on=New(n2),li=New(4*n2);for(long i=0;i<n2;i++){gu.P[3*i]=gu.P[3*i+1]=236;gu.P[3*i+2]=232;}Map(L,gu.P,on.P,li.P);Stop();
    using(var r=paint.Open("kit/names")){if(r.ReadInt32()!=N)throw new InvalidDataException("kit/names");var b=Paint.Packed(r);var na=New(4*n2);for(int q=0;q<4;q++)for(int y=0;y<N;y++){byte v=0;long i=q*n2+(long)y*N;for(int x=0;x<N;x++){v^=b[i+x];na.P[4*((long)y*N+x)+q]=v;}}Over(li.P,na.P,n2);}
    for(long i=0;i<n2;i++){float s=on.P[i]==0?1:Math.Max(0,Math.Min(255,150+((ba.P[3*i]*.299f+ba.P[3*i+1]*.587f+ba.P[3*i+2]*.114f)-128)*.75f))/165f;int t=li.P[4*i+3];for(int q=0;q<3;q++){float v=Math.Min(255,gu.P[3*i+q]*s);gu.P[3*i+q]=Cut((v*(255-t)+li.P[4*i+q]*t)/255f+.5f);}}Stop();
    // the files, a few at a time
    var jobs=new Queue<Action>();jobs.Enqueue(()=>Psd(Path.Combine(folder,"KR74_Livery.psd"),new[]{new Sheet{Name="Base colour",P=pa.P,C=3},new Sheet{Name="PAINT HERE",C=0},new Sheet{Name="Weathering (Multiply)",P=we.P,C=1,Mul=true,Lock=true},new Sheet{Name="Fixed parts (keep on top)",P=fi.P,C=4,Lock=true},new Sheet{Name="Guide (hide before saving)",P=li.P,C=4,Hide=true,Lock=true}}));
    jobs.Enqueue(()=>Png(T("BaseColor"),ba.P,N,3));jobs.Enqueue(()=>Png(Path.Combine(folder,"KR74_Guide.png"),gu.P,N,3));jobs.Enqueue(()=>Png(T("FixedParts"),fi.P,N,4));jobs.Enqueue(()=>Png(T("Weathering"),we.P,N,1));jobs.Enqueue(()=>Png(T("Paint"),pa.P,N,3));
    void Of(string n,Action<Paint.Block,int,int> work)=>jobs.Enqueue(()=>{var b=sheet(n);fixed(byte* p=b)using(var o=Flat(p,out int s,out int c))work(o,s,c);});
    void Grey(string n,Paint.Block o,int s,int c,int ch,bool turn){using(var g=new Paint.Block((long)s*s)){for(long i=0;i<g.Size;i++){byte v=o.P[i*c+ch];g.P[i]=turn?(byte)(255-v):v;}Png(T(n),g.P,s,1);}}
    Of("KR74_ao",(o,s,c)=>Grey("AO",o,s,c,0,false));Of("KR74_m",(o,s,c)=>{Grey("Metallic",o,s,c,0,false);Grey("Roughness",o,s,c,3,true);});
    Of("KR74_n",(o,s,c)=>{using(var g=new Paint.Block(3L*s*s)){for(long i=0;i<(long)s*s;i++){float x=o.P[2*i]/127.5f-1,y=o.P[2*i+1]/127.5f-1;g.P[3*i]=o.P[2*i];g.P[3*i+1]=o.P[2*i+1];g.P[3*i+2]=Cut((float)(Math.Sqrt(Math.Max(0,1-x*x-y*y))*.5+.5)*255+.5f);}Png(T("Normal_OpenGL"),g.P,s,3);}});
    Exception bad=null;var hands=new Thread[Math.Max(1,Math.Min(4,Environment.ProcessorCount/2))];for(int i=0;i<hands.Length;i++){hands[i]=new Thread(()=>{try{for(;;){Action a;lock(jobs){if(jobs.Count==0||bad!=null||paint.Stop)return;a=jobs.Dequeue();}a();}}catch(Exception e){bad=e;}}){IsBackground=true,Priority=ThreadPriority.BelowNormal,Name="KR-74 livery kit"};hands[i].Start();}foreach(var h in hands)h.Join();if(bad!=null)throw new Exception(bad.Message,bad);Stop();
    foreach(var (k,f) in new[]{("kit/blender","KR74_Blender.py"),("kit/readme","README.txt")}){var s=Encoding.UTF8.GetString(paint.Unpack(k));File.WriteAllText(Path.Combine(folder,f),f.EndsWith(".txt")?s.Replace("\n","\r\n"):s,new UTF8Encoding(false));}
   }finally{foreach(var b in own)b.Dispose();}}
 }
 unsafe sealed partial class Paint {
  public byte[] Unpack(string k){using(var r=Open(k))return Packed(r);}
  public delegate void KitRow(int y,byte* colour,float* strength,byte* stay,byte* radome);
  /// row by row: the bare sheet, how strong our weathering is on it (1 = the paint as it is), what no paint covers, and the radome
  public void Kit(KitRow row){
   Layer own=Ours("b"),we=Ours("kit/weather"),fx=Ours("kit/fixed"),rd=Ours("kit/radome");int n=own.N,rows=own.Rows;var pl=Where(n);var g=game["b"];
   Crew(n/rows,(k,h)=>{Block w=null,x=null,z=null;try{Band(own,k,h,ref h.A);Band(we,k,h,ref w);Band(fx,k,h,ref x);Band(rd,k,h,ref z);ushort* id=Ids(pl,k,h);float* f=(float*)Hand.Need(ref h.F,4L*n*3).P;float* s=(float*)Hand.Need(ref h.B,4L*n).P;
     for(int y=0;y<rows;y++){byte* a=h.A.P+(long)y*n*3,b=w.P+(long)y*n;ushort* i=id+(long)y*n;Row(g,i,pl.M,n,k*rows+y,3,0,1,2,0,f);
      for(int q=0;q<n;q++){float v=b[q]/110f;if(i[q]!=0){for(int c=0;c<3;c++)a[3*q+c]=Cut(f[3*q+c]);float t=(a[3*q]+a[3*q+1]+a[3*q+2])/3f/84.5f;v*=t<Low?Low:t>High?High:t;}s[q]=v;}
      row(k*rows+y,a,s,x.P+(long)y*n,z.P+(long)y*n);}}finally{w?.Dispose();x?.Dispose();z?.Dispose();}});}
 }
}
