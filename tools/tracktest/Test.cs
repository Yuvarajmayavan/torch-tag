// 1) the network lane between a real host and two real clients on this machine
// 2) a moving player, seen by another phone: how far the hit area is from the real body, old way against new way
using System; using System.Collections.Generic; using System.Threading; using TorchTag; using TorchTag.Net; using UnityEngine;
static class T {
 static Random R=new Random(5); static double G(){return Math.Sqrt(-2*Math.Log(1-R.NextDouble()))*Math.Cos(2*Math.PI*R.NextDouble());}
 static int fails; static void Ok(bool b,string s){Console.WriteLine((b?"  ok   ":"  FAIL ")+s); if(!b)fails++;}
 static void Net(){
  Console.WriteLine("network"); var h=new LanHost(); h.Start(0,false); var c=new LanClient[2];
  for(int i=0;i<2;i++){c[i]=new LanClient();c[i].Connect("127.0.0.1",h.Port);} Thread.Sleep(300);
  Ok(c[0].Connected&&c[1].Connected,"both clients connected");
  for(int i=0;i<2;i++){h.SetPlayer(i+1,(byte)(i+1));} c[0].StartFast(h.TokenOf(1)); c[1].StartFast(h.TokenOf(2)); Thread.Sleep(500);
  Ok(c[0].FastOk&&c[1].FastOk,"fast lane open both ways");
  Ok(c[0].Clock.Ready&&Math.Abs(c[0].Clock.Offset)<.002,"clocks agree to "+(c[0].Clock.Offset*1000).ToString("0.000")+" ms");
  int n=0;double lat=0;byte who=0;PoseData p,g=new PoseData{id=77,qw=1,px=1.5f,gun=3,flags=6};
  for(int i=0;i<120;i++){g.t=NetClock.Now;c[0].SendPose(g);Thread.Sleep(2);while(c[1].Poses.TryDequeue(out p)){n++;lat+=NetClock.Now-p.t;who=p.id;if(p.px!=1.5f||p.gun!=3)Ok(false,"pose damaged");}}
  Ok(n>=115,"client 1 -> host -> client 2: "+n+"/120 poses, "+(lat/n*1000).ToString("0.0")+" ms incl. 2 ms wait"); Ok(who==1,"sender id is the true one, not the claimed 77");
  int hn=0;while(h.Poses.TryDequeue(out p))hn++; Ok(hn>=115,"host got them too: "+hn);
  // a face (the biggest message there is) must arrive whole, both ways, while poses keep flowing
  var big=new byte[52000];for(int i=0;i<big.Length;i++)big[i]=(byte)(i*7+(i>>8)); Func<Packet,bool> same=k=>{if(k.type!=Msg.Face)return false;var r=new System.IO.BinaryReader(new System.IO.MemoryStream(k.data));r.ReadByte();int m=r.ReadInt32();if(m!=big.Length)return false;var q=r.ReadBytes(m);for(int i=0;i<m;i++)if(q[i]!=big[i])return false;return true;};
  Packet pf; h.SendAll(Wire.Make(Msg.Face,w=>{w.Write((byte)1);w.Write(big.Length);w.Write(big);})); c[1].Send(Wire.Make(Msg.Face,w=>{w.Write((byte)1);w.Write(big.Length);w.Write(big);})); for(int i=0;i<50;i++){g.t=NetClock.Now;c[0].SendPose(g);Thread.Sleep(5);} int got=0;for(int i=0;i<2;i++)while(c[i].Inbox.TryDequeue(out pf))if(same(pf))got++; bool up=false;while(h.Inbox.TryDequeue(out pf))if(same(pf))up=true; Ok(got==2&&up,"a face of 52 KB arrives whole at both clients and at the host");
  h.SendAll(Wire.Make(Msg.Bye,null)); h.Dispose(); Thread.Sleep(250); bool bye=false;Packet pk;while(c[0].Inbox.TryDequeue(out pk))if(pk.type==Msg.Bye)bye=true; Ok(bye,"goodbye still arrives when the host closes"); foreach(var x in c)x.Dispose();
  // no fast lane: must fall back to TCP
  h=new LanHost();h.Start(0,false);var d=new LanClient();d.Connect("127.0.0.1",h.Port);Thread.Sleep(200);h.SetPlayer(1,1);
  for(int i=0;i<60;i++){g.t=NetClock.Now;g.id=0;h.SendPose(g);d.SendPose(g);Thread.Sleep(10);} Thread.Sleep(100);
  int a=0,b=0;while(d.Inbox.TryDequeue(out pk))if(pk.type==Msg.Pose&&PoseData.Get(pk.data,0,pk.data.Length,out p))a++;while(h.Inbox.TryDequeue(out pk))if(pk.type==Msg.Pose)b++;
  Ok(a>=9&&a<=20&&b>=9&&b<=20,"without UDP: poses over TCP, limited to ~20/s ("+a+" and "+b+" in 0.6 s)"); d.Dispose();h.Dispose(); }

 class Snap{public double t;public Vector3 p;}
 // walk: 0 stand, 1 walk 1.2 m/s, 2 fast strafe 2.2 m/s with sharp turns
 static Vector3 Path(int walk,double t){ double v=walk==0?0:walk==1?1.2:2.2, w=walk==2?3.2:3.0; double T=2*w/v; if(walk==0)return new Vector3(0,1.45f,4.5f);
  double u=(t%T)/T; double x=u<.5?u*2*w-w/2:w*1.5-u*2*w; x=0; double s=0; // triangle wave smoothed (a person needs ~0.25 s to turn round)
  for(int i=-6;i<=6;i++){double tt=t+i*.02;double uu=((tt%T)+T)%T/T;s+=uu<.5?uu*2*w-w/2:w*1.5-uu*2*w;} x=s/13;
  return new Vector3((float)x,1.45f+.02f*(float)Math.Sin(t*11),4.5f+.6f*(float)Math.Sin(t*.7)); }
 // lone: two players only, so one person in the picture must be the opponent (Mp.Lone), however far the maps are apart
 static void Sim(int walk,bool eyes,double yawErr,double shift,string name,bool lone=false,double seePart=1){ int miss=0;
  double camFps=30, wifi=.006, jit=.012, loss=.03; // Wi-Fi: 6 ms + up to 12 ms jitter each hop, 3 % lost
  var tr=new PlayerTrack(); var al=new AlignFilter(); var oldBuf=new List<Snap>(); var inflight=new List<KeyValuePair<double,Snap>>(); var oldFly=new List<KeyValuePair<double,Snap>>();
  double nextPose=0,nextOld=0,nextDet=0; int shots=0,oh=0,nh=0,lh=0; var oe=new List<double>();var ne=new List<double>(); var pend=new List<object[]>(); var det=new List<object[]>();
  Func<Vector3,Vector3> err=v=>{float c=(float)Math.Cos(yawErr),s=(float)Math.Sin(yawErr);return new Vector3(v.x*c+v.z*s+(float)shift,v.y,-v.x*s+v.z*c);};
  double lastArr=0;
  for(double t=0;t<60;t+=1/60.0){
   while(nextPose<=t){ // the target's phone: its camera picture is 45 ms old when its pose is known
     double tp=nextPose; double cap=tp-.045; var f=new Vector3(0,0,-1); var truth=Path(walk,cap); var s=new Snap{t=cap,p=err(truth+f*.30f)+new Vector3((float)G()*.004f,0,(float)G()*.004f)}; // phone 30 cm in front of the head
     if(R.NextDouble()>loss)inflight.Add(new KeyValuePair<double,Snap>(tp+wifi+R.NextDouble()*jit,s));
     nextPose+=1/camFps; }
   while(nextOld<=t){ var truth=Path(walk,nextOld-.045); double arr=nextOld+wifi+R.NextDouble()*jit+(R.NextDouble()<loss?.2:0); arr=Math.Max(arr,lastArr); lastArr=arr; // TCP: a lost packet holds the rest back
     oldFly.Add(new KeyValuePair<double,Snap>(arr,new Snap{p=err(truth+new Vector3(0,0,-.30f))})); nextOld+=.05; }
   for(int i=0;i<inflight.Count;i++)if(inflight[i].Key<=t){var s=inflight[i].Value;tr.Push(s.t,s.p,Quaternion.Yaw(Math.PI+yawErr),0);inflight.RemoveAt(i--);}
   for(int i=0;i<oldFly.Count;i++)if(oldFly[i].Key<=t){oldFly[i].Value.t=t;oldBuf.Add(oldFly[i].Value);oldFly.RemoveAt(i--);}
   double shown=Math.Floor((t-.045)*camFps)/camFps; // the picture on the shooter's screen
   var real=Path(walk,shown); var eye=new Vector3(0,1.5f,0);
   if(eyes&&t>nextDet&&walk>=0&&R.NextDouble()<=seePart){ det.Add(new object[]{t+.05,shown,(real+new Vector3((float)G()*.04f,0,0)-eye).normalized}); nextDet=t+.07; }
   for(int i=0;i<det.Count;i++)if((double)det[i][0]<=t){double dt=(double)det[i][1];Vector3 pp;Quaternion qq;float fy;if(tr.Sample(dt+al.Lag,out pp,out qq,out fy)){var dr=(Vector3)det[i][2];float sg;float gap=Math.Abs(al.Gap(pp,qq,tr.VelAt(dt+al.Lag),eye,dr,out sg));bool fits=gap/Math.Min(1.2f,Math.Max(.22f,3*sg))<=1;if(fits&&al.See(dt,pp,qq,tr.VelAt(dt+al.Lag),eye,dr))miss=0;else if(lone&&++miss>=5&&miss%5==0){al.Widen();al.See(dt,pp,qq,tr.VelAt(dt+al.Lag),eye,dr);}}det.RemoveAt(i--);}
   if(t<8)continue; // let it settle like the countdown does
   // old: 100 ms before now, by arrival time
   double ot=t-.1; Vector3 o=Vector3.zero;bool have=false; for(int i=oldBuf.Count-1;i>0;i--)if(oldBuf[i-1].t<=ot){float k=(float)Math.Min(1,(ot-oldBuf[i-1].t)/Math.Max(1e-4,oldBuf[i].t-oldBuf[i-1].t));o=Vector3.Lerp(oldBuf[i-1].p,oldBuf[i].p,k);have=true;break;}
   if(!have)continue; o=o-new Vector3((float)Math.Sin(Math.PI+yawErr),0,(float)Math.Cos(Math.PI+yawErr))*.24f; oe.Add(Math.Abs(o.x-real.x));
   Vector3 p;Quaternion q;float fl;tr.Sample(shown+al.Lag,out p,out q,out fl); var body=al.Apply(p,q,fl); ne.Add(Math.Abs(body.head.x-real.x));
   if(R.NextDouble()<.12){ // a shot at the chest, hand shake 0.5 degrees
     shots++; var aim=real+new Vector3((float)(G()*.04),-.35f+(float)G()*.04f,0); var d=(aim-eye).normalized; Zone z;float ds,ms;
     if(new Body{head=o+new Vector3(0,.04f,0),floorY=0}.Hit(eye,d,0,out z,out ds,out ms))oh++;
     if(body.Hit(eye,d,0,out z,out ds,out ms)){nh++;lh++;} else pend.Add(new object[]{shown,eye,d}); }
   for(int i=0;i<pend.Count;i++)if(tr.Newest>=(double)pend[i][0]+al.Lag){tr.Sample((double)pend[i][0]+al.Lag,out p,out q,out fl);Zone z;float ds,ms;if(al.Apply(p,q,fl).Hit((Vector3)pend[i][1],(Vector3)pend[i][2],0,out z,out ds,out ms))lh++;pend.RemoveAt(i--);}
  }
  oe.Sort();ne.Sort(); Func<List<double>,double,string> P=(l,k)=>(l[(int)(l.Count*k)]*100).ToString("0").PadLeft(3);
  Console.WriteLine("  "+name.PadRight(44)+" gap old "+P(oe,.5)+"/"+P(oe,.95)+" cm  new "+P(ne,.5)+"/"+P(ne,.95)+" cm   body shots that count: old "+(100*oh/shots)+"%  new "+(100*nh/shots)+"%  +late check "+(100*lh/shots)+"%");
  if(eyes||yawErr==0)Ok(100*lh/shots>=93,name);
 }
 static int Main(){ Net(); Console.WriteLine("hit area (gap = middle / worst 5 %), 4.5 m away, 30 fps cameras, no aim help");
  foreach(var e in new[]{false,true}){ double y=e?.05:0,s=e?.12:0; string tag=e?", maps 3 deg + 12 cm off":", maps lined up";
   for(int w=0;w<3;w++) Sim(w,e,y,s,new[]{"standing","walking","fast strafe"}[w]+tag+(e?", camera lock":"")); }
  Sim(1,false,.05,.12,"walking, maps off, camera lock OFF");
  Sim(1,true,.21,.6,"walking, maps 12 deg + 60 cm off, one rival",true); Sim(2,true,.21,.6,"fast strafe, maps 12 deg + 60 cm off, one rival",true); Sim(2,true,.35,1.5,"fast strafe, maps 20 deg + 1.5 m off, one rival",true); Sim(2,true,.05,.12,"fast strafe, person found in 1 of 4 pictures",false,.25);
  // a stranger 1.5 m beside the player must not pull the hit area away
  var a=new AlignFilter();int taken=0;for(int i=0;i<60;i++)if(a.See(i*.07,new Vector3(0,1.4f,4),Quaternion.Yaw(Math.PI),Vector3.zero,new Vector3(0,1.5f,0),new Vector3(1.5f,1.4f,4.2f)))taken++;
  Ok(taken==0,"someone else 1.5 m away is refused"); 
  // which cores are the fast ones: 4+4 (Dimensity 7300), 3+4+1 (Snapdragon 8 Gen 2), 6+2 (Snapdragon 695), all the same, nothing readable
  ulong mk;int nf; mk=Cores.Faster(new long[]{338,338,338,338,1024,1024,1024,1024,-1,-1},out nf); Ok(mk==0xF0&&nf==4,"4 slow + 4 fast cores: the fast ones"); mk=Cores.Faster(new long[]{2016000,2016000,2016000,2803200,2803200,2803200,2803200,3187200,-1},out nf); Ok(mk==0xF8&&nf==5,"3 + 4 + 1 cores: the upper five"); mk=Cores.Faster(new long[]{1,1,1,1,1,1,2,2},out nf); Ok(nf==2,"6 + 2 cores: only two fast ones, they stay with the game"); mk=Cores.Faster(new long[]{5,5,5,5},out nf); Ok(mk==0&&nf==0,"all the same: nothing to choose"); mk=Cores.Faster(new long[]{-1,-1},out nf); Ok(mk==0,"nothing readable: nothing chosen");
  Console.WriteLine(fails==0?"ALL OK":fails+" FAILED"); return fails; } }
