using System;using System.Collections.Generic;
namespace KR74 {
/// The shape and the light of the KR-74's afterburner flame, worked out from a few numbers. Plain arithmetic, so the same file draws the preview outside the game.
/// Modelled on what a clean burning burner looks like: strong violet and blue light deep in the nozzle, and behind it a flame one can see through. It is a thin blue skin around hot, faintly pink gas.
/// A thin skin is bright where one looks along it, so its edges shine and its middle is nearly clear. That depends on where the eye is, so the light of every point is worked out for the camera that is about to draw.
/// Axes as in the nozzle: x across, y up, z forward, so the flame runs towards -z. All light is added to what lies behind it, nothing is covered.
public sealed class FlameShape {
 public sealed class Look {
  public float Lip=1.31f,Deep=.55f;                                  // where the nozzle ends, and how far into the engine the flame starts, metres behind and ahead of the game's nozzle point
  public float Wide=.57f,High=.265f,Long=8.5f;                       // half width and half height at the end of the nozzle, length behind it
  public float Taper=.42f,TaperHigh=.75f,Swell=.16f;                 // width and height left at the end, how much the flat flame gets rounder behind the nozzle
  public float Edge=.55f,EdgeSharp=3,EdgeFade=1.1f,EdgeLong=.8f,EdgeAt=.42f,EdgeSoft=.3f;     // the blue skin: how bright, how fast it fades, how far inside the outline its soft band sits and how wide it is
  public float Fill=.16f,FillFade=1.7f;                              // the pink gas inside
  public float First=.55f,Step=1.02f,Closer=.98f,Depth=.6f;          // the soft shock cells in it: where the first one is, the distance to the next, how that shrinks, how much darker it is between them
  public float Inner=.5f,Behind=.35f;                                // the blue haze in the nozzle, and how much is left of the flame when one looks along it from behind
  public float Wave=.035f,Speed=11;                                  // how much the skin flutters, how fast that runs backwards, metres per second
 }
 const int Rings=48,Around=56,Within=28,Discs=4,Spokes=20;
 public readonly int Count;public readonly float[] At,Light,Uv;public readonly int[] Tris;
 readonly Look k;readonly float[] still,normal,edge,fill;readonly int fillFrom,discFrom;
 static float Step01(float a,float b,float x){x=(x-a)/(b-a);x=x<0?0:x>1?1:x;return x*x*(3-2*x);}
 static float Pow(float a,float b)=>a<=0?0:(float)Math.Pow(a,b);
 static float P(double a,double p)=>(float)(Math.Sign(a)*Math.Pow(Math.Abs(a),p));
 float Share(float s)=>Math.Max(0,(s-k.Lip)/k.Long);
 float W(float s)=>s<k.Lip?k.Wide*(.8f+.2f*Step01(-k.Deep,k.Lip,s)):k.Wide*(1-(1-k.Taper)*Share(s));
 float H(float s)=>s<k.Lip?k.High*(1.05f-.05f*Step01(-k.Deep,k.Lip,s)):k.High*(1+k.Swell*Step01(0,1.6f,s-k.Lip))*(1-(1-k.TaperHigh)*Share(s));
 float Corner(float s)=>2+2.6f*(1-Step01(0,2.2f,s-k.Lip));      // rounded box in the nozzle, oval behind it
 /// 1 in a shock cell, 0 half way to the next
 float Cell(float s){float z=k.Lip+k.First,d=k.Step;while(s>z&&d>.1f){z+=d;d*=k.Closer;}float c=.5f+.5f*(float)Math.Cos(2*Math.PI*(z-s)/(d/k.Closer));return c*c;}
 public FlameShape(Look look){
  k=look;fillFrom=Rings*(Around+1);discFrom=fillFrom+Rings*(Within+1);Count=discFrom+Discs*(1+2*(Spokes+1));
  At=new float[3*Count];still=new float[3*Count];normal=new float[3*Count];Light=new float[4*Count];Uv=new float[2*Count];edge=new float[4*Count];fill=edge;var t=new List<int>();
  void Tube(int from,int round,float size,bool skin){
   for(int i=0;i<Rings;i++){float q=(float)Math.Pow(i/(Rings-1.0),1.15),s=-k.Deep+(k.Lip+k.Deep+k.Long)*q,w=W(s)*size,h=H(s)*size,p=Corner(s),x=Share(s),b=Cell(s),start=Step01(.1f,k.Lip,s),r,g,l;
    if(skin){float a=k.Edge*start*(float)Math.Exp(-k.EdgeFade*x)*Step01(1,.45f,x);r=(.05f+.25f*x)*a;g=.34f*a;l=a;}
    // the gas is violet where it leaves the nozzle and a little more pink behind it
    else{float a=k.Fill*start*(float)Math.Exp(-k.FillFade*x)*Step01(1,.35f,x)*(1-k.Depth+k.Depth*b),m=Step01(0,.3f,x);r=a*(.8f+.1f*m);g=a*.30f;l=a*(.72f-.12f*m);}
    for(int j=0;j<=round;j++){int n=from+i*(round+1)+j;double u=2*Math.PI*j/round,c=Math.Cos(u),d=Math.Sin(u);still[3*n]=w*P(c,2/p);still[3*n+1]=h*P(d,2/p);still[3*n+2]=-s;
     float nx=P(c,2-2/p)/w,ny=P(d,2-2/p)/h,v=(float)Math.Sqrt(nx*nx+ny*ny)+1e-9f;{float ux=nx*w,uy=ny*h,uv=(float)Math.Sqrt(ux*ux+uy*uy)+1e-9f;normal[3*n]=ux/uv;normal[3*n+1]=uy/uv;}edge[4*n]=r;edge[4*n+1]=g;edge[4*n+2]=l;edge[4*n+3]=Math.Min(1,x*5);{float z=j*(skin?6f:4f)/round%2;z=z>1?2-z:z;Uv[2*n]=(skin?.03f:.53f)+.44f*z;Uv[2*n+1]=s*.21f+(skin?0:.37f);}
     if(i>0&&j<round){int a=n-round-1;t.Add(a);t.Add(n);t.Add(n+1);t.Add(a);t.Add(n+1);t.Add(a+1);}}}}
  Tube(0,Around,1,true);Tube(fillFrom,Within,.84f,false);
  // the haze in the nozzle, only seen when one looks into it
  for(int i=0;i<Discs;i++){float s=-k.Deep*.5f+(k.Lip-.12f+k.Deep*.5f)*i/(Discs-1),w=W(s),h=H(s),p=Corner(s);int m=discFrom+i*(1+2*(Spokes+1));
   void Put(int n,float x,float y,float r,float g,float l){still[3*n]=x;still[3*n+1]=y;still[3*n+2]=-s;normal[3*n+2]=-1;edge[4*n]=r*k.Inner;edge[4*n+1]=g*k.Inner;edge[4*n+2]=l*k.Inner;Uv[2*n]=.75f+x*.3f;Uv[2*n+1]=y*.5f+i*.3f;}
   Put(m,0,0,.34f,.24f,1);for(int j=0;j<=Spokes;j++){double u=2*Math.PI*j/Spokes;float x=w*P(Math.Cos(u),2/p),y=h*P(Math.Sin(u),2/p);Put(m+1+j,x*.72f,y*.72f,.16f,.32f,1);Put(m+2+Spokes+j,x,y,.03f,.16f,.45f);
    if(j<Spokes){int a=m+1+j,b=a+Spokes+1;t.Add(m);t.Add(a);t.Add(a+1);t.Add(a);t.Add(b);t.Add(b+1);t.Add(a);t.Add(b+1);t.Add(a+1);}}}
  Tris=t.ToArray();
 }
 /// Moves the skin and works out the light of every point for an eye. ex, ey, ez: where it is, in the axes of the nozzle; time in seconds; longer: how long the flame is right now, 1 = all of it; bend: how far the air pushes it aside, per metre behind the nozzle squared; three numbers a point in at, four in light
 public unsafe void Paint(float ex,float ey,float ez,float time,float seed,float longer,float bright,float bendX,float bendY,float* at,float* light){
  float wave=k.Wave,run=time*k.Speed,lip=-k.Lip;
  fixed(float* p0=still,n0=normal,c0=edge){
   for(int i=0;i<Rings;i++){
    // the flutter runs backwards with the gas. It is the same for a whole ring but for two turning parts, so the sine is worked out once
    float z=p0[3*i*(Around+1)+2],s=-z-run,a1=((float)Math.Sin(s*2.3f+seed)*.5f+(float)Math.Sin(s*7.9f+seed*4))*wave,a2=((float)Math.Cos(s*1.9f+seed)*.5f+(float)Math.Sin(s*6.7f+seed*5))*wave,b1=(float)Math.Sin(s*9.7f+seed*2)*wave*.8f,b2=(float)Math.Cos(s*5.1f+seed*3)*wave*.8f;
    if(z<lip)z=lip+(z-lip)*longer;float push=z<lip?(lip-z)*(lip-z):0,ox=bendX*push,oy=bendY*push;
    for(int part=0;part<2;part++){
     int round=part==0?Around:Within,from=part==0?i*(Around+1):fillFrom+i*(Within+1);float iw=1/W(-p0[3*i*(Around+1)+2]),ih=1/H(-p0[3*i*(Around+1)+2]);float* p=p0+3*from,n=n0+3*from,c=c0+4*from,o=at+3*from,l=light+4*from;
     for(int j=0;j<=round;j++,p+=3,n+=3,c+=4,o+=3,l+=4){
      float nx=n[0],ny=n[1],r=1+c[3]*(a1*nx+a2*ny+b1*(nx*nx-ny*ny)+b2*2*nx*ny),x=p[0]*r+ox,y=p[1]*r+oy,vx=ex-x,vy=ey-y,vz=ez-z,far=1/((float)Math.Sqrt(vx*vx+vy*vy+vz*vz)+1e-6f),qx=vx*iw,qy=vy*ih,d=(qx*nx+qy*ny)/((float)Math.Sqrt(qx*qx+qy*qy)+1e-6f);if(d<0)d=-d;
      float along=vz*far;along*=along;float back=along<.6f?1:1-(1-k.Behind)*(along-.6f)*2.5f,m;
      if(part==0){float q=(d-k.EdgeAt)/(d<k.EdgeAt?k.EdgeAt*.55f:k.EdgeSoft);m=1/(1+q*q);m*=m*Math.Min(1,d*5);}else m=d*d;       // skin: how much one looks along it. Gas: how much of it lies behind this point
      m*=bright*back;o[0]=x;o[1]=y;o[2]=z;l[0]=c[0]*m;l[1]=c[1]*m;l[2]=c[2]*m;l[3]=1;}}}
   for(int q=discFrom;q<Count;q++){float* p=p0+3*q,c=c0+4*q,o=at+3*q,l=light+4*q;float vx=ex-p[0],vy=ey-p[1],vz=ez-p[2],m=vz>=0?0:vz*vz/(vx*vx+vy*vy+vz*vz)*bright;o[0]=p[0];o[1]=p[1];o[2]=p[2];l[0]=c[0]*m;l[1]=c[1]*m;l[2]=c[2]*m;l[3]=1;}}}
 /// How much of the light gets through at a place of the flame, streaks along the flow. Repeats at every edge
 public static float[] Streaks(int wide,int high){
  var a=new float[wide*high];float Hash(int x,int y,int n){uint h=(uint)(x*374761393+y*668265263+n*974634777);h=(h^(h>>13))*1274126177;return ((h^(h>>16))&65535)/65535f;}
  float Soft(float x,float y,int nx,int ny,int n){int i=(int)Math.Floor(x),j=(int)Math.Floor(y);x-=i;y-=j;x=x*x*(3-2*x);y=y*y*(3-2*y);int i1=(i+1)%nx,j1=(j+1)%ny;i%=nx;j%=ny;return (Hash(i,j,n)*(1-x)+Hash(i1,j,n)*x)*(1-y)+(Hash(i,j1,n)*(1-x)+Hash(i1,j1,n)*x)*y;}
  // left half: frayed threads for the skin, right half: soft uneven haze for the gas
  for(int y=0;y<high;y++)for(int x=0;x<wide;x++){float u=x/(float)wide,v=y/(float)high;
   float thread=.4f*Soft(u*24,v*7,24,7,1)+.35f*Soft(u*48,v*17,48,17,2)+.25f*Soft(u*64,v*41,64,41,3),haze=.6f*Soft(u*10,v*9,10,9,4)+.4f*Soft(u*24,v*15,24,15,5);
   a[y*wide+x]=u<.5f?.12f+.88f*Step01(.27f,.68f,thread):.45f+.55f*Step01(.2f,.8f,haze);}
  return a;}
 /// The picture of the burner deep in the nozzle, seen from behind: uneven fires around a dark violet middle, blue streaks towards the walls. x, y: -1 to 1
 public static void Burner(float x,float y,out float r,out float g,out float b){
  float Hash(int i,int n){uint h=(uint)(i*374761393+n*974634777);h=(h^(h>>13))*1274126177;return ((h^(h>>16))&65535)/65535f;}
  float Soft(float u,float v,int n){int i=(int)Math.Floor(u),j=(int)Math.Floor(v);u-=i;v-=j;u=u*u*(3-2*u);v=v*v*(3-2*v);float A(int p,int q)=>Hash(p*57+q*131+9000,n);return (A(i,j)*(1-u)+A(i+1,j)*u)*(1-v)+(A(i,j+1)*(1-u)+A(i+1,j+1)*u)*v;}
  x+=.09f*(Soft(x*6,y*6,21)-.5f);y+=.09f*(Soft(x*6,y*6,22)-.5f);
  float far=(float)Math.Sqrt(x*x+y*y),hot=0;
  for(int i=0;i<26;i++){bool inner=i<11;double u=2*Math.PI*((inner?i/11.0:(i-11)/15.0)+(Hash(i,1)-.5)*.07);float at=inner?.36f+.12f*Hash(i,2):.66f+.12f*Hash(i,2),dx=x-at*(float)Math.Cos(u),dy=y-at*(float)Math.Sin(u),along=(float)(dx*Math.Cos(u)+dy*Math.Sin(u)),across=(float)(dy*Math.Cos(u)-dx*Math.Sin(u)),l=(inner?.13f:.08f)*(.7f+.8f*Hash(i,3)),w=(inner?.055f:.045f)*(.7f+.8f*Hash(i,4));
   hot+=(inner?.35f+.75f*Hash(i,5):.1f+.5f*Hash(i,5))*(float)Math.Exp(-along*along/(l*l)-across*across/(w*w));}
  hot*=.55f+.9f*Soft(x*9,y*9,23);if(hot>1.2f)hot=1.2f;
  float turn=(float)Math.Atan2(y,x),haze=(1-Step01(.6f,1.1f,far))*(.65f+.7f*Soft(x*4,y*4,24)),wall=Step01(.5f,.85f,far)*(1-Step01(.9f,1.2f,far))*(.25f+.95f*Soft((turn+4)*7,far*2,25));
  r=haze*.15f+hot*.95f;g=haze*.15f+hot*.30f+wall*.2f;b=haze*.72f+hot*.25f+wall*.62f;}
}
}
