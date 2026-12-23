// Robots: painted metal with scratches, bumps and lamps. Until 0.9.38 they were painted by the model format's own shader, which can
// do everything a film needs and took more than half of a fight's whole picture time (three robots, tools: play test "cost of a
// fight's picture"). This one does what is seen: the paint, the bumps, one sun, the light of the room, its mirror image on the metal,
// a flash of the muzzle, the glow when it is hit. The names of the values are the model format's, so the textures go straight in.
Shader "RoomWars/Robot"
{
    Properties
    {
        baseColorTexture ("Paint", 2D) = "white" {}
        [NoScaleOffset] normalTexture ("Bumps", 2D) = "bump" {}
        [NoScaleOffset] metallicRoughnessTexture ("Roughness (g), metal (b)", 2D) = "white" {}
        baseColorFactor ("Tint", Color) = (1,1,1,1)
        emissiveFactor ("Own light", Color) = (0,0,0,1)
        _Cull ("Sides that are not drawn", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull [_Cull]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ VERTEXLIGHT_ON
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D baseColorTexture, normalTexture, metallicRoughnessTexture; float4 baseColorTexture_ST; fixed4 baseColorFactor, emissiveFactor;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wn : TEXCOORD1; float3 wp : TEXCOORD2; half3 around : TEXCOORD3; };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal(v.normal); o.uv = TRANSFORM_TEX(v.texcoord, baseColorTexture);
                o.around = max(0, ShadeSH9(float4(o.wn, 1)));
                #ifdef VERTEXLIGHT_ON
                o.around += Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0, unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb, unity_4LightAtten0, o.wp, o.wn);
                #endif
                return o;
            }
            fixed4 frag (v2f i, float face : VFACE) : SV_Target
            {
                fixed4 paint = tex2D(baseColorTexture, i.uv) * baseColorFactor; half3 mr = tex2D(metallicRoughnessTexture, i.uv).rgb; half3 bump = UnpackNormal(tex2D(normalTexture, i.uv)); half metal = mr.b, smooth = 1 - mr.g;
                // the bumps lie along the picture that is wrapped around the robot: which way that runs is seen from one dot to the next
                float3 n = normalize(i.wn) * (face < 0 ? -1 : 1), px = ddx(i.wp), py = ddy(i.wp); float2 ux = ddx(i.uv), uy = ddy(i.uv); float3 t = px * uy.y - py * ux.y, b = py * ux.x - px * uy.x; float k = max(dot(t, t), dot(b, b)); k = k > 1e-20 ? 1 / sqrt(k) : 0; k *= dot(cross(px, py), n) * (ux.x * uy.y - ux.y * uy.x) < 0 ? -1 : 1;
                n = normalize(t * (k * bump.x) + b * (k * bump.y) + n * max(.2, bump.z));
                float3 v = normalize(_WorldSpaceCameraPos - i.wp), l = _WorldSpaceLightPos0.xyz, h = normalize(l + v), r = reflect(-v, n); half nl = saturate(dot(n, l)), nh = saturate(dot(n, h)), nv = saturate(dot(n, v)), up = r.y * .5 + .5;
                // the room in the metal: its own light from that side, and brighter where the lamps usually hang
                half3 room = sqrt(max(0, SHEvalLinearL0L1(half4(r, 1)))) * 1.04 * (.55 + .95 * smoothstep(.45, .95, up)); half rim = 1 - nv; rim *= rim; rim *= rim;
                half3 shine = lerp(half3(.2, .2, .2), paint.rgb, metal); half gloss = smooth * smooth; half spot = exp2((nh - 1) * (8 + 220 * gloss)) * (.12 + 1.5 * gloss);
                half3 col = paint.rgb * (.82 - .62 * metal) * (_LightColor0.rgb * nl + i.around) + _LightColor0.rgb * shine * (spot * nl) + room * lerp(shine, half3(1, 1, 1), rim * (.25 + .6 * smooth)) * (.18 + .72 * smooth);
                // the glow of a hit and of a robot that comes out of its gate: strongest at the edges, so its shape stays (the old paint left it out)
                half edge = 1 - nv; col += emissiveFactor.rgb * (.4 + .25 * nl + .9 * edge * edge);
                return fixed4(col, 1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    FallBack Off
}
