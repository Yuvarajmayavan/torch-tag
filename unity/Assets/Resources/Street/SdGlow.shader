// Halos of lamps, bulbs and little oil lamps: one mesh, always turned to the eye. Flames flicker, warning lights blink.
Shader "RoomWars/SdGlow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "Always" } Blend One One ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            struct ai { float4 p : POSITION; float4 c : COLOR; float4 u : TEXCOORD0; float4 k : TEXCOORD1; };      // u: corner, size, length (tubes); k: strength, flicker, blink, own number
            struct v2f { float4 pos : SV_POSITION; float2 u : TEXCOORD0; half3 c : TEXCOORD1; };
            v2f vert (ai v)
            {
                v2f o; float3 e = _WorldSpaceCameraPos - v.p.xyz; float l = length(e); e /= max(l, .001); float r = max(v.u.z, l * .011), t = _Time.y; float3 side = normalize(cross(float3(0, 1, 0), e)), up = cross(e, side);
                float3 w = v.p.xyz + e * min(r * .3, l * .4) + (side * v.u.x * (1 + v.u.w * .55) + up * v.u.y) * r; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.u = v.u.xy;
                float n = v.k.w; half k = v.k.x; k *= 1 - v.k.y * (.22 + .22 * sin(t * 11 + n * 7) * sin(t * 17.3 + n * 3) + .16 * sin(t * 4.1 + n)); k *= lerp(1, step(.5, frac(t * .8 + n * .5)), v.k.z); k *= saturate(l / (v.u.z + .05) - .5) * saturate(v.u.z * v.u.z / (r * r) + .25) / (1 + l * .012); o.c = v.c.rgb * k; return o;
            }
            half4 frag (v2f i) : SV_Target { half d = saturate(1 - dot(i.u, i.u)); d *= d; return half4(i.c * (d * d * .55 + d * d * d * d * d * .6), 0); }
            ENDCG
        }
    }
}
