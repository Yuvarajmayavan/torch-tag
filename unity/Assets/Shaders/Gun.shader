// Room Wars gun paint: the look of a polished game weapon on low-poly models. Lit by the scene's main light and
// the room's ambient light, plus a studio reflection (bright softboxes above, dark floor), a rim of light on the
// edges and fine grain. Skins: 0 factory paint, 1 camo (three-colour pattern in model space), 2 polished metal
// (gold, chrome), 3 neon (dark body with glowing edges).
Shader "RoomWars/Gun"
{
    Properties
    {
        _Color ("Base", Color) = (.5,.5,.5,1)
        _Skin ("Skin mode", Float) = 0
        _C1 ("Skin colour 1", Color) = (.3,.35,.2,1)
        _C2 ("Skin colour 2", Color) = (.2,.22,.14,1)
        _C3 ("Skin colour 3", Color) = (.45,.42,.3,1)
        _Paint ("Paint this part", Float) = 1
        _Gloss ("Gloss", Range(0,1)) = .45
        _Metal ("Metal", Range(0,1)) = .2
        _CamoScale ("Camo scale", Float) = 2.5
        _Flash ("Muzzle light", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            fixed4 _Color, _C1, _C2, _C3, _Flash; float _Skin, _Paint, _Gloss, _Metal, _CamoScale;
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; float3 op : TEXCOORD2; float3 on : TEXCOORD3; float3 sh : TEXCOORD4; };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal(v.normal);
                o.op = v.vertex.xyz; o.on = v.normal; o.sh = ShadeSH9(float4(o.wn, 1));
                return o;
            }
            float hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p) { return noise(p) * .55 + noise(p * 2.1) * .3 + noise(p * 4.3) * .15; }
            // a photo studio: bright softboxes overhead and to the left, a dark floor, a cool horizon
            float3 studio(float3 r)
            {
                float up = saturate(r.y * .5 + .5);
                float3 c = lerp(float3(.03,.035,.04), float3(.32,.36,.42), smoothstep(.35, .75, up));
                c += float3(1.2,1.15,1.05) * smoothstep(.86, .97, up) * .9;
                c += float3(.9,.95,1.05) * pow(saturate(dot(r, normalize(float3(-.8,.35,.3)))), 18) * 1.4;
                c += float3(.25,.55,.7) * pow(saturate(1 - abs(r.y)), 14) * .5;
                return c;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn); float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float3 base = _Color.rgb; float metal = _Metal, gloss = _Gloss; float3 emis = 0;
                if (_Skin > .5 && _Skin < 1.5 && _Paint > .5)
                {
                    float c = fbm(i.op * _CamoScale);
                    float c2 = fbm(i.op * _CamoScale * 1.7 + 11.3);
                    base = c < .42 ? _C1.rgb : (c2 < .45 ? _C2.rgb : _C3.rgb);
                    gloss = .25; metal = 0;
                }
                else if (_Skin > 1.5 && _Skin < 2.5)
                {
                    base = _Paint > .5 ? _C1.rgb : _C2.rgb; metal = .95; gloss = .82;
                }
                else if (_Skin > 2.5)
                {
                    base = _Paint > .5 ? _C2.rgb : float3(.03,.03,.035); metal = .4; gloss = .7;
                    float edge = pow(1 - saturate(abs(dot(n, v))), 3);
                    float lines = smoothstep(.93, .99, frac(i.op.z * 6 + i.op.y * 2));
                    emis = _C1.rgb * (edge * 1.6 + lines * .9 * _Paint);
                }
                else if (_Skin > -.5 && _Skin < .5 && _Paint > .5)
                {
                    base = _Color.rgb;
                }
                // fine grain so flat faces don't look like plastic
                base *= .9 + .2 * noise(i.op * 28);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = saturate(dot(n, l));
                float3 h = normalize(l + v);
                float sp = pow(saturate(dot(n, h)), lerp(8, 160, gloss)) * lerp(.15, 1.2, gloss);
                float fres = pow(1 - saturate(dot(n, v)), 4);
                float3 r = reflect(-v, n);
                float3 env = studio(r);
                float3 diff = base * (1 - metal * .85);
                float3 specCol = lerp(float3(.06,.06,.06), base, metal);
                float3 col = diff * (_LightColor0.rgb * ndl + i.sh * 1.1 + .06);
                col += _LightColor0.rgb * sp * specCol * 1.6;
                col += env * lerp(specCol, 1, fres) * lerp(.18, 1, gloss) * (metal * .8 + .25);
                col += fres * float3(.5,.6,.7) * .25;
                col += _Flash.rgb * (ndl * .3 + .7) * base * 2;
                col += emis;
                return fixed4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            fixed4 _Color; float _Gloss;
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; LIGHTING_COORDS(2,3) };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal(v.normal);
                TRANSFER_VERTEX_TO_FRAGMENT(o); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn); float3 l = normalize(_WorldSpaceLightPos0.xyz - i.wp * _WorldSpaceLightPos0.w);
                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float att = LIGHT_ATTENUATION(i);
                float ndl = saturate(dot(n, l));
                float sp = pow(saturate(dot(n, normalize(l + v))), 60) * _Gloss;
                return fixed4(_LightColor0.rgb * att * (ndl * _Color.rgb + sp), 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
