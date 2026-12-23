// The tree on the last boss: wood lit by the room. (Until 0.9.34 also the seventh door, now RWCarved.) It draws itself into the
// room from the floor up, with a line of embers at the edge.
Shader "RoomWars/Door"
{
    Properties { _MainTex ("Wood", 2D) = "gray" {} _Inner ("Light from inside", Color) = (1,.45,.16,1) _InnerK ("How much", Range(0,3)) = 0 _Show ("Built up", Range(0,1)) = 1 _Gap ("Middle of the opening", Vector) = (0,1,0,0) _In ("Way in", Vector) = (0,0,1,0) _Dim ("Dark", Range(0,1)) = 0 _Base ("Floor", Float) = 0 }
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
            sampler2D _MainTex; half4 _Inner; half _InnerK, _Dim; float4 _Gap, _In;
            struct a { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half3 sh : TEXCOORD3; half2 m : TEXCOORD4; };
            v2f vert (a v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.w = mul(unity_ObjectToWorld, v.vertex).xyz; o.n = UnityObjectToWorldNormal(v.normal); float3 n = abs(v.normal), p = v.vertex.xyz; o.uv = (n.z >= n.x && n.z >= n.y ? p.xy : n.x >= n.y ? p.zy + 3.1 : p.xz + 7.7) * .9; o.sh = max(0, ShadeSH9(half4(o.n, 1))); o.m = v.color.rg; return o;
            }
            fixed4 frag (v2f i, half side : VFACE) : SV_Target
            {
                float t = There(i.w); clip(t); half3 n = normalize(i.n) * (side > 0 ? 1 : -1), v = normalize(_WorldSpaceCameraPos - i.w), l = normalize(_WorldSpaceLightPos0.xyz); half ao = i.m.y; float id = i.m.x * 3; half3 wood = tex2D(_MainTex, i.uv).rgb;
                half3 al = id < .5 ? wood * half3(.62, .42, .30) : id < 1.5 ? wood * half3(.80, .54, .38) : id < 2.5 ? half3(.72, .45, .15) : half3(.05, .045, .042); float brass = id > 1.5 && id < 2.5 ? 1 : 0;      // (step * step here made the phone's compiler fail)
                half nl = saturate(dot(n, l) * .85 + .15), nh = saturate(dot(n, normalize(l + v))); half3 r = reflect(-v, n); half sky = smoothstep(-.35, .75, r.y), win = pow(saturate(dot(r, normalize(half3(.45, .62, 0) - _In.xyz * .75))), 18), fr = pow(1 - saturate(dot(n, v)), 4);
                half3 room = i.sh * .85 + .16; half3 c = al * (room * ao + _LightColor0.rgb * nl * lerp(ao, 1, .45)) * (1 - brass * .45) + (_LightColor0.rgb * .8 + .2) * ao * (pow(nh, 38) * .22 + fr * .10 * sky);
                c += brass * half3(1, .70, .30) * ao * (lerp(.10, .62, sky) * (room + .25) + win * 1.5 + pow(nh, 60) * 1.2);
                // light out of the opening: strongest on what looks into it
                float3 g = _Gap.xyz + _In.xyz * .30 - i.w; g.y *= .25; float d = length(g); half in1 = saturate(dot(n, g / max(.01, d)) * .85 + .15) / (1 + 5 * d * d); c += (al * 2.2 + brass * .5) * _Inner.rgb * _InnerK * in1 * 2.4;
                half hot = max(0, c.r - .80); c.g += hot * .50; c.b += hot * .20;   // very bright red turns golden, as on film
                c *= 1 - _Dim;
                // where it burns: white hot at the very edge, then orange, then deep red on charred wood
                half on = step(_Show, .985), nz = n2(i.w.xz * 31 + i.w.yy * 37 + _Time.yy * half2(1.3, -2.1)), q = saturate(t / .19 + (nz - .5) * .24); c *= lerp(1, .10 + .90 * smoothstep(.05, .95, q), on);
                c += on * (half3(1.05, .15, .02) * smoothstep(.95, .28, q) * (.72 + .28 * nz) + half3(.12, .40, .07) * smoothstep(.52, .10, q) + half3(.05, .36, .56) * smoothstep(.20, 0, q)); return fixed4(c, 1);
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
