// A person as a hologram in the room: light lines, bright edges, a slow flicker, and a soft start and end from the floor up.
Shader "RoomWars/Holo"
{
    Properties { _MainTex ("Colour", 2D) = "white" {} _Tint ("Light", Color) = (.35,.8,1,1) _Cut ("Cutout", Range(0,1)) = 0 _Show ("Built up", Range(0,1)) = 1 _FloorY ("Floor", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex; half4 _Tint; half _Cut, _Show; float _FloorY;
        struct v2f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; };
        v2f vert (appdata_base v) { v2f o; float3 w = mul(unity_ObjectToWorld, v.vertex).xyz; float g = step(.985, frac(sin(floor(_Time.y * 11) * 12.9 + floor(w.y * 9) * 3.1) * 437.5)); w.x += g * .03; o.p = mul(UNITY_MATRIX_VP, float4(w, 1)); o.w = w; o.uv = v.texcoord; o.n = UnityObjectToWorldNormal(v.normal); return o; }
        void Edge (v2f i) { if (_Cut > .01) clip(tex2D(_MainTex, i.uv).a - _Cut); float h = (i.w.y - _FloorY) / 1.95; clip(_Show * 1.06 - h - .02 * sin(i.w.x * 60 + _Time.y * 9)); }
        ENDCG
        Pass { ZWrite On ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target { Edge(i); return 0; }
            ENDCG
        }
        Pass { ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target
            {
                Edge(i); half3 v = normalize(_WorldSpaceCameraPos - i.w), n = normalize(i.n); half f = pow(1 - saturate(dot(n, v)), 2.2); half3 c = tex2D(_MainTex, i.uv).rgb; half l = dot(c, half3(.3,.59,.11)); half s = .72 + .28 * sin(i.w.y * 420 - _Time.y * 5), band = smoothstep(.97, 1, sin(i.w.y * 2.2 - _Time.y * 1.7)); float h = (i.w.y - _FloorY) / 1.95; half cut = smoothstep(.06, 0, _Show * 1.06 - h) * step(_Show, .995);
                half3 o = lerp(c * _Tint.rgb * 1.5, _Tint.rgb * (l * 1.3 + .12), .55) * s + _Tint.rgb * (f * 1.5 + band * .35 + cut * 2) + .06 * _Tint.rgb; half a = saturate(.62 + f * .5 + l * .2) * (.93 + .07 * sin(_Time.y * 23)); return fixed4(o, a);
            }
            ENDCG
        }
    }
}
