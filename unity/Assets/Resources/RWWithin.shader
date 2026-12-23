// The place behind the doors, seen through an opening: dusk over dry ground, stars, and the murungai tree with people's lights
// asleep under it. Dark and quiet, so it never hurts the eye next to a real room. A flat sheet in the door frame; what it shows
// has real depth, so it moves like a place when you walk past. (tools/stage/within.py draws the same picture without a phone.)
Shader "RoomWars/Within"
{
    Properties { [HideInInspector] _ZW ("Depth", Float) = 1 _Tree ("Tree: bark, sleepers, leaves, shape", 2D) = "black" {} _Dust ("Ground", 2D) = "gray" {} _Noise ("Mist", 2D) = "gray" {} _Glow ("Light", Color) = (1,.45,.14,1) _Deep ("Top of the sky", Color) = (.006,.009,.024,1) _Mid ("Middle of the sky", Color) = (.04,.02,.036,1) _Hor ("Edge of the sky", Color) = (.15,.057,.028,1) _Day ("Dawn", Range(0,1)) = 0 _Level ("Bright", Range(0,3)) = 1 _Souls ("Sleepers", Range(0,1)) = 1 _Leaf ("Leaves", Range(0,1)) = 0 _Far ("Tree stands at", Float) = 6.4 _White ("Blinding", Range(0,1)) = 0 _Edge ("Opening: half width, top, there", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Geometry+2" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite [_ZW]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Tree, _Dust, _Noise; half4 _Glow, _Deep, _Mid, _Hor; half _Level, _Souls, _Leaf, _White, _Day; float _Far; float4 _Edge;
            struct v2f { float4 pos : SV_POSITION; float3 p : TEXCOORD0; float3 o : TEXCOORD1; };
            v2f vert (float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.p = v.xyz; o.o = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; return o; }
            float h2(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            // sparks that hang in the air, z metres behind the door
            half Mote(float3 o, float3 d, float z, float s, float T)
            {
                float3 p = o + d * ((z - o.z) / d.z); float2 g = float2(p.x * s + sin(T * .21 + z) * .5, p.y * s - T * .10), i = floor(g), f = g - i - .5; float r = h2(i + float2(z * 9, 0)), q = h2(i + float2(3, z)); if (r < .8) return 0;
                f -= .28 * float2(sin(T * (.5 + q) + r * 30), sin(T * (.4 + r) + q * 30)); half m = smoothstep(.05 + .11 * q, 0, length(f)); return m * m * (1.25 - q) * (.5 + .5 * sin(T * (1.1 + q) + r * 60)) * exp(-max(0, p.y - .2) * .5);
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 o = i.o, d = i.p - i.o; if (d.z < .0001) return fixed4(sqrt(_Deep.rgb), 1); float3 n = normalize(d); float T = _Time.y;
                // the sky, and the last light low behind the tree
                half up = saturate(n.y * 3 + .02); half3 c = lerp(lerp(_Hor.rgb, _Mid.rgb, smoothstep(0, .5, up)), _Deep.rgb, smoothstep(.20, 1.05, up)); float h = (n.y - .035) * 8.5, x = n.x * 2.7; c += _Glow.rgb * exp(-(h * h + x * x)) * .21;
                float2 s0 = n.xy / n.z * 30, si = floor(s0), sf = s0 - si - .5; float r1 = h2(si), r2 = h2(si + float2(7, 3)); sf -= (float2(r2, frac(r2 * 17)) - .5) * .7; c += half3(.50, .52, .62) * (smoothstep(.085, 0, length(sf)) * step(.8, r1) * (r1 - .6) * 2 * (.75 + .25 * sin(T * (1 + r2 * 2) + r2 * 40)) * smoothstep(.35, .9, up) * (1 - _Day));
                // dry ground: the tree's shadow comes towards us, far away it is lost in the haze
                half3 haze = _Hor.rgb * .6 + _Glow.rgb * .12;
                if (d.y < -.0005) { float3 q = o + d * (-o.y / d.y); float far = max(0, q.z), rz = q.z - _Far; half3 e = tex2D(_Dust, q.xz * .42).rgb * half3(.80, .92, 1.12); float a1 = q.x * (1.5 - .12 * rz), a2 = rz * .24, ff = saturate(far / 8); half shade = 1 - .62 * exp(-(a1 * a1 + a2 * a2) * 1.3) * step(rz, .15); c = lerp(c, e * shade * (_Hor.rgb * .42 + _Deep.rgb * 1.2 + _Glow.rgb * ((.05 + .40 * ff * sqrt(ff)) * exp(-q.x * q.x * .30) * .50)), exp(-far * .105)); }
                float3 a = o + d * ((2.6 - o.z) / d.z), b = o + d * ((5.2 - o.z) / d.z); half m1 = tex2D(_Noise, a.xy * float2(.13, .22) + float2(T * .012, T * .004)).r, m2 = tex2D(_Noise, b.xy * float2(.09, .17) + float2(-T * .009, .3)).r; c += haze * ((m2 - .38) * exp(-max(0, b.y) * .8) * .42);
                // the tree, its leaves, and the lights under it
                float3 k = o + d * ((_Far - o.z) / d.z); float2 uv = float2(k.x / 6.6 + .5, (k.y + .30) / 5.6), sw = float2(sin(T * .7 + k.y) * .0016, 0) * saturate(k.y * .4 - .6); half4 s = tex2D(_Tree, uv + sw); half inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1), al = s.a * inside * .97, lf = s.b * inside * _Leaf * smoothstep(1.4, 2.4, k.y) * .92; float ky = k.y / 1.1;
                c = lerp(c, _Deep.rgb * .45 + _Glow.rgb * (s.r * .10 + .010 + .05 * exp(-ky * ky)) + _Hor.rgb * .05, al); c = lerp(c, half3(.105, .215, .045) * (.30 + s.r) * (.35 + _Glow.rgb * .55), lf);
                c += half3(1, .62, .24) * (s.g * inside * smoothstep(0, .05, uv.x) * smoothstep(1, .95, uv.x) * _Souls * (.80 + .16 * sin(T * 1.3 + uv.x * 37))); c += haze * ((m1 - .42) * exp(-max(0, a.y) * .9) * .26); c += (_Glow.rgb * .55 + .03) * (Mote(o, d, 1.1, 5, T) + Mote(o, d, 2.7, 3.2, T) * .8);
                c = c * _Level + _White * half3(1, .86, .66) * (.03 + exp(-(h * h + x * x)) * .26);
                // the frame keeps the light from its edges
                float ex = min(min(i.p.x + _Edge.x, _Edge.x - i.p.x), min(i.p.y - .02, _Edge.y - i.p.y)); c *= lerp(1, .30 + .70 * smoothstep(0, .17, ex), _Edge.z);
                c = max(0, c); c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14); return fixed4(sqrt(saturate(c)), 1);
            }
            ENDCG
        }
    }
}
