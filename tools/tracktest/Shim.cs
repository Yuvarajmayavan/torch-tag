// just enough of UnityEngine to run Net.cs and PlayerTrack.cs outside Unity
using System;
namespace UnityEngine {
 public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;}
  public static Vector3 zero=>new Vector3(); public static Vector3 up=>new Vector3(0,1,0); public static Vector3 forward=>new Vector3(0,0,1);
  public float sqrMagnitude=>x*x+y*y+z*z; public float magnitude=>(float)Math.Sqrt(sqrMagnitude);
  public Vector3 normalized{get{float m=magnitude;return m>1e-5f?this*(1/m):zero;}}
  public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
  public static Vector3 operator-(Vector3 a)=>new Vector3(-a.x,-a.y,-a.z);
  public static Vector3 operator*(Vector3 a,float k)=>new Vector3(a.x*k,a.y*k,a.z*k); public static Vector3 operator*(float k,Vector3 a)=>a*k;
  public static Vector3 operator/(Vector3 a,float k)=>a*(1/k); public float this[int i]{get=>i==0?x:i==1?y:z;set{if(i==0)x=value;else if(i==1)y=value;else z=value;}}
  public static Vector3 ClampMagnitude(Vector3 v,float m)=>v.sqrMagnitude>m*m?v.normalized*m:v; public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z; public static Vector3 Lerp(Vector3 a,Vector3 b,float k)=>a+(b-a)*Mathf.Clamp01(k);}
 public struct Quaternion { public float x,y,z,w; public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;} public static Quaternion identity=>new Quaternion(0,0,0,1);
  public static Quaternion operator*(Quaternion a,Quaternion b)=>new Quaternion(a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y,a.w*b.y+a.y*b.w+a.z*b.x-a.x*b.z,a.w*b.z+a.z*b.w+a.x*b.y-a.y*b.x,a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z);
  public static Quaternion Inverse(Quaternion q)=>new Quaternion(-q.x,-q.y,-q.z,q.w); static Quaternion Ax(float a,int i){double r=a*Math.PI/360;float s=(float)Math.Sin(r);return new Quaternion(i==0?s:0,i==1?s:0,i==2?s:0,(float)Math.Cos(r));} public static Quaternion Euler(float a,float b,float c)=>Ax(b,1)*Ax(a,0)*Ax(c,2);
  public static Quaternion Yaw(double r)=>new Quaternion(0,(float)Math.Sin(r/2),0,(float)Math.Cos(r/2));
  public static Quaternion Slerp(Quaternion a,Quaternion b,float k){float s=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w<0?-1:1;var q=new Quaternion(a.x+(s*b.x-a.x)*k,a.y+(s*b.y-a.y)*k,a.z+(s*b.z-a.z)*k,a.w+(s*b.w-a.w)*k);float m=(float)Math.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w);return new Quaternion(q.x/m,q.y/m,q.z/m,q.w/m);}
  public static Vector3 operator*(Quaternion q,Vector3 v){var u=new Vector3(q.x,q.y,q.z);var c=X(u,v);return v+(c*q.w+X(u,c))*2;} static Vector3 X(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
 public static class Mathf { public const float PI=(float)Math.PI,Deg2Rad=.0174532925f,Rad2Deg=57.29578f; public static float Sin(float a)=>(float)Math.Sin(a); public static float Cos(float a)=>(float)Math.Cos(a); public static float Atan2(float a,float b)=>(float)Math.Atan2(a,b); public static int Max(int a,int b)=>Math.Max(a,b); public static float DeltaAngle(float a,float b){float d=(b-a)%360;if(d<0)d+=360;return d>180?d-360:d;}
  public static float Sqrt(float a)=>(float)Math.Sqrt(a); public static float Exp(float a)=>(float)Math.Exp(a); public static float Log(float a)=>(float)Math.Log(a); public static float Acos(float a)=>(float)Math.Acos(a); public static int RoundToInt(float a)=>(int)Math.Round(a); public static float Min(float a,float b)=>Math.Min(a,b); public static float Max(float a,float b)=>Math.Max(a,b); public static float Abs(float a)=>Math.Abs(a);
  public static float Clamp01(float a)=>a<0?0:a>1?1:a; public static float Clamp(float a,float l,float h)=>a<l?l:a>h?h:a; public static float Lerp(float a,float b,float k)=>a+(b-a)*Clamp01(k);} }
namespace TorchTag { public enum Zone { Body, Weak, Legs, Shield } }
