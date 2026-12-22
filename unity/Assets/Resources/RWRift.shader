// A tear into another place: a turning whirl of light with a dark middle. Used for rift gates and for robots arriving.
Shader "RoomWars/Rift"
{
    Properties { _Color ("Colour", Color) = (.3,.85,1,1) _Hot ("Edge colour", Color) = (1,1,1,1) _Open ("Open", Range(0,1)) = 1 _Hurt ("Hurt", Range(0,1)) = 0 _Spin ("Spin", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color, _Hot; float _Open, _Hurt, _Spin;
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (float4 v : POSITION, float2 uv : TEXCOORD0) { v2f o; o.pos = UnityObjectToClipPos(v); o.p = uv * 2 - 1; return o; }
            float h2(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1,0)), f.x), lerp(h2(i + float2(0,1)), h2(i + float2(1,1)), f.x), f.y); }
            float fbm(float2 p) { return n2(p) * .55 + n2(p * 2.1 + 7) * .3 + n2(p * 4.3 + 3) * .15; }
            fixed4 frag (v2f i) : SV_Target
            {
                float r = length(i.p) / max(.02, _Open), t = _Time.y * _Spin; if (r > 1.25) return 0;
                float a = r * 4.2 - t * 1.6, s = sin(a), c = cos(a); float2 q = float2(i.p.x * c - i.p.y * s, i.p.x * s + i.p.y * c) / max(.02, _Open);
                float f = fbm(q * 3.1 + float2(0, t * .4)), g = fbm(q * 7 - t * .6);
                float rim = .84 + (f - .5) * .16, ring = exp(-pow((r - rim) / .045, 2)), halo = exp(-pow((r - rim) / (r > rim ? .095 : .16), 2)) * .55;
                float body = smoothstep(rim + .02, rim - .12, r), arms = pow(saturate(f * 1.35 - .25), 2.2) * smoothstep(.05, .5, r) * body, spark = pow(g, 9) * 7 * body;
                float3 col = _Color.rgb * (arms * 1.5 + halo) + lerp(_Color.rgb, _Hot.rgb, .7) * ring * 1.5 + _Hot.rgb * spark; col += float3(1, .2, .15) * _Hurt * (halo + arms + .25 * body);
                // the glow ends round, before the edge of the sheet it is drawn on
                float edge = smoothstep(1, .88, length(i.p)); return fixed4(col * edge, saturate(body * .82 + ring) * edge);
            }
            ENDCG
        }
    }
}
