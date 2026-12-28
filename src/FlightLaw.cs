using System;
namespace KR74 {
/// The KR-74's own flight computer, arithmetic only. Nothing of the game is in this file, so the very same file also runs in the test bench (Source\Fly-by-wire).
///
/// How it works, per axis:
/// 1. The stick asks for a turning rate. Stick in the middle asks for none, so she stays where she was left.
/// 2. What the controls do right now and how the jet really turns are both known. The difference is everything else that pushes on her: lift, weight, stores, damage.
/// 3. The controls are set so that both together speed the turning up, or slow it down, just as much as fits: hard when the asked rate is far away, and early enough to stop at it, because elevators and flaps need their time.
/// Signs in here: nose up, roll to the right and nose to the right are positive, for the stick as well as for rates. Angles in rad, speeds in m/s.
public sealed class FlightLaw {
 /// Something that follows the stick: at full throw it speeds the turning up by Power (rad/s2), it needs 1/Speed seconds from the middle to full throw, and full throw is there at 1/Gain of the stick.
 public sealed class Mover {
  public double Power,At;public readonly double Gain,Speed;
  public Mover(double speed,double gain=1){Speed=speed;Gain=gain;}
  /// A surface that turns far, like the elevators, gains less and less lift the further it turns. Lift: its lift for each degree from -90 to 90 to the air. Reach: how far it turns, rad. Air: its angle to the air while it stands straight, rad
  double[] lift;double reach,slope,most;public double Air;
  public void Bend(double[] lift181,double reach){lift=lift181;this.reach=reach;slope=(Lift(.0873)-Lift(-.0873))/.1746;int k=90;while(k<180&&lift[k+1]>lift[k])k++;most=(k-90)*Math.PI/180;}
  double Lift(double a){double x=Clamp(a*180/Math.PI+90,0,179.999);int i=(int)x;return lift[i]+(lift[i+1]-lift[i])*(x-i);}
  public bool Bends=>lift!=null;
  /// how much it speeds the turning up at this place, and the places between which going further still gains something
  public double Push(double at)=>lift==null?Power*at:Power*(Lift(Air)-Lift(Air-reach*at))/(slope*reach);
  public double Low=>lift==null?-1:Clamp((Air-most)/reach,-1,1);public double High=>lift==null?1:Clamp((Air+most)/reach,-1,1);
  public void Go(double stick,double dt){double d=Clamp(stick*Gain,-1,1)-At,s=Speed*dt;At+=d>s?s:d<-s?-s:d;}
 }
 public sealed class Axis {
  /// Quick: how fast a small difference to the asked rate goes away, 1/s. Room: share of the controls' speed that the braking counts on. Smooth: seconds over which the turning is averaged. Other: what pushes on her besides the controls, rad/s2. Still: smaller corrections than this (rad/s2) are left out, so that the control does not tremble
  public readonly Mover[] Movers;public double Quick,Room=.9,Smooth=.04,Still=0,Out,Other;double last,does,turns;
  public Axis(double quick,params Mover[] m){Quick=quick;Movers=m;}
  public void Start(double rate,double stick){last=rate;turns=does=0;Out=stick;foreach(var m in Movers){m.At=Clamp(stick*m.Gain,-1,1);does+=m.Power*m.At;}}
  public double Step(double want,double rate,double dt){
   double now=0,all=0,speed=0;bool bends=false;foreach(var m in Movers){m.Go(Out,dt);now+=m.Push(m.At);all+=m.Power;speed+=m.Power*m.Speed;bends|=m.Bends;}
   if(all<1e-3){last=rate;return Out=0;}
   double k=dt/(Smooth+dt);does+=(now-does)*k;turns+=((rate-last)/dt-turns)*k;last=rate;Other=turns-does;
   double e=want-rate,a=Math.Min(Quick*Math.Abs(e),Math.Sqrt(2*Room*speed*Math.Abs(e)));double o=bends?Far(e):Stick((e<0?-a:a)-Other),still=Still/all;return Out=o>Out+still?o-still:o<Out-still?o+still:Out;}
  /// The same for movers that gain less and less. Walks from one end of the controls towards the asked rate. From the place on where they turn her the right way, it adds up how much rate would still come in while the slowest one goes back again, and stops where that is just enough
  double Far(double e){
   double s=e<0?-1:1,low=-1,high=1,slow=double.MaxValue;foreach(var m in Movers){slow=Math.Min(slow,m.Speed/m.Gain);if(m.Bends){low=Math.Max(low,m.Low);high=Math.Min(high,m.High);}}
   const int parts=64;double u=s>0?low:high,step=s*Math.Max(high-low,0)/parts,took=Math.Abs(step)/slow+1e-12,last=Turning(u)*s,coming=0;e*=s;if(last>=Quick*e)return u;
   for(int n=0;n<parts;n++){
    double turn=Turning(u+step)*s,rise=turn-last,from=Math.Max(last,0),zero=last<0&&turn>0?-last/rise:0,more=turn>0?took*(from+turn)/2*(1-zero):0,left=Room*e-coming,part=1;
    if(turn>Quick*e)part=(Quick*e-last)/rise;
    if(more>left)part=Math.Min(part,zero+(rise>1e-9?(Math.Sqrt(from*from+2*rise*left/took)-from)/rise:left/took/turn));
    if(part<1)return u+step*part;
    u+=step;last=turn;coming+=more;}
   return u;}
  /// how much quicker she would turn with the stick here and everything else as it is
  double Turning(double stick){double t=Other;foreach(var m in Movers)t+=m.Push(Clamp(m.Gain*stick,-1,1));return t;}
  /// the stick position at which all movers together give this much. They fill up one after the other, the ones with the highest gain first
  double Stick(double need){
   double s=need<0?-1:1,u=0,done=0;need*=s;
   for(int n=0;n<=Movers.Length;n++){double slope=0,next=1;foreach(var m in Movers)if(m.Gain*u<1-1e-9){slope+=m.Power*m.Gain;next=Math.Min(next,1/m.Gain);}
    if(slope<=0)return s;double to=u+(need-done)/slope;if(to<=next)return s*to;done+=slope*(next-u);u=next;if(u>=1)return s;}
   return s*u;}
 }
 public struct Now {
  /// stick as the game gives it, and the bare key: -1, 0 or 1 while a key's stick is still on its way
  public double Pitch,Roll,Yaw,PitchKey,RollKey;
  /// turning rates; speed, air density, angle of attack, angle of the air from the right, and how fast gravity alone bends her path to the right
  public double Up,Right,Nose,Speed,Density,Alpha,Beta,Fall;
  /// the game's stability assist
  public bool Assist;}
 public readonly Axis Pitch,Roll,Yaw;
 /// limits, taken over from the game's own computer on the jet: g, the speed from which all of it is there, rate with the assist off, angle of attack (degrees) from which she is held back and how much per degree
 public double G=9,Corner=160,Free=.75,Aoa=27,Soft=.05;
 /// how the stick feels. A key takes a third of a second from nothing to full and back; the computer sees the finger earlier and looks this many seconds ahead, on the way in and on the way out
 public double KeyIn=.03,KeyOut=.2,LeanOut=0;const double KeySpeed=3;
 public double RollBase=.61,RollPerSpeed=.0086,RollMost=4.2,YawRate=.3,YawBack=1.5;
 /// share of the g limit that is in force (the game lets it go below the corner speed when the assist is off), asked rates
 public double Limit=1,AskPitch,AskRoll,AskYaw;
 public FlightLaw(Axis pitch,Axis roll,Axis yaw){Pitch=pitch;Roll=roll;Yaw=yaw;yaw.Smooth=.12;yaw.Still=.02;}          // the controls are weak sideways, so the wobble of the cockpit's joints would make them tremble
 internal static double Clamp(double x,double a,double b)=>x<a?a:x>b?b:x;
 /// one stick axis with a key behind it. Only while the stick is really on its way to where the key wants it, so sticks and mice pass through as they are
 sealed class Finger{double was,seen;
  public double See(double x,double key,double dt,double before,double after){
   if((x-was)*(key-x)>0)seen=.1;else seen-=dt;was=x;if(seen<=0||key==x||key!=0&&key!=1&&key!=-1)return x;
   double d=key>x?KeySpeed:-KeySpeed,o=x+d*(x*d>=0?before:after);return x>0?Clamp(o,0,1):x<0?Clamp(o,-1,0):0;}}
 readonly Finger pull=new Finger(),lean=new Finger();
 /// from a flight that something else has steered up to now
 public void Start(in Now n,double pitch,double roll,double yaw){Pitch.Start(n.Up,pitch);Roll.Start(n.Right,roll);Yaw.Start(n.Nose,yaw);}
 public void Step(in Now n,double dt){
  double fast=n.Speed*n.Speed*n.Density/(Corner*Corner*1.225);Limit+=((n.Assist||fast>1.2?1:0)-Limit)*dt;
  double x=pull.See(n.Pitch,n.PitchKey,dt,KeyIn,KeyOut),t=x*G*9.81/Math.Max(n.Speed,.75*Corner),al=n.Alpha*180/Math.PI;
  if(fast<1){t*=Clamp(fast,.3,1);if(Math.Abs(al)>Aoa&&al*t>0)t*=1-Clamp(Math.Abs(al)-Aoa,0,10)*Soft;}
  AskPitch=x*Free+(t-x*Free)*Limit;Pitch.Step(AskPitch,n.Up,dt);
  AskRoll=lean.See(n.Roll,n.RollKey,dt,KeyIn,LeanOut)*Math.Min(RollBase+RollPerSpeed*n.Speed,RollMost);Roll.Step(AskRoll,n.Right,dt);
  // the nose goes along when she rolls at an angle of attack, follows her path when gravity bends it, and comes back to the air without swinging past it
  AskYaw=n.Yaw*YawRate+n.Right*Math.Tan(Clamp(n.Alpha,-.7,.7))+n.Fall+n.Beta*YawBack;Yaw.Step(AskYaw,n.Nose,dt);}
}
}
