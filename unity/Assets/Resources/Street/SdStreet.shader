// The street: pictures from a stack, light worked out beforehand (tools/street), relief and shine from the way that light comes.
Shader "RoomWars/SdStreet"
{
    Properties { _Tiles ("Pictures", 2DArray) = "" {} _Relief ("Relief", 2DArray) = "" {} _Lit ("Light", 2D) = "black" {} _Ways ("Its directions", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "Always" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local _ SD_PLAIN
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            UNITY_DECLARE_TEX2DARRAY(_Tiles); UNITY_DECLARE_TEX2DARRAY(_Relief); UNITY_DECLARE_TEX2D(_Lit); UNITY_DECLARE_TEX2D(_Ways); half4 _Own, _Leaf;
            struct ai { float4 p : POSITION; float4 n : NORMAL; float4 t : TANGENT; float4 c : COLOR; float4 u : TEXCOORD0; float2 l : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; float2 lm : TEXCOORD1; half4 v : TEXCOORD2; half4 c : TEXCOORD3; half4 t : TEXCOORD4; half3 n : TEXCOORD5; half2 air : TEXCOORD6; };
            v2f vert (ai v)
            {
                v2f o; float3 w = mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.uv = float3(v.u.xy * 15.999756, floor(v.u.z * 255 + .5)); o.lm = v.l; o.v = half4(_WorldSpaceCameraPos - w, v.u.w); o.c = half4(v.c.rgb * 2, v.c.a);
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.n.xyz)); o.t = half4(normalize(mul((float3x3)unity_ObjectToWorld, v.t.xyz)), v.t.w > 0 ? 1 : -1); o.air = SdAir2(w); return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half3 a = UNITY_SAMPLE_TEX2DARRAY(_Tiles, i.uv).rgb * i.c.rgb; a *= a; half3 l = UNITY_SAMPLE_TEX2D(_Lit, i.lm).rgb; l *= l * 6; l += _Leaf.rgb * saturate(1 - dot(l, 6)); half4 d = UNITY_SAMPLE_TEX2D(_Ways, i.lm); half3 n = i.n;
                #ifndef SD_PLAIN
                half3 r = UNITY_SAMPLE_TEX2DARRAY(_Relief, i.uv).rgb, way = d.xyz * 4 - 2; half2 q = r.xy * 2 - 1; half3 b = cross(n, i.t.xyz) * i.t.w, dn = i.t.xyz * q.x + b * q.y; n = normalize(n + dn);
                // the relief turns towards the light or away from it
                l *= max(.12, 1 + dot(way, dn) * 1.25);
                // and shines where it throws the light at the eye
                half3 v = normalize(i.v.xyz); half wl = dot(way, way), g = i.v.w * saturate(1.25 - r.z); half3 h = normalize(way * rsqrt(wl + .001) + v); half p = 8 + 90 * g * g, s = exp2((dot(n, h) - 1) * p) * (p * .035 + .15) * saturate(wl * 1.5) * g; half f = 1 - saturate(dot(n, v)); f *= f; f *= f;
                half3 shine = l * (s * (.5 + 2 * f)) + (_SdHazeA.rgb * d.a + l * .25) * (f * g * .55);
                #else
                half3 shine = 0;
                #endif
                l += _SdRocket.rgb * (d.a * saturate(n.y * .5 + .6)) + SdGun(i.v.xyz, n) + _Own.rgb + i.c.a * 3; l += _SdLift.rgb; half3 c = a * l + shine; c = lerp(c, lerp(_SdHazeA.rgb, _SdHazeB.rgb, i.air.x), i.air.y); return half4(SdFilm(c), 1);
            }
            ENDCG
        }
    }
}
