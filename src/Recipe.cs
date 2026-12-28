using System;using System.Collections.Generic;using System.IO;using System.IO.Compression;using System.Linq;using System.Text;
namespace KR74 {
 /// Builds the KR-74's meshes from the KR-67 of the installed game. The recipe names a point of the game's mesh by its number and says how far ours is from it. It holds no point and no triangle of the game itself.
 /// Knows nothing of Unity, so that it can be tested alone. The layout is written down in Release/Source/recipe_mesh.py
 static class Recipe {
  /// a mesh of the game as the graphics card has it, numbers as raw 32 bit patterns
  public sealed class Body{public string Name;public int Points;public int[] V,N,UV,T;
   /// first point with the same place and the same spot on the sheet
   public int[] First(){var d=new Dictionary<(int,int,int,int,int),int>(Points);var o=new int[Points];for(int i=0;i<Points;i++){var k=(V[3*i],V[3*i+1],V[3*i+2],UV[2*i],UV[2*i+1]);if(!d.TryGetValue(k,out o[i])){d[k]=i;o[i]=i;}}return o;}
   public uint Sum(){ulong s=0;long i=0;void Add(int[] a){foreach(var w in a){ulong k=((ulong)i*2654435761UL+1UL)&0xffffffffUL|1UL;s=unchecked(s+(ulong)(uint)w*k);i++;}}Add(V);Add(UV);Add(T);return (uint)(s^(s>>32));}}
  /// the installed game has another KR-67 than the one this mod was made for
  public sealed class Changed:Exception{public Changed(string m):base(m){}}
  sealed class In{public byte[] B;public int P;
   public int I(){int v=BitConverter.ToInt32(B,P);P+=4;return v;}public int S(){int v=BitConverter.ToUInt16(B,P);P+=2;return v;}public int U(){return B[P++];}
   public string T(){int n=S();var s=Encoding.UTF8.GetString(B,P,n);P+=n;return s;}
   /// long lists lie byte by byte: first all lowest bytes, then the next ones
   public int[] Ints(int n){var o=new int[n];int a=P,b=P+n,c=b+n,d=c+n;for(int i=0;i<n;i++)o[i]=B[a+i]|B[b+i]<<8|B[c+i]<<16|B[d+i]<<24;P+=4*n;return o;}
   /// running differences, small numbers first
   public int[] Zig(int n){var o=Ints(n);int s=0;for(int i=0;i<n;i++){uint z=(uint)o[i];s=unchecked(s+((int)(z>>1)^-(int)(z&1)));o[i]=s;}return o;}}
  static readonly int[][] Turn={new[]{0,1,2},new[]{1,2,0},new[]{2,0,1},new[]{0,2,1},new[]{2,1,0},new[]{1,0,2}};
  /// the names of the game's meshes that are needed
  public static byte[] Open(byte[] file){if(file.Length<12||file[0]!='K'||file[1]!='R'||file[2]!='7'||file[3]!='R'||BitConverter.ToInt32(file,4)!=1)throw new InvalidDataException("KR74.recipe is not readable");var o=new byte[BitConverter.ToInt32(file,8)];using(var d=new DeflateStream(new MemoryStream(file,12,file.Length-12),CompressionMode.Decompress))for(int n=0;n<o.Length;){int q=d.Read(o,n,o.Length-n);if(q<=0)throw new EndOfStreamException("KR74.recipe is cut off");n+=q;}return o;}
  /// the finished mesh file, byte for byte the one of the finished build. game: the meshes that carry a name, the first one that fits is taken
  public static byte[] Cook(byte[] file,Func<string,IEnumerable<Body>> game){
   var r=new In{B=Open(file)};int ng=r.S();var G=new Body[ng];var F=new int[ng][];var miss=new List<string>();
   for(int i=0;i<ng;i++){r.T();var name=r.T();int nv=r.I(),nt=r.I();uint sum=(uint)r.I();G[i]=game(name).FirstOrDefault(g=>g!=null&&g.Points==nv&&g.T.Length==3*nt&&g.Sum()==sum);if(G[i]==null)miss.Add(name);}
   if(miss.Count>0)throw new Changed($"{miss.Count} of {ng} parts of the KR-67 are not the ones this version was made for ({string.Join(", ",miss.GetRange(0,Math.Min(5,miss.Count)))})");
   var ms=new MemoryStream(12000000);var w=new BinaryWriter(ms);int count=r.S();w.Write(new[]{'K','R','7','4'});w.Write(count);
   for(;count>0;count--){
    var name=r.T();int nv=r.I();bool two=r.U()!=0;int ns=r.U(),src=r.S(),nt=0;var tris=new int[ns];for(int i=0;i<ns;i++)nt+=tris[i]=r.I();var g=src>0?G[src-1]:null;int[] gi=null;if(g!=null){gi=r.Zig(nv);for(int i=0;i<nv;i++)gi[i]--;}
    var e=Encoding.UTF8.GetBytes(name);w.Write((ushort)e.Length);w.Write(e);w.Write(nv);w.Write((byte)(two?1:0));w.Write(ns);
    void List(int c,int[] a){var z=r.Ints(nv*c);for(int i=0;i<nv;i++)for(int k=0;k<c;k++){int v=z[k*nv+i];if(a!=null&&gi[i]>=0)v=unchecked(v+a[gi[i]*c+k]);w.Write(v);}}
    List(3,g?.V);List(3,g?.N);List(2,g?.UV);for(int i=0;i<nv;i++)for(int k=0;k<4;k++)w.Write(r.B[r.P+k*nv+i]);r.P+=4*nv;if(two)List(2,null);
    int[] T;if(g==null)T=r.Zig(3*nt);
    else{
     var tb=r.Zig(nt);int nh=0;for(int i=0;i<nt;i++)if(tb[i]>0)nh++;int per=r.P;r.P+=nh;var rank=r.Ints(3*nh);var own=r.Zig(3*(nt-nh));var ca=F[src-1]??(F[src-1]=g.First());
     // our points that stand on the same point of the game, in their order
     var at=new int[g.Points+1];for(int i=0;i<nv;i++)if(gi[i]>=0)at[ca[gi[i]]+1]++;for(int i=0;i<g.Points;i++)at[i+1]+=at[i];var put=(int[])at.Clone();var L=new int[at[g.Points]];for(int i=0;i<nv;i++)if(gi[i]>=0)L[put[ca[gi[i]]]++]=i;
     T=new int[3*nt];for(int i=0,h=0,o=0;i<nt;i++){if(tb[i]>0){var p=Turn[r.B[per+h]];for(int k=0;k<3;k++)T[3*i+k]=L[at[ca[g.T[3*(tb[i]-1)+p[k]]]]+rank[k*nh+h]];h++;}else{T[3*i]=own[o++];T[3*i+1]=own[o++];T[3*i+2]=own[o++];}}}
    for(int s=0,i=0;s<ns;s++){w.Write(3*tris[s]);for(int k=0;k<3*tris[s];k++)w.Write(T[i++]);}}
   if(r.P!=r.B.Length)throw new InvalidDataException("KR74.recipe does not end where it should");w.Flush();return ms.ToArray();}
 }
}
