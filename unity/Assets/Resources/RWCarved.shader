// The seventh door, close up: carved old teak, brass, iron, flowers and clay (tools/stage/door2.py). Lit by the player's room, by
// two clay lamps whose light and shadows on the carving were worked out beforehand, and by what is behind the door when it
// opens. It draws itself into the room from the floor up, with a line of embers at the edge.
Shader "RoomWars/Carved"
{
    Properties { _MainTex ("Colour, shade in the corners", 2D) = "gray" {} _Bump ("Bumps, gloss, lamp light", 2D) = "gray" {} _Inner ("Light from inside", Color) = (1,.45,.16,1) _InnerK ("How much", Range(0,3)) = 0 _Show ("Built up", Range(0,1)) = 1 _Gap ("Middle of the opening", Vector) = (0,1,0,0) _In ("Way in", Vector) = (0,0,1,0) _Dim ("Dark", Range(0,1)) = 0 _Base ("Floor", Float) = 0 _LampK ("Lamps", Range(0,3)) = 0 _LampC ("Their colour", Color) = (1,.66,.35,1) _LampL ("Left lamp", Vector) = (0,0,0,0) _LampR ("Right lamp", Vector) = (0,0,0,0) _Swung ("Leaf is open", Range(0,1)) = 0 _Own ("Light of a film instead of the room", Color) = (0,0,0,0) _Swing ("Somebody knocked", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        half _Show; float _Base;
        float h2(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1,0)), f.x), lerp(h2(i + float2(0,1)), h2(i + float2(1,1)), f.x), f.y); }
        // > 0 where the door is already there
        float There(float3 w) { return _Show * 2.95 - (w.y - _Base) - n2(w.xz * 9 + w.y * 4) * .22 - .04; }
        ENDCG
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight noshadow
            #include "Lighting.cginc"
            sampler2D _MainTex, _Bump; half4 _Inner, _LampC, _Own; half _InnerK, _Dim, _LampK, _Swung, _Swing; float4 _Gap, _In, _LampL, _LampR;
            struct a { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float3 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half3 t : TEXCOORD3; half3 b : TEXCOORD4; };
            v2f vert (a v)
            {
                // the flowers sway in the air that comes through the door, the brass rings rattle when somebody knocks
                float s = v.uv.z, T = _Time.y; if (s > 0) { float ph = v.vertex.x * 2.7; v.vertex.xz += s * float2(sin(T * 1.25 + ph) * .011 + sin(T * 9.5 + ph * 3) * .016 * _Swing, sin(T * .9 + ph * 1.4) * .009 + sin(T * 11 + ph * 2) * .014 * _Swing); } else if (s < 0) v.vertex.z += s * .040 * _Swing * abs(sin(T * 16));
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.w = mul(unity_ObjectToWorld, v.vertex).xyz; o.uv = v.uv.xy; o.n = UnityObjectToWorldNormal(v.normal); o.t = UnityObjectToWorldDir(v.tangent.xyz); o.b = cross(o.n, o.t) * v.tangent.w; return o;
            }
            // the glint of one light on a surface of this gloss
            half3 Glint(float3 n, float3 v, float3 l, float r, half3 f0) { float3 h = normalize(l + v); float a2 = r * r; a2 *= a2; float nh = saturate(dot(n, h)), lh = saturate(dot(l, h)), d = nh * nh * (a2 - 1) + 1.0001; return f0 * min(24, a2 / (d * d * max(.1, lh * lh) * (r * r * 4 + 2))); }
            fixed4 frag (v2f i, half side : VFACE) : SV_Target
            {
                float t = There(i.w); clip(t);
                half4 c0 = tex2D(_MainTex, i.uv), b0 = tex2D(_Bump, i.uv); half3 al = c0.rgb * c0.rgb; half ao = c0.a, metal = step(b0.z, .5), r = metal > .5 ? b0.z * 2 : b0.z * 2 - 1; r = clamp(r, .14, 1);
                float3 tn; tn.xy = b0.xy * 2 - 1; tn.z = sqrt(saturate(1 - dot(tn.xy, tn.xy))); float3 n = normalize(i.t * tn.x + i.b * tn.y + i.n * tn.z) * (side > 0 ? 1 : -1), v = normalize(_WorldSpaceCameraPos - i.w), l = normalize(_WorldSpaceLightPos0.xyz);
                half3 f0 = lerp(half3(.045, .045, .045), al, metal), di = al * (1 - metal); half nv = saturate(dot(n, v)), fr = pow(1 - nv, 5);
                // the room's light. (The game counts light in screen values, here it is added up as real light)
                half3 amb = max(0, ShadeSH9(half4(n, 1))) * .85 + .10; amb = lerp(amb, _Own.rgb * (.85 + .35 * n.y), _Own.a); amb *= amb; half3 L0 = _LightColor0.rgb; L0 *= L0 * (1 - _Own.a); half nl = saturate(dot(n, l)); half deep = saturate(ao * 1.7 - .35);
                half3 c = di * (amb * ao * 1.15 + L0 * nl * deep) + Glint(n, v, l, r, f0) * L0 * nl * deep * .55;
                // what the gloss mirrors: a dark floor, pale walls, a bright window to the upper left
                float3 R = reflect(-v, n); half flat_ = dot(amb, half3(.3, .5, .2)); float3 win = normalize(float3(0, .62, 0) - _In.xyz * .75 + cross(float3(0, 1, 0), _In.xyz) * -.5); half3 env = flat_ * (lerp(.22, 1.15, smoothstep(-.45, .55, R.y)) + pow(saturate(dot(R, win)), lerp(50, 5, r)) * lerp(3.2, .8, r)); c += env * ao * (f0 * lerp(1, .75, r) + fr * .5 * (1 - r) * (1 - r));
                // the clay lamps
                half lit = b0.a * b0.a * 8 * (1 - .85 * _Swung), see = saturate(lit * 2.5); half3 lc = _LampC.rgb * _LampC.rgb * _LampK; c += di * lc * (lit * .24 + .030 * ao);
                float3 q = _LampL.xyz - i.w; float d2 = dot(q, q); c += Glint(n, v, q / sqrt(d2 + 1e-4), max(r, .2), f0) * lc * saturate(dot(n, q)) * see / (d2 + .05) * .10; q = _LampR.xyz - i.w; d2 = dot(q, q); c += Glint(n, v, q / sqrt(d2 + 1e-4), max(r, .2), f0) * lc * saturate(dot(n, q)) * see / (d2 + .05) * .10; c += al * metal * lc * ao * .05;
                // light out of the opening: strongest on what looks into it
                float3 g = _Gap.xyz + _In.xyz * .30 - i.w; g.y *= .25; float d = length(g); half in1 = saturate(dot(n, g / max(.01, d)) * .85 + .15) / (1 + 5 * d * d); c += (di * 1.5 + al * metal * .8) * _Inner.rgb * _Inner.rgb * _InnerK * in1 * 1.9;
                c *= 1.15; c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14); c = sqrt(saturate(c)); c *= 1 - _Dim;
                // where it burns: white hot at the very edge, then orange, then deep red on charred wood
                half on = step(_Show, .985), nz = n2(i.w.xz * 31 + i.w.yy * 37 + _Time.yy * half2(1.3, -2.1)), k = saturate(t / .19 + (nz - .5) * .24); c *= lerp(1, .10 + .90 * smoothstep(.05, .95, k), on);
                c += on * (half3(1.05, .15, .02) * smoothstep(.95, .28, k) * (.72 + .28 * nz) + half3(.12, .40, .07) * smoothstep(.52, .10, k) + half3(.05, .36, .56) * smoothstep(.20, 0, k)); return fixed4(c, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            struct v2f { V2F_SHADOW_CASTER; float3 w : TEXCOORD1; };
            v2f vert (appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) o.w = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float4 frag (v2f i) : SV_Target { clip(There(i.w)); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
