// Room Wars gun paint: the look of a polished game weapon on low-poly models. Lit by the scene's main light and
// the room's ambient light, plus a studio reflection (bright softboxes above, dark floor), a rim of light on the
// edges and fine grain. Skins: 0 factory paint, 1 camo (three-colour pattern in model space), 2 polished metal
// (gold, chrome), 3 neon (dark body with glowing edges), 4 carbon fibre, 5 digital camo, 6 plasma (animated glowing
// veins), 7 spectre (colour-shifting anodised metal).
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
        _CamoScale ("Camo scale (patches a metre)", Float) = 13
        _Flash ("Muzzle light", Color) = (0,0,0,0)
        _MainTex ("Texture (live-content guns)", 2D) = "white" {}
        _UseTex ("Use texture", Float) = 0
        _Glow ("Own light (Gun Studio)", Color) = (0,0,0,0)
        _GlowTex ("Where it glows", 2D) = "white" {}
        _Unit ("Metres per model unit", Float) = 1
        _AO ("Use baked shade (vertex colour)", Float) = 0
        _Heat ("Barrel glow", Range(0,1)) = 0
        _HeatZ ("Muzzle position", Float) = 1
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
            fixed4 _Color, _C1, _C2, _C3, _Flash; float _Skin, _Paint, _Gloss, _Metal, _CamoScale, _UseTex, _Unit, _AO, _Heat, _HeatZ; fixed4 _Glow;
            sampler2D _MainTex, _GlowTex; float4 _MainTex_ST; half4 _RWEnv; sampler3D _RWNoise;
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; float3 op : TEXCOORD2; float3 on : TEXCOORD3; float3 sh : TEXCOORD4; float3 uv : TEXCOORD5; };
            struct vin { float4 vertex : POSITION; float3 normal : NORMAL; float4 texcoord : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert (vin v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal(v.normal);
                o.op = v.vertex.xyz * _Unit; o.on = v.normal; o.sh = ShadeSH9(float4(o.wn, 1));
                o.uv.xy = TRANSFORM_TEX(v.texcoord, _MainTex); o.uv.z = lerp(1, v.color.r, _AO);
                return o;
            }
            float hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            // 32 x 32 x 32 random numbers (TT.Noise), and the graphics chip mixes the eight around a place by itself. Until 0.9.38 every dot of a
            // gun worked out up to 56 random numbers on its own: on a weak phone that was a big part of the whole picture's time
            float noise(float3 x) { float3 f = frac(x); return tex3D(_RWNoise, (floor(x) + f * f * (3 - 2 * f) + .5) / 32).r; }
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
                    base = lerp(_C1.rgb, lerp(_C2.rgb, _C3.rgb, smoothstep(.438, .462, c2)), smoothstep(.408, .432, c));
                    gloss = .25; metal = 0;
                }
                else if (_Skin > 1.5 && _Skin < 2.5)
                {
                    base = _Paint > .5 ? _C1.rgb : _C2.rgb; metal = .95; gloss = .82;
                }
                else if (_Skin > 3.5 && _Skin < 4.5)
                {
                    // carbon fibre: a fine 2x2 twill weave, each strand catching the light along its own direction
                    float2 q = (i.op.zy + i.op.xx * .5) * 90; float2 cell = floor(q); float2 f = frac(q);
                    float dirA = fmod(cell.x + cell.y, 2) < 1 ? 1 : 0;
                    float strand = dirA > .5 ? sin(f.x * 3.14159) : sin(f.y * 3.14159);
                    base = (_Paint > .5 ? lerp(_C2.rgb, _C1.rgb, strand * .8) : _C2.rgb * .8);
                    metal = .25; gloss = .86;
                    emis = (_Paint > .5 ? 1 : 0) * _C1.rgb * .12 * pow(saturate(dot(reflect(-v, n), normalize(float3(dirA - .5, .6, .4)))), 6);
                }
                else if (_Skin > 4.5 && _Skin < 5.5 && _Paint > .5)
                {
                    // digital camo: square pixels in three colours, two sizes
                    float3 p1 = floor(i.op * _CamoScale * 6), p2 = floor(i.op * _CamoScale * 3);
                    float a1 = hash(p1 + 3.1), a2 = hash(p2 + 7.7);
                    base = a2 < .33 ? _C1.rgb : (a1 < .5 ? _C2.rgb : _C3.rgb);
                    gloss = .3; metal = 0;
                }
                else if (_Skin > 5.5 && _Skin < 6.5)
                {
                    // plasma: dark armour with glowing energy veins flowing along the gun
                    base = _Paint > .5 ? _C2.rgb : float3(.025,.025,.03); metal = .55; gloss = .78;
                    float f1 = fbm(i.op * 7 + float3(_Time.y * .35, 0, _Time.y * .6));
                    float vein = 1 - abs(f1 * 2 - 1); vein = pow(saturate(vein), 10);
                    float pulse = .75 + .25 * sin(_Time.y * 3 + i.op.z * 20);
                    emis = lerp(_C1.rgb, _C3.rgb, f1) * vein * 2.4 * pulse * _Paint + _C1.rgb * pow(1 - saturate(abs(dot(n, v))), 4) * .6;
                }
                else if (_Skin > 6.5 && _Skin < 7.5)
                {
                    // spectre: anodised titanium whose colour shifts with the viewing angle
                    float t = saturate(dot(n, v)); float ph = t * 3.2 + i.op.z * 2;
                    float3 film = .5 + .5 * cos(6.2832 * (ph + float3(0, .33, .67)));
                    base = _Paint > .5 ? lerp(_C1.rgb, film, .85) : _C2.rgb; metal = .9; gloss = .8;
                }
                else if (_Skin > 2.5 && _Skin < 3.5)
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
                // a downloaded (glTF) gun keeps its own painted texture; a skin keeps the texture's light and dark as detail
                if (_UseTex > .5)
                {
                    float3 tx = tex2D(_MainTex, i.uv.xy).rgb;
                    bool skinned = _Paint > .5 && _Skin > .5;
                    base = skinned ? base * (.55 + .9 * dot(tx, float3(.3, .59, .11))) : base * tx;
                }
                if (_Glow.r + _Glow.g + _Glow.b > .01) emis += _Glow.rgb * tex2D(_GlowTex, i.uv.xy).rgb;
                // fine grain so flat faces don't look like plastic
                base *= .9 + .2 * noise(i.op * 28);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = saturate(dot(n, l));
                float3 h = normalize(l + v);
                float sp = pow(saturate(dot(n, h)), lerp(8, 160, gloss)) * lerp(.15, 1.2, gloss);
                float fres = 1 - saturate(dot(n, v)); fres *= fres; fres *= fres;
                float3 r = reflect(-v, n);
                float3 place = lerp(1, _RWEnv.rgb, _RWEnv.a), env = studio(r) * place;          // in a film or at night the gun mirrors the light of that place
                // baked shade: joints and corners are dark, open edges catch the light
                float ao = i.uv.z; env *= ao * ao * 1.15; base *= .35 + .75 * ao;
                if (_Heat > .02) emis += float3(1, .22, .03) * _Heat * 1.8 * smoothstep(_HeatZ - .2, _HeatZ - .02, i.op.z);
                float3 diff = base * (1 - metal * .85);
                float3 specCol = lerp(float3(.06,.06,.06), base, metal);
                float3 col = diff * (_LightColor0.rgb * ndl + i.sh * 1.1 + .06 * place);
                col += _LightColor0.rgb * sp * specCol * 1.6 * ao;
                col += env * lerp(specCol, 1, fres) * lerp(.18, 1, gloss) * (metal * .8 + .25);
                col += fres * float3(.5,.6,.7) * .25 * place;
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
