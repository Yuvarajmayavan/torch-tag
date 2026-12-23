// The phone turns about like in a fight; for 40 seconds ARCore is gone. How far is the kept view off? For every way a sensor can lie
using System; using TorchTag; using UnityEngine;
static class Turn { static Random R=new Random(3); static double G(){return Math.Sqrt(-2*Math.Log(1-R.NextDouble()))*Math.Cos(2*Math.PI*R.NextDouble());}
 static Quaternion Ax(double x,double y,double z,double deg){double h=deg*Math.PI/360,s=Math.Sin(h);return new Quaternion((float)(x*s),(float)(y*s),(float)(z*s),(float)Math.Cos(h));}
 static Quaternion View(double t){ double yaw=60*Math.Sin(t*.9)+35*Math.Sin(t*2.3+1)+t*4,pitch=12*Math.Sin(t*1.7)+8*Math.Sin(t*3.1),roll=5*Math.Sin(t*1.1); return Ax(0,1,0,yaw)*Ax(1,0,0,pitch)*Ax(0,0,1,roll); }
 static int Main(){ int bad=0; foreach(double late in new[]{0,.03,-.02}) for(int k=0;k<5;k++){ var s=new TurnSense(); var b=Ax(0,1,0,37)*Ax(1,0,0,90); var m=k==4?Ax(1,0,0,90):Ax(0,0,1,k*90); var inv=new Quaternion(-m.x,-m.y,-m.z,m.w); double worst=0,sum=0;int n=0; bool turned=false;
   for(double t=0;t<60;t+=1/60.0){ var g=b*View(t-late+G()*.002)*inv; g=g*Ax(1,0,0,G()*.15); s.Feel(t,new Quaternion(g.x,g.y,-g.z,-g.w)); double pic=t-.07; if(t<20)s.Works(pic,View(pic)*Ax(0,1,0,G()*.05)); else if(s.Turn(pic,out var q)){turned=true;double e=TurnSense.Angle(q,View(pic));worst=Math.Max(worst,e);sum+=e;n++;} }
   bool ok=k==4?!turned:turned&&worst<3; if(!ok)bad++; Console.WriteLine((ok?"  ok   ":"  FAIL ")+(k==4?"a sensor that fits no quarter turn is not used":"sensor turned by "+k*90+" degrees, "+late*1000+" ms late: off by "+(sum/Math.Max(1,n)).ToString("0.00")+" degrees on average, "+worst.ToString("0.00")+" at worst in 40 s")+"   ("+s.Info+")"); }
  Console.WriteLine(bad==0?"ALL OK":bad+" FAILED"); return bad; } }
