// People in the street: lit by the light worked out for the place they stand in (six directions), a rim of their team's colour, the flash
// of guns, and a flat shadow on the floor under them.
Shader "RoomWars/SdBody"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {} _BumpMap ("Normals", 2D) = "gray" {} _SpecMap ("Shine (r), skin (g)", 2D) = "black" {} _SkinTint ("Skin tone", Color) = (1,1,1,1) _Gloss ("Gloss", Range(0,1)) = .4 _Cut ("Cutout", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2 _Rim ("Team", Color) = (.2,.4,1,1) _Hurt ("Hit", Color) = (0,0,0,0) _Fade ("Coming back", Range(0,1)) = 1 _Dark ("Dark", Range(0,1)) = 0 _Calm ("Clothes keep this much colour less", Range(0,1)) = 0 _Glow ("Glow around him", Color) = (1,0,0,0) _Wide ("Its width", Float) = 1
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "SdLight.cginc"
    UNITY_DECLARE_TEX2D(_MainTex); UNITY_DECLARE_TEX2D(_BumpMap); UNITY_DECLARE_TEX2D(_SpecMap); half4 _SkinTint, _Rim, _Hurt, _Glow; half _Calm, _Wide; half _Gloss, _Cut, _Fade, _Dark; half4 _AX, _BX, _AY, _BY, _AZ, _BZ; float4 _Lamp; half4 _LampC; float4 _Ground;
    struct ai { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 u : TEXCOORD0; };
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+30" }
        // his shadow, once per dot
        Pass
        {
            Tags { "LightMode" = "Always" } Blend Zero SrcColor ZWrite Off Cull Off Offset -2, -2
            Stencil { Ref 7 Comp NotEqual Pass Replace }
            CGPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma target 3.5
            struct s2f { float4 pos : SV_POSITION; half k : TEXCOORD0; };
            s2f vs (ai v) { s2f o; float3 w = mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz; float h = max(0, w.y - _Ground.x), up = max(.35, _Lamp.y); float3 q = w - _Lamp.xyz * (h / up); q.y = _Ground.x + .012; o.pos = mul(UNITY_MATRIX_VP, float4(q, 1)); o.k = _Ground.y * saturate(1 - h / 2.6) * _Fade; return o; }
            half4 fs (s2f i) : SV_Target { half k = 1 - i.k; return half4(k, k, k * .96 + .04, 1); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "Always" } Cull [_Cull]
            Stencil { Ref 9 Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            struct v2f { float4 pos : SV_POSITION; float2 u : TEXCOORD0; half3 v : TEXCOORD1; half3 n : TEXCOORD2; half4 t : TEXCOORD3; half3 amb : TEXCOORD4; half4 air : TEXCOORD5; };
            v2f vert (ai v)
            {
                v2f o; float3 w = mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz; o.v = _WorldSpaceCameraPos - w; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.u = v.u; half3 n = UnityObjectToWorldNormal(v.n); o.n = n; o.t = half4(UnityObjectToWorldDir(v.t.xyz), v.t.w);
                half3 q = n * n; o.amb = (n.x > 0 ? _AX.rgb : _BX.rgb) * q.x + (n.y > 0 ? _AY.rgb : _BY.rgb) * q.y + (n.z > 0 ? _AZ.rgb : _BZ.rgb) * q.z + _SdRocket.rgb * (_AY.a * saturate(n.y * .5 + .6)); o.air = SdAir(w); return o;
            }
            half4 frag (v2f i, half side : VFACE) : SV_Target
            {
                half4 a = UNITY_SAMPLE_TEX2D(_MainTex, i.u); if (_Cut > .01) clip(a.a - _Cut); if (_Fade < .99) clip(_Fade - frac(dot(floor(i.pos.xy), float2(.754877, .569840)))); half3 m = UNITY_SAMPLE_TEX2D(_SpecMap, i.u).rgb; half3 c = a.rgb * lerp(half3(1, 1, 1), _SkinTint.rgb, m.g); c = lerp(c, dot(c, half3(.3, .59, .11)).xxx, _Calm * (1 - m.g)); c *= c;
                half3 x = UNITY_SAMPLE_TEX2D(_BumpMap, i.u).rgb * 2 - 1, n0 = normalize(i.n), n = normalize(i.t.xyz * x.x + cross(n0, i.t.xyz) * (i.t.w * x.y) + n0 * max(.25, x.z)); if (side < 0) n = -n;
                half3 v = normalize(i.v), l = _Lamp.xyz; half d = dot(n, l), nv = saturate(dot(n, v)), fr = 1 - nv; fr *= fr; half3 wrap = lerp(half3(.1, .1, .1), half3(.42, .22, .16), m.g), key = saturate((d + wrap) / (1 + wrap));
                half3 lit = i.amb * 1.3 + _SdLift.rgb * 1.6 + _LampC.rgb * key + SdGun(i.v, n); half g = saturate(_Gloss * .5 + m.r * .6), p = exp2(3 + 6 * g); half3 h = normalize(l + v); half s = exp2((dot(n, h) - 1) * p * 1.4) * (p * .05 + .2) * saturate(d * 3 + .2);
                half3 o = c * lit + _LampC.rgb * (s * (.05 + m.r * .4)) + i.amb * (fr * fr * (.12 + m.r * .35)) + _Rim.rgb * (_Rim.a * fr * fr * saturate(n.y * .35 + .8)); o = lerp(o, o * .3, _Dark) + _Hurt.rgb * (_Hurt.a * (.2 + fr)); o = lerp(o, i.air.rgb, i.air.a * .8); return half4(SdFilm(o), 1);
            }
            ENDCG
        }
        // the glow around him, in his team's colour: the same body a little fatter, only where he himself is not. Near and far it is as wide
        // on the screen, so an enemy at the end of the street can be seen; walls hide it
        Pass
        {
            Tags { "LightMode" = "Always" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Front
            Stencil { Ref 9 Comp NotEqual }
            CGPROGRAM
            #pragma vertex vg
            #pragma fragment fg
            #pragma target 3.5
            struct g2f { float4 pos : SV_POSITION; half3 n : TEXCOORD0; half3 v : TEXCOORD1; };
            g2f vg (ai v) { g2f o; float3 w = mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz, e = _WorldSpaceCameraPos - w; half3 n = UnityObjectToWorldNormal(v.n); float l = length(e); w += n * (clamp(l * .0062, .022, .17) * _Wide * step(.01, _Glow.a)); o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.n = n; o.v = e / max(l, .01); return o; }
            half4 fg (g2f i) : SV_Target { half k = saturate(-dot(normalize(i.n), normalize(i.v)) * 1.7); k = k * (2 - k); return half4(_Glow.rgb, k * _Glow.a * _Fade); }
            ENDCG
        }
    }
}
