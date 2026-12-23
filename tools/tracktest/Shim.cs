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
  public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z; public static Vector3 Lerp(Vector3 a,Vector3 b,float k)=>a+(b-a)*Mathf.Clamp01(k);}
 public struct Quaternion { public float x,y,z,w; public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;} public static Quaternion identity=>new Quaternion(0,0,0,1);
  public static Quaternion operator*(Quaternion a,Quaternion b)=>new Quaternion(a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y,a.w*b.y+a.y*b.w+a.z*b.x-a.x*b.z,a.w*b.z+a.z*b.w+a.x*b.y-a.y*b.x,a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z);
  public static Quaternion Yaw(double r)=>new Quaternion(0,(float)Math.Sin(r/2),0,(float)Math.Cos(r/2));
  public static Quaternion Slerp(Quaternion a,Quaternion b,float k){float s=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w<0?-1:1;var q=new Quaternion(a.x+(s*b.x-a.x)*k,a.y+(s*b.y-a.y)*k,a.z+(s*b.z-a.z)*k,a.w+(s*b.w-a.w)*k);float m=(float)Math.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w);return new Quaternion(q.x/m,q.y/m,q.z/m,q.w/m);}
  public static Vector3 operator*(Quaternion q,Vector3 v){var u=new Vector3(q.x,q.y,q.z);var c=X(u,v);return v+(c*q.w+X(u,c))*2;} static Vector3 X(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
 public static class Mathf { public static float Sqrt(float a)=>(float)Math.Sqrt(a); public static float Exp(float a)=>(float)Math.Exp(a); public static float Log(float a)=>(float)Math.Log(a); public static float Acos(float a)=>(float)Math.Acos(a); public static int RoundToInt(float a)=>(int)Math.Round(a); public static float Min(float a,float b)=>Math.Min(a,b); public static float Max(float a,float b)=>Math.Max(a,b); public static float Abs(float a)=>Math.Abs(a);
  public static float Clamp01(float a)=>a<0?0:a>1?1:a; public static float Clamp(float a,float l,float h)=>a<l?l:a>h?h:a; public static float Lerp(float a,float b,float k)=>a+(b-a)*Clamp01(k);} }
namespace TorchTag { public enum Zone { Body, Weak, Legs, Shield } }
