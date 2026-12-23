// Pictures painted on the ground: kolams of rice flour, red paper of last night's crackers, oil, cracks. A kolam can begin to glow.
Shader "RoomWars/SdDecal"
{
    Properties { _MainTex ("Sheet", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+20" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "Always" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            UNITY_DECLARE_TEX2D(_MainTex); half4 _SdKolam; float4 _SdKolamAt;
            struct ai { float4 p : POSITION; float4 c : COLOR; float2 u : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 u : TEXCOORD0; half3 c : TEXCOORD1; half3 g : TEXCOORD2; half3 v : TEXCOORD3; half4 air : TEXCOORD4; };
            v2f vert (ai v) { v2f o; o.pos = mul(UNITY_MATRIX_VP, float4(v.p.xyz, 1)); o.u = v.u; o.c = v.c.rgb * v.c.rgb * 6; float3 q = v.p.xyz - _SdKolamAt.xyz; o.g = _SdKolam.rgb * (v.c.a > .5 && dot(q, q) < 4 ? 1 : 0); o.v = _WorldSpaceCameraPos - v.p.xyz; o.air = SdAir(v.p.xyz); return o; }
            half4 frag (v2f i) : SV_Target { half4 t = UNITY_SAMPLE_TEX2D(_MainTex, i.u); half3 a = t.rgb * t.rgb, c = a * (i.c + SdGun(i.v, half3(0, 1, 0)) + _SdRocket.rgb * .7) + a * i.g; return half4(SdFilm(lerp(c, i.air.rgb, i.air.a)), t.a); }
            ENDCG
        }
    }
}
