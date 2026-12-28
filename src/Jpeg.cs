using System;using System.IO;
namespace KR74 {
 /// Reads the small pictures of our own paint layers: ordinary JPEG, one or three channels, no thinned out colours, no progressive ones. Works on any thread, one object per thread.
 unsafe sealed class Jpeg {
  sealed class Tree{public readonly ushort[] quick=new ushort[512];public readonly int[] top=new int[18],at=new int[17];public readonly byte[] val=new byte[256];}
  static readonly byte[] Zig={0,1,8,16,9,2,3,10,17,24,32,25,18,11,4,5,12,19,26,33,40,48,41,34,27,20,13,6,7,14,21,28,35,42,49,56,57,50,43,36,29,22,15,23,30,37,44,51,58,59,52,45,38,31,39,46,53,60,61,54,47,55,62,63};
  static readonly double[] Aan={1,1.387039845,1.306562965,1.175875602,1,.785694958,.541196100,.275899379};
  readonly float[][] quant={new float[64],new float[64],new float[64],new float[64]};readonly Tree[] dc={new Tree(),new Tree(),new Tree(),new Tree()},ac={new Tree(),new Tree(),new Tree(),new Tree()};
  readonly int[] id=new int[3],tq=new int[3],td=new int[3],ta=new int[3],last=new int[3];readonly float[] f=new float[64];float[] line=new float[0];
  public int W,H,N;
  byte[] b;int p,end;ulong bits;int have;
  int Word(){int v=b[p]<<8|b[p+1];p+=2;return v;}
  void Fill(){while(have<=48){int v=p<end?b[p]:0;if(p<end){p++;if(v==0xff){if(p<end&&b[p]==0)p++;else{p--;v=0;end=p;}}}bits|=(ulong)v<<(56-have);have+=8;}}
  int Sign(Tree t){if(have<16)Fill();int q=t.quick[bits>>55];if(q!=0){int n=q>>8;bits<<=n;have-=n;return q&255;}
   int c=(int)(bits>>48);for(int n=10;n<=16;n++){int v=c>>(16-n);if(v<t.top[n]){bits<<=n;have-=n;return t.val[t.at[n]+v];}}throw new InvalidDataException("damaged picture");}
  int Get(int n){if(have<n)Fill();int v=(int)(bits>>(64-n));bits<<=n;have-=n;return v<1<<(n-1)?v-(1<<n)+1:v;}
  /// b[at .. at+len) -> rows of W*N bytes, stride bytes apart, top row first
  public void Read(byte[] data,int at,int len,byte* to,int stride){
   b=data;p=at;end=at+len;if(Word()!=0xffd8)throw new InvalidDataException("not a picture");
   for(;;){int m=Word();if(m>>8!=0xff)throw new InvalidDataException("damaged picture");int next=p+(b[p]<<8|b[p+1]);p+=2;
    if(m==0xffdb)while(p<next){int t=b[p++];bool wide=t>>4!=0;var q=quant[t&3];for(int i=0;i<64;i++){int v=wide?Word():b[p++],z=Zig[i];q[z]=(float)(v*Aan[z>>3]*Aan[z&7]/8);}}
    else if(m==0xffc4)while(p<next){int t=b[p++];var h=(t>>4==0?dc:ac)[t&3];int c=0,k=0;int s=p;p+=16;Array.Clear(h.quick,0,512);
      for(int n=1;n<=16;n++){int cnt=b[s+n-1];h.at[n]=k-c;for(int i=0;i<cnt;i++,k++,c++){h.val[k]=b[p++];if(n<=9){int lo=c<<(9-n);for(int j=0;j<1<<(9-n);j++)h.quick[lo+j]=(ushort)(n<<8|h.val[k]);}}h.top[n]=cnt>0||c>0?c:0;c<<=1;}}
    else if(m==0xffc0||m==0xffc1){if(b[p]!=8)throw new InvalidDataException("only 8 bit");H=b[p+1]<<8|b[p+2];W=b[p+3]<<8|b[p+4];N=b[p+5];if(N!=1&&N!=3)throw new InvalidDataException("channels");for(int i=0;i<N;i++){id[i]=b[p+6+3*i];if(N>1&&b[p+7+3*i]!=0x11)throw new InvalidDataException("thinned out colours");tq[i]=b[p+8+3*i]&3;}}
    else if(m==0xffda){int n=b[p];if(n!=N)throw new InvalidDataException("channels in turn");for(int i=0;i<n;i++)for(int j=0;j<N;j++)if(id[j]==b[p+1+2*i]){td[j]=b[p+2+2*i]>>4;ta[j]=b[p+2+2*i]&15;}p=next;break;}
    else if(m>=0xffc2&&m<=0xffcf)throw new InvalidDataException("not an ordinary JPEG");
    p=next;}
   bits=0;have=0;last[0]=last[1]=last[2]=0;int bw=(W+7)/8,bh=(H+7)/8,lw=bw*8;if(line.Length<lw*8*N)line=new float[lw*8*N];
   fixed(float* L=line,F=f)for(int y=0;y<bh;y++){
    for(int x=0;x<bw;x++)for(int c=0;c<N;c++)Block(c,F,L+(lw*8*c)+x*8,lw);
    int rows=Math.Min(8,H-y*8);
    for(int r=0;r<rows;r++){byte* o=to+(long)(y*8+r)*stride;float* a=L+r*lw;
     if(N==1)for(int x=0;x<W;x++)o[x]=B(a[x]);
     else{float* u=a+lw*8,v=u+lw*8;for(int x=0;x<W;x++,o+=3){float l=a[x],cb=u[x]-128f,cr=v[x]-128f;o[0]=B(l+1.402f*cr);o[1]=B(l-.344136f*cb-.714136f*cr);o[2]=B(l+1.772f*cb);}}}}
  }
  static byte B(float v){int i=(int)(v+.5f);return i<0||v<0?(byte)0:i>255?(byte)255:(byte)i;}
  void Block(int c,float* F,float* o,int lw){
   var q=quant[tq[c]];int s=Sign(dc[td[c]]);if(s>0)last[c]+=Get(s);
   var A=ac[ta[c]];int k=1,far=0;bool clean=true;
   for(;k<64;k++){int rs=Sign(A),r=rs>>4;s=rs&15;if(s==0){if(r<15)break;k+=15;continue;}k+=r;if(k>63)throw new InvalidDataException("damaged picture");if(clean){for(int i=0;i<64;i++)F[i]=0;clean=false;}int z=Zig[k];F[z]=Get(s)*q[z];far|=z;}
   if(clean){float d=last[c]*q[0]+128f;for(int y=0;y<8;y++,o+=lw)for(int x=0;x<8;x++)o[x]=d;return;}
   F[0]=last[c]*q[0];
   for(int x=0;x<8;x++){float* a=F+x;
    if(a[8]==0&&a[16]==0&&a[24]==0&&a[32]==0&&a[40]==0&&a[48]==0&&a[56]==0){float d=a[0];a[8]=a[16]=a[24]=a[32]=a[40]=a[48]=a[56]=d;continue;}
    One(a,8);}
   for(int y=0;y<8;y++,o+=lw){float* a=F+8*y;One(a,1);for(int x=0;x<8;x++)o[x]=a[x]+128f;}}
  /// the turn back from waves to steps, eight values (Arai, Agui, Nakajima)
  static void One(float* a,int s){
   float t0=a[0],t1=a[2*s],t2=a[4*s],t3=a[6*s],t10=t0+t2,t11=t0-t2,t13=t1+t3,t12=(t1-t3)*1.414213562f-t13;t0=t10+t13;t3=t10-t13;t1=t11+t12;t2=t11-t12;
   float t4=a[s],t5=a[3*s],t6=a[5*s],t7=a[7*s],z13=t6+t5,z10=t6-t5,z11=t4+t7,z12=t4-t7;t7=z11+z13;t11=(z11-z13)*1.414213562f;float z5=(z10+z12)*1.847759065f;t10=z5-z12*1.082392200f;t12=z5-z10*2.613125930f;t6=t12-t7;t5=t11-t6;t4=t10-t5;
   a[0]=t0+t7;a[7*s]=t0-t7;a[s]=t1+t6;a[6*s]=t1-t6;a[2*s]=t2+t5;a[5*s]=t2-t5;a[3*s]=t3+t4;a[4*s]=t3-t4;}
 }
}
