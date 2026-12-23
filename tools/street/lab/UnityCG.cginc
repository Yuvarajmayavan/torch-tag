// The few things of Unity's own UnityCG.cginc that our street shaders use, for looking at them without Unity (lab.py)
cbuffer Unity { float4x4 UNITY_MATRIX_VP; float4x4 unity_ObjectToWorld; float4x4 unity_WorldToObject; float3 _WorldSpaceCameraPos; float4 _Time; };
#define UNITY_DECLARE_TEX2D(t) Texture2D t; SamplerState sampler##t
#define UNITY_SAMPLE_TEX2D(t,c) t.Sample(sampler##t,c)
#define UNITY_DECLARE_TEX2DARRAY(t) Texture2DArray t; SamplerState sampler##t
#define UNITY_SAMPLE_TEX2DARRAY(t,c) t.Sample(sampler##t,c)
float4 UnityObjectToClipPos(float4 p) { return mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, float4(p.xyz,1))); }
float3 UnityObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)unity_ObjectToWorld, n)); }
float3 UnityObjectToWorldDir(float3 n) { return normalize(mul((float3x3)unity_ObjectToWorld, n)); }
