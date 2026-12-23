// A film set: one place rendered with two different lights (a = always there, b = the door, the lamp or the sun), laid on the
// place's real depth. The game mixes the lights itself, so a lamp can flicker, a door can turn red and the sun can rise.
Shader "RoomWars/Set"
{
    Properties { _A ("Light a", 2D) = "black" {} _B ("Light b", 2D) = "black" {} _A1 ("a, soft", 2D) = "black" {} _B1 ("b, soft", 2D) = "black" {} _A2 ("a, very soft", 2D) = "black" {} _B2 ("b, very soft", 2D) = "black" {} _Ka ("How much a", Color) = (1,1,1,1) _Kb ("How much b", Color) = (1,1,1,1) _Exp ("Exposure", Float) = 1 _Blur ("Soft", Range(0,1)) = 0 _Flat ("Flat", Range(0,1)) = 0 _FlatZ ("Flat at", Float) = 8 _Eye ("Where the picture was taken", Vector) = (0,0,0,0) _Fwd ("Its direction", Vector) = (0,0,1,0) _Haze ("Haze", Color) = (0,0,0,0) _HazeK ("Haze per metre", Float) = 0 _Calm ("Hold back the brightest of b", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _A, _B, _A1, _B1, _A2, _B2; half4 _Haze; float4 _Ka, _Kb, _Eye, _Fwd; float _Exp, _Blur, _Flat, _FlatZ, _HazeK, _Calm;
            struct a { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; }; struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float z : TEXCOORD1; };
            v2f vert (a v) { v2f o; float3 d = v.vertex.xyz - _Eye.xyz; float z = max(.1, dot(d, _Fwd.xyz)); o.pos = UnityObjectToClipPos(float4(_Eye.xyz + d * lerp(1, _FlatZ / z, _Flat), 1)); o.uv = v.texcoord; o.z = z; return o; }
            float3 lin (half3 v) { float3 y = pow(max(0, v), 2.2); return .5 * y / (1.002 - min(y, 1)); }
            fixed4 frag (v2f i) : SV_Target
            {
                float k = _Blur * 2; float3 a, b;
                if (k < 1) { a = lerp(lin(tex2D(_A, i.uv).rgb), lin(tex2D(_A1, i.uv).rgb), k); b = lerp(lin(tex2D(_B, i.uv).rgb), lin(tex2D(_B1, i.uv).rgb), k); }
                else { a = lerp(lin(tex2D(_A1, i.uv).rgb), lin(tex2D(_A2, i.uv).rgb), k - 1); b = lerp(lin(tex2D(_B1, i.uv).rgb), lin(tex2D(_B2, i.uv).rgb), k - 1); }
                b /= 1 + _Calm * dot(b, float3(.3, .59, .11)); float3 c = (a * _Ka.rgb + b * _Kb.rgb) * _Exp; c = lerp(c, _Haze.rgb, (1 - exp(-max(0, i.z - 3) * _HazeK)) * _Haze.a);
                c = float3(dot(c, float3(.92,.05,.03)), dot(c, float3(.04,.90,.06)), dot(c, float3(.04,.05,.91))); c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14); c = pow(saturate(c), 1 / 2.2);
                float l = dot(c, float3(.3,.59,.11)); c = l + (c - l) * 1.1; float g = frac(sin(dot(floor(i.pos.xy * .5) + frac(_Time.y * 7) * 91, float2(12.9898, 78.233))) * 43758.5453) - .5; c += g * .022 * (1.1 - l); return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
