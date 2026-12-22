// The place behind the doors, seen through an opening: dust, light and the murungai tree, with people's lights asleep under it.
// A flat sheet in the door frame; what it shows has real depth, so it moves like a place when you walk past.
Shader "RoomWars/Within"
{
    Properties { [HideInInspector] _ZW ("Depth", Float) = 1 _Tree ("Tree: bark, sleepers, leaves, shape", 2D) = "black" {} _Dust ("Ground", 2D) = "gray" {} _Noise ("Mist", 2D) = "gray" {} _Glow ("Light", Color) = (1,.45,.14,1) _Deep ("Far dark", Color) = (.10,.02,.01,1) _Level ("Bright", Range(0,3)) = 1 _Souls ("Sleepers", Range(0,1)) = 1 _Leaf ("Leaves", Range(0,1)) = 0 _Far ("Tree stands at", Float) = 6.4 _White ("Blinding", Range(0,1)) = 0 }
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
            sampler2D _Tree, _Dust, _Noise; half4 _Glow, _Deep; half _Level, _Souls, _Leaf, _White; float _Far;
            struct v2f { float4 pos : SV_POSITION; float3 p : TEXCOORD0; float3 o : TEXCOORD1; };
            v2f vert (float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.p = v.xyz; o.o = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 o = i.o, d = i.p - i.o; if (d.z < .0001) return fixed4(_Deep.rgb, 1); float3 n = normalize(d); float T = _Time.y;
                // light stands low behind the tree and fades into the dark above and beside it
                float h = (n.y - .10) * 3.1, x = (n.x) * 1.9; float g = exp(-(h * h + x * x)), g2 = exp(-abs(h) * 1.1) * exp(-x * x * .35); half3 c = _Deep.rgb + _Glow.rgb * (g * 1.35 + g2 * .32);
                // the ground: dust, lit from behind, lost in the haze
                if (d.y < -.0005) { float t = -o.y / d.y; float3 q = o + d * t; float far = max(0, q.z); half3 e = tex2D(_Dust, q.xz * .42).rgb; float2 r = q.xz - float2(0, _Far); float shade = 1 - .75 * exp(-dot(r * float2(1.6, .55), r * float2(1.6, .55)) * .55) * step(q.z, _Far + .1); half3 gc = e * _Glow.rgb * (.34 + .9 * saturate(far / 9)) * shade; c = lerp(c, gc, exp(-far * .13) * saturate(t)); }
                // mist drifts between us and the tree
                float3 a = o + d * ((2.6 - o.z) / d.z), b = o + d * ((5.2 - o.z) / d.z); half m1 = tex2D(_Noise, a.xy * float2(.13, .22) + float2(T * .012, T * .004)).r, m2 = tex2D(_Noise, b.xy * float2(.09, .17) + float2(-T * .009, .3)).r; half low = exp(-max(0, b.y) * .75); c += _Glow.rgb * (m2 - .35) * low * .45;
                float3 k = o + d * ((_Far - o.z) / d.z); float2 uv = float2(k.x / 6.6 + .5, (k.y + .30) / 5.6); float2 sw = float2(sin(T * .7 + k.y) * .0016, 0) * saturate(k.y * .4 - .6); half4 s = tex2D(_Tree, uv + sw); half inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1); half al = s.a * inside, lf = s.b * inside * _Leaf; half3 bark = _Deep.rgb * .55 + _Glow.rgb * (s.r * .16 + .035), green = half3(.20, .42, .07) * (.35 + s.r) * (.5 + _Glow.rgb * .6);
                c = lerp(c, bark, al * .95); c = lerp(c, green, lf * .92); c += half3(1, .70, .28) * s.g * inside * _Souls * (1.5 + .25 * sin(T * 1.3 + floor(uv.x * 14) * 2.1)); c += _Glow.rgb * (m1 - .4) * exp(-max(0, a.y) * .9) * .22;
                c = c * _Level + _White * half3(1, .93, .78) * (1.2 + g * 2); c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14); return fixed4(sqrt(saturate(c)), 1);
            }
            ENDCG
        }
    }
}
