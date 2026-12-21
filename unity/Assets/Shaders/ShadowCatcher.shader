// Invisible floor that only shows the shadows robots cast on the real floor.
// Draws over the camera image (ZTest Always, so the real floor's depth never cuts it up),
// but steps aside where a robot is in front of it (checked against the robots' own depth).
Shader "TorchTag/ShadowCatcher"
{
    Properties
    {
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+49" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            fixed _ShadowStrength;

            struct v2f
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(0)
                float4 scr : TEXCOORD1;
                float eye : TEXCOORD2;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.scr = ComputeScreenPos(o.pos);
                o.eye = -UnityObjectToViewPos(v.vertex).z;
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.scr)));
                clip(scene - i.eye + 0.03);
                fixed a = (1 - SHADOW_ATTENUATION(i)) * _ShadowStrength;
                return fixed4(0, 0, 0, a);
            }
            ENDCG
        }

        // writes the floor into the depth texture, so the screen-space shadows have a surface to land on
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
