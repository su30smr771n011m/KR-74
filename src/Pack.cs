using System;
namespace KR74 {
 /// Packs pictures into the blocks a graphics card reads (DXT1, DXT5, BC5). All pictures come with the top row first, the card wants the bottom row first.
 static unsafe class Pack {
  static readonly byte[] one5=new byte[512],one6=new byte[512];          // best pair of end colours for a single value, reached with 2/3 of the first and 1/3 of the second
  static int X5(int v)=>v<<3|v>>2;static int X6(int v)=>v<<2|v>>4;
  static Pack(){for(int t=0;t<2;t++)for(int v=0;v<256;v++){var o=t==0?one5:one6;int n=t==0?32:64,best=1<<30;for(int a=0;a<n;a++)for(int b=0;b<n;b++){int A=t==0?X5(a):X6(a),B=t==0?X5(b):X6(b),e=Math.Abs((2*A+B)/3-v)*100+Math.Abs(A-B)*3;if(e<best){best=e;o[2*v]=(byte)a;o[2*v+1]=(byte)b;}}}}
  static int Q5(float v){int i=(int)(v*(31f/255f)+.5f);return i<0?0:i>31?31:i;}static int Q6(float v){int i=(int)(v*(63f/255f)+.5f);return i<0?0:i>63?63:i;}
  static ushort To565(float r,float g,float b)=>(ushort)(Q5(r)<<11|Q6(g)<<5|Q5(b));
  /// nearest of the four colours for every pixel, returns the squared error
  static int Match(int* p,ushort c0,ushort c1,out uint ix){
   int r0=X5(c0>>11),g0=X6(c0>>5&63),b0=X5(c0&31),r1=X5(c1>>11),g1=X6(c1>>5&63),b1=X5(c1&31),r2=(2*r0+r1)/3,g2=(2*g0+g1)/3,b2=(2*b0+b1)/3,r3=(r0+2*r1)/3,g3=(g0+2*g1)/3,b3=(b0+2*b1)/3,sum=0;uint o=0;
   for(int i=0;i<16;i++,p+=3){int r=p[0],g=p[1],b=p[2],d,e,k=0;d=r-r0;e=d*d;d=g-g0;e+=d*d;d=b-b0;e+=d*d;int f;
    d=r-r1;f=d*d;d=g-g1;f+=d*d;d=b-b1;f+=d*d;if(f<e){e=f;k=1;}d=r-r2;f=d*d;d=g-g2;f+=d*d;d=b-b2;f+=d*d;if(f<e){e=f;k=2;}d=r-r3;f=d*d;d=g-g3;f+=d*d;d=b-b3;f+=d*d;if(f<e){e=f;k=3;}
    sum+=e;o|=(uint)k<<2*i;}
   ix=o;return sum;}
  /// p: 16 pixels, red green blue
  public static ulong Colour(int* p){
   int r0=255,g0=255,b0=255,r1=0,g1=0,b1=0,rs=0,gs=0,bs=0;for(int i=0;i<48;i+=3){int r=p[i],g=p[i+1],b=p[i+2];if(r<r0)r0=r;if(r>r1)r1=r;if(g<g0)g0=g;if(g>g1)g1=g;if(b<b0)b0=b;if(b>b1)b1=b;rs+=r;gs+=g;bs+=b;}
   if(r0==r1&&g0==g1&&b0==b1){int a=one5[2*r0]<<11|one6[2*g0]<<5|one5[2*b0],c=one5[2*r0+1]<<11|one6[2*g0+1]<<5|one5[2*b0+1];if(a==c)return (ulong)(uint)(a|c<<16);return a>c?(uint)(a|c<<16)|0xaaaaaaaaUL<<32:(uint)(c|a<<16)|0xffffffffUL<<32;}
   float mr=rs/16f,mg=gs/16f,mb=bs/16f,xx=0,xy=0,xz=0,yy=0,yz=0,zz=0;for(int i=0;i<48;i+=3){float r=p[i]-mr,g=p[i+1]-mg,b=p[i+2]-mb;xx+=r*r;xy+=r*g;xz+=r*b;yy+=g*g;yz+=g*b;zz+=b*b;}
   float vr=r1-r0,vg=g1-g0,vb=b1-b0;if(xy<0&&xx>yy)vg=-vg;if(xz<0&&xx>zz)vb=-vb;for(int k=0;k<4;k++){float r=vr*xx+vg*xy+vb*xz,g=vr*xy+vg*yy+vb*yz,b=vr*xz+vg*yz+vb*zz,m=Math.Max(Math.Abs(r),Math.Max(Math.Abs(g),Math.Abs(b)));if(m<1e-6f)break;vr=r/m;vg=g/m;vb=b/m;}
   float lo=1e9f,hi=-1e9f;float n=vr*vr+vg*vg+vb*vb;if(n<1e-9f){vr=vg=vb=1;n=3;}for(int i=0;i<48;i+=3){float d=((p[i]-mr)*vr+(p[i+1]-mg)*vg+(p[i+2]-mb)*vb)/n;if(d<lo)lo=d;if(d>hi)hi=d;}
   float inset=(hi-lo)/32f;hi-=inset;lo+=inset;ushort c0=To565(mr+vr*hi,mg+vg*hi,mb+vb*hi),c1=To565(mr+vr*lo,mg+vg*lo,mb+vb*lo);uint ix;int e=Match(p,c0,c1,out ix);
   for(int t=0;t<3&&e>0;t++){                       // end colours that fit the chosen steps best
    float aa=0,bb=0,ab=0,ar=0,ag=0,ab_=0,br=0,bg=0,bb_=0;for(int i=0;i<16;i++){int k=(int)(ix>>2*i&3);float w=k==0?1f:k==1?0f:k==2?2f/3f:1f/3f,q=1f-w;aa+=w*w;bb+=q*q;ab+=w*q;float r=p[3*i],g=p[3*i+1],b=p[3*i+2];ar+=w*r;ag+=w*g;ab_+=w*b;br+=q*r;bg+=q*g;bb_+=q*b;}
    float det=aa*bb-ab*ab;ushort d0,d1;if(Math.Abs(det)<1e-6f)break;det=1f/det;d0=To565((ar*bb-br*ab)*det,(ag*bb-bg*ab)*det,(ab_*bb-bb_*ab)*det);d1=To565((br*aa-ar*ab)*det,(bg*aa-ag*ab)*det,(bb_*aa-ab_*ab)*det);
    if(d0==c0&&d1==c1)break;uint jx;int f=Match(p,d0,d1,out jx);if(f>=e)break;e=f;c0=d0;c1=d1;ix=jx;}
   if(c0==c1)return (uint)(c0|c1<<16);if(c0<c1){ushort t=c0;c0=c1;c1=t;ix^=0x55555555;}
   return (uint)(c0|c1<<16)|(ulong)ix<<32;}
  /// one channel, eight steps. Where the flat value (128 of a relief) is in the block, one step meets it exactly
  public static ulong Single(int* p,bool relief){
   int lo=255,hi=0,flat=0;for(int i=0;i<16;i++){int v=p[i];if(v<lo)lo=v;if(v>hi)hi=v;if(v>=127&&v<=129)flat++;}
   float r0=hi,r1=lo;
   if(relief&&flat>=3){float cost=1e9f;float u=Math.Max(hi-128,0),d=Math.Max(128-lo,0);
    for(int t=0;t<8;t++){float a,b;if(t==0){if(hi>129)continue;a=128;b=Math.Min(lo,128);}else if(t==7){if(lo<127)continue;a=Math.Max(hi,128);b=128;}
     else{float s=Math.Max(Math.Max(u/t,d/(7-t)),1f);a=(float)Math.Ceiling(s*t)+128;float s2=(a-128)/t;b=(float)Math.Round(128-s2*(7-t));if(a>255||b<0)continue;}
     float q=Math.Max(a-b,.001f);if(q<cost){cost=q;r0=a;r1=b;}}}
   int A=(int)r0,B=(int)r1;if(A<=B)return (ulong)(uint)(A|B<<8);ulong o=(uint)(A|B<<8);float k=7f/(A-B);
   for(int i=0;i<16;i++){int t=(int)((A-p[i])*k+.5f);if(t<0)t=0;else if(t>7)t=7;o|=(ulong)(t==0?0:t==7?1:t+1)<<(16+3*i);}
   return o;}
 }
}
