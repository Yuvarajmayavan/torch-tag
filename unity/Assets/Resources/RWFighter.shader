// The people of Room Wars: cloth and skin lit by a soft key light, two fills and a low sun from behind, with their mirror
// image and long shadow on a polished floor. All lights are given by the game, so a person looks the same in the lobby,
// in the radio window and on any phone.
Shader "RoomWars/Fighter"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        _BumpMap ("Normals", 2D) = "gray" {}
        _SpecMap ("Shine (r), skin (g)", 2D) = "black" {}
        _SkinTint ("Skin tone", Color) = (1,1,1,1)
        _Bump ("Normal strength", Range(0,2)) = 1
        _Gloss ("Gloss", Range(0,1)) = .4
        _Cut ("Cutout", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _KeyDir ("Key direction", Vector) = (-.45,.75,-.6,0)
        _KeyCol ("Key", Color) = (1,.93,.85,1)
        _SkyCol ("From above", Color) = (.42,.42,.5,1)
        _GroundCol ("From below", Color) = (.3,.2,.17,1)
        _FillDir ("Fill direction", Vector) = (.9,.2,-.5,0)
        _FillCol ("Fill", Color) = (.16,.26,.42,1)
        _SunDir ("Sun direction", Vector) = (.2,.155,1,0)
        _SunCol ("Sun", Color) = (1,.5,.24,1)
        _Floor ("Floor plane", Vector) = (0,1,0,0)
        _Mirror ("Mirror image", Range(0,1)) = 0
        _LongShadow ("Long shadow", Range(0,1)) = 0
        _Dim ("Darken", Range(0,1)) = 0
        _Flash ("Highlight", Color) = (0,0,0,0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"
    sampler2D _MainTex, _BumpMap, _SpecMap; half4 _SkinTint, _KeyCol, _SkyCol, _GroundCol, _FillCol, _SunCol, _Flash; float4 _KeyDir, _FillDir, _SunDir, _Floor; half _Bump, _Gloss, _Cut, _Mirror, _LongShadow, _Dim;
    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; };
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        // the long shadow the low sun throws on the floor, once per pixel
        Pass
        {
            Tags { "LightMode" = "Always" }
            Blend Zero SrcColor ZWrite Off Cull Off Offset -2, -2
            Stencil { Ref 7 Comp NotEqual Pass Replace }
            CGPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            struct s2f { float4 pos : SV_POSITION; float far : TEXCOORD0; float2 uv : TEXCOORD1; };
            s2f vs (appdata v)
            {
                s2f o; float3 w = mul(unity_ObjectToWorld, v.vertex).xyz; float h = dot(w, _Floor.xyz) - _Floor.w; float3 l = normalize(_SunDir.xyz); float up = max(.05, dot(l, _Floor.xyz));
                float3 q = w - l * (max(0, h) / up); q += _Floor.xyz * .004; o.pos = _LongShadow > .01 ? mul(UNITY_MATRIX_VP, float4(q, 1)) : float4(2, 2, 2, 1); o.far = h / up; o.uv = v.uv; return o;
            }
            fixed4 fs (s2f i) : SV_Target { if (_Cut > .01) clip(tex2D(_MainTex, i.uv).a - _Cut); half k = _LongShadow * saturate(1 - i.far / 3.4); return fixed4(lerp(fixed3(1,1,1), fixed3(.30,.27,.33), k), 1); }
            ENDCG
        }
        // the mirror image in the polished floor, strongest at the feet
        Pass
        {
            Tags { "LightMode" = "Always" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Front
            CGPROGRAM
            #pragma vertex vm
            #pragma fragment fm
            struct m2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float h : TEXCOORD1; half3 l : TEXCOORD2; };
            m2f vm (appdata v)
            {
                m2f o; float3 w = mul(unity_ObjectToWorld, v.vertex).xyz; float h = dot(w, _Floor.xyz) - _Floor.w; float3 q = w - _Floor.xyz * (2 * h); o.pos = _Mirror > .01 ? mul(UNITY_MATRIX_VP, float4(q, 1)) : float4(2, 2, 2, 1);
                half3 n = UnityObjectToWorldNormal(v.normal); o.l = _KeyCol.rgb * saturate(dot(n, normalize(_KeyDir.xyz))) * .6 + lerp(_GroundCol.rgb, _SkyCol.rgb, dot(n, _Floor.xyz) * .5 + .5) + _SunCol.rgb * saturate(dot(n, normalize(_SunDir.xyz))) * .5; o.uv = v.uv; o.h = h; return o;
            }
            fixed4 fm (m2f i) : SV_Target { fixed4 c = tex2D(_MainTex, i.uv); if (_Cut > .01) clip(c.a - _Cut); clip(i.h + .01); half s = tex2D(_SpecMap, i.uv).g; c.rgb *= lerp(half3(1,1,1), _SkinTint.rgb, s) * i.l; half k = saturate(1 - i.h / 1.15); return fixed4(c.rgb, _Mirror * k * k); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half3 t : TEXCOORD3; half3 b : TEXCOORD4; SHADOW_COORDS(5) };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.w = mul(unity_ObjectToWorld, v.vertex).xyz; o.n = UnityObjectToWorldNormal(v.normal); o.t = UnityObjectToWorldDir(v.tangent.xyz); o.b = cross(o.n, o.t) * v.tangent.w * unity_WorldTransformParams.w; TRANSFER_SHADOW(o); return o;
            }
            // films and the lobby: the shade has a soft edge, as from a real lamp (16 looks at the shadow in a circle of 1.5 cm)
            float _RWSoft;
            half Shade(v2f i, half d)
            {
                #if defined(SHADOWS_SCREEN)
                if (_RWSoft < .5) return SHADOW_ATTENUATION(i);
                const float2 P[16] = { float2(-.942,-.399), float2(.946,-.769), float2(-.094,-.929), float2(.345,.294), float2(-.916,.458), float2(-.815,-.879), float2(-.383,.277), float2(.975,.756), float2(.443,-.975), float2(.537,-.474), float2(-.265,-.418), float2(.792,.191), float2(-.242,.997), float2(-.814,.914), float2(.199,.786), float2(.143,-.141) };
                float a = frac(52.9829189 * frac(dot(floor(i.pos.xy), float2(.06711056, .00583715)))) * 6.2832, sa, ca; sincos(a, sa, ca); half s = 0; float4 c = i._ShadowCoord;
                #if defined(UNITY_NO_SCREENSPACE_SHADOWS)
                float2 r = .015 * float2(length(unity_WorldToShadow[0][0].xyz), length(unity_WorldToShadow[0][1].xyz)); float b = length(unity_WorldToShadow[0][2].xyz) * (.004 + .012 * (1 - saturate(d)));
                #if defined(UNITY_REVERSED_Z)
                c.z += b;
                #else
                c.z -= b;
                #endif
                #else
                float2 r = c.w * 7 / _ScreenParams.yy; r.x *= _ScreenParams.y / _ScreenParams.x;
                #endif
                for (int j = 0; j < 16; j++) s += unitySampleShadow(c + float4(float2(P[j].x * ca - P[j].y * sa, P[j].x * sa + P[j].y * ca) * r, 0, 0));
                return s / 16;
                #else
                return 1;
                #endif
            }
            fixed4 frag (v2f i, fixed face : VFACE) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv); if (_Cut > .01) clip(c.a - _Cut);
                half3 m = tex2D(_SpecMap, i.uv).rgb; half skin = m.g; c.rgb *= lerp(half3(1,1,1), _SkinTint.rgb, skin);
                half3 t = tex2D(_BumpMap, i.uv).rgb * 2 - 1; t.xy *= _Bump; half3 n = normalize(i.t * t.x + i.b * t.y + i.n * max(.2, t.z)); if (face < 0) n = -n;
                half3 v = normalize(_WorldSpaceCameraPos - i.w), k = normalize(_KeyDir.xyz), s = normalize(_SunDir.xyz), up = _Floor.xyz;
                half sh = Shade(i, dot(n, k));
                // skin lets light through: the edge of the shade is wide and red
                half d = dot(n, k); half3 wrap = lerp(half3(.12,.12,.12), half3(.5,.26,.2), skin); half3 key = saturate((d + wrap) / (1 + wrap)); key *= lerp(half3(1,1,1), half3(1.06,.98,.95), skin); key *= lerp(sh, 1, .12 + .16 * skin * half3(1.4,.8,.7));
                half ny = dot(n, up); half3 amb = lerp(_GroundCol.rgb, _SkyCol.rgb, ny * .5 + .5) + _FillCol.rgb * saturate(dot(n, normalize(_FillDir.xyz)) * .7 + .3);
                half nv = saturate(dot(n, v)), fr = pow(1 - nv, 3.5); half back = dot(n, s);
                half3 sun = _SunCol.rgb * (saturate(back) * .85 + fr * saturate(back + .45) * 1.35) + _SunCol.rgb * half3(1,.35,.2) * skin * fr * .18;
                half3 col = c.rgb * (key * _KeyCol.rgb + amb + sun);
                half g = m.r, p = exp2(3 + 6 * saturate(_Gloss * .55 + g * .6)); half3 h1 = normalize(k + v), h2 = normalize(s + v);
                half sp = pow(saturate(dot(n, h1)), p) * (p * .06 + .2) * saturate(d * 3) * sh, sp2 = pow(saturate(dot(n, h2)), p) * (p * .05 + .15) * saturate(back * 2 + .3);
                half ks = .05 + g * .42; col += (_KeyCol.rgb * sp + _SunCol.rgb * sp2 * 1.3) * ks + _SkyCol.rgb * fr * (g * .5 + .06);
                col = lerp(col, col * .25, _Dim) + _Flash.rgb * (_Flash.a * (.25 + fr)); return fixed4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            CGPROGRAM
            #pragma vertex vc
            #pragma fragment fc
            #pragma multi_compile_shadowcaster
            struct c2f { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };
            c2f vc (appdata_base v) { c2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) o.uv = v.texcoord; return o; }
            fixed4 fc (c2f i) : SV_Target { if (_Cut > .01) clip(tex2D(_MainTex, i.uv).a - _Cut); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
