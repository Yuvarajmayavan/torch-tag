// The sea beside the harbour: small waves worked out in the picture itself, the morning sky and the sun on them, the shade of quay and boats.
Shader "RoomWars/SdSea"
{
    Properties { _Deep ("Water", Color) = (.045, .115, .125, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" }
        Pass
        {
            Tags { "LightMode" = "Always" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            half4 _Deep, _SeaLow, _SeaHigh, _SeaSun, _SeaSunC;       // sky at the horizon and above, the way to the sun, its light
            struct ai { float4 p : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            v2f vert (ai v) { v2f o; o.w = v.p.xyz; o.pos = mul(UNITY_MATRIX_VP, float4(v.p.xyz, 1)); return o; }
            half2 wave (float2 p, float2 d, float k, float s, half a) { return d * (cos(dot(p, d) * k + _Time.y * s) * a); }
            half4 frag (v2f i) : SV_Target
            {
                float3 e = _WorldSpaceCameraPos - i.w; float l = length(e); half3 v = e / l; float2 p = i.w.xz; half far = 1 / (1 + l * .05);
                p += .35 * sin(p.yx * .9 + _Time.y * .5);
                half2 g = (wave(p, float2(.80, .60), .83, 1.0, .050) + wave(p, float2(-.35, .94), 1.57, 1.5, .050)) * sqrt(far) + (wave(p, float2(.97, -.24), 3.7, 2.3, .055) + wave(p, float2(.20, .98), 5.3, 2.9, .05) + wave(p, float2(-.81, .58), 8.9, 3.7, .045)) * far;
                half3 n = normalize(half3(-g.x, 1, -g.y)); half c = saturate(dot(n, v)), f = 1 - c; f *= f * f; f = .03 + .62 * f; half3 r = 2 * dot(n, v) * n - v; r.y = abs(r.y);
                half s = saturate(dot(r, _SeaSun.xyz)), s2 = s * s; s2 *= s2; half3 sky = lerp(_SeaLow.rgb, _SeaHigh.rgb, saturate(r.y * 1.7)) + _SeaSunC.rgb * (s2 * s2 * .30);
                half3 k = lerp(_Deep.rgb * (1 + g.x * 3), sky, f) + _SeaSunC.rgb * exp2((s - 1) * 420) * 3;
                // under the quay and beside the boats it is dark
                float3 b = abs(float3(i.w.x, abs(i.w.x) - 22.4, 0)); half d = max(min(b.x - 8.4, b.y - 7.2), abs(i.w.z - 15.5) - 2.1); half sh = saturate(d * .55) * saturate((i.w.z - 13.0) * .35 + .15); k *= .32 + .68 * sh;
                half4 a = SdAir(i.w); k = lerp(k, a.rgb, a.a); return half4(SdFilm(k), 1);
            }
            ENDCG
        }
    }
}
