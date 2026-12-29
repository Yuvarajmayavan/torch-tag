// The evening sky over the street: a real sky at dusk, made darker, with the first stars. Rockets light its clouds.
Shader "RoomWars/SdSky"
{
    Properties { _MainTex ("Sky", 2D) = "black" {} _Bright ("Brightness", Float) = 1 _Stars ("Stars", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background+10" }
        Pass
        {
            Tags { "LightMode" = "Always" } ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            UNITY_DECLARE_TEX2D(_MainTex); half _Bright, _Stars;
            struct ai { float4 p : POSITION; float2 u : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 u : TEXCOORD0; float3 d : TEXCOORD1; };
            v2f vert (ai v) { v2f o; float3 w = v.p.xyz + _WorldSpaceCameraPos; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.u = float3(v.u, v.p.y); o.d = v.p.xyz; return o; }
            half4 frag (v2f i) : SV_Target
            {
                half3 c = UNITY_SAMPLE_TEX2D(_MainTex, float2(i.u.x, max(.002, i.u.y))).rgb; c *= c; half lum = dot(c, half3(.3, .6, .1)); c = c * _Bright + _SdRocket.rgb * (.05 + lum * 1.6);
                // stars where the sky is dark
                float3 d = normalize(i.d) * 90, q = floor(d), f = frac(d) - .5; float h = frac(sin(dot(q, float3(12.9898, 78.233, 37.719))) * 43758.5453); half s = h > .985 ? saturate(1 - dot(f, f) * 26) * saturate(.16 - lum) * 4 * saturate(i.d.y * .02) * _Stars : 0; c += s * s * half3(.8, .9, 1);
                // under the horizon: the town in the haze
                c = lerp(c, _SdHazeA.rgb * .35, saturate(-i.u.z * .08)); return half4(SdFilm(c), 1);
            }
            ENDCG
        }
    }
}
