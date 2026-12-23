// Invisible floor that only shows the shadows that robots and people cast on the real floor (or on a painted one).
// Drawn right after the picture behind everything and before anybody stands on it: whoever is in front of a shadow is simply drawn
// over it. Until 0.9.38 it asked a second, whole picture of distances for that, which phones do not make on their own: there it hid
// every shadow, and still cost its time (0.9.39).
Shader "TorchTag/ShadowCatcher"
{
    Properties
    {
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "Queue" = "Background+30" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend Zero OneMinusSrcAlpha
            ZWrite Off
            // the phone knows how far away the real things are, but only roughly: the floor may lie a little in front of its own shadow
            // (2 cm at 1 m, 20 cm at 3 m), a sofa or a bed hides it
            Offset 0, -18000
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            fixed _ShadowStrength;
            struct v2f { float4 pos : SV_POSITION; SHADOW_COORDS(0) };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); TRANSFER_SHADOW(o); return o; }
            #if defined(SHADOWS_SCREEN) && defined(UNITY_NO_SCREENSPACE_SHADOWS) && defined(SHADOWS_NATIVE)
            // on a phone: four looks around the place make the edge soft instead of a staircase
            float4 _ShadowMapTexture_TexelSize;
            half light (v2f i)
            {
                float3 c = i._ShadowCoord.xyz / i._ShadowCoord.w; float2 e = _ShadowMapTexture_TexelSize.xy;
                half s = UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + e * float2(-.6, -1.5), c.z)) + UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + e * float2(1.5, -.6), c.z)) + UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + e * float2(.6, 1.5), c.z)) + UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + e * float2(-1.5, .6), c.z));
                return _LightShadowData.r + s * .25 * (1 - _LightShadowData.r);
            }
            #else
            half light (v2f i) { return SHADOW_ATTENUATION(i); }
            #endif
            fixed4 frag (v2f i) : SV_Target { return fixed4(0, 0, 0, (1 - light(i)) * _ShadowStrength); }
            ENDCG
        }

        // on a computer the shadows are worked out from a picture of distances: this puts the floor into it
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert (appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag (v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
