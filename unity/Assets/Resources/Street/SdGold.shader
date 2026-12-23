// Gold (the keys) and a glass of tea: shiny from a sky and a row of lamps that turn past, no light needed.
Shader "RoomWars/SdGold"
{
    Properties { _Color ("Bright", Color) = (1,.76,.26,1) _Dark ("Dark", Color) = (.32,.13,.02,1) _Glow ("Own light", Range(0,2)) = .3 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+25" }
        Pass
        {
            Tags { "LightMode" = "Always" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            half4 _Color, _Dark; half _Glow;
            struct ai { float4 p : POSITION; float3 n : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; half3 n : TEXCOORD0; float3 v : TEXCOORD1; };
            v2f vert (ai v) { v2f o; o.pos = UnityObjectToClipPos(v.p); o.n = UnityObjectToWorldNormal(v.n); o.v = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz; return o; }
            half4 frag (v2f i) : SV_Target
            {
                half3 n = normalize(i.n), v = normalize(i.v), r = reflect(-v, n); half up = r.y * .5 + .5, band = saturate(1 - abs(frac(atan2(r.x, r.z) * .955) - .5) * 5) * saturate(1 - abs(r.y - .25) * 2.2), f = 1 - saturate(dot(n, v));
                half3 c = lerp(_Dark.rgb, _Color.rgb, up * up) * (.35 + _Glow) + _Color.rgb * (band * 1.6 + f * f * .5) + pow(saturate(r.y), 12) * .8; return half4(SdFilm(c * .55), 1);
            }
            ENDCG
        }
    }
}
