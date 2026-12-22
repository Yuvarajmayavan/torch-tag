// A thin glowing line around a real person, drawn from the body shape the phone found. Nothing inside the line.
Shader "RoomWars/Outline"
{
    Properties { [PerRendererData] _MainTex ("Shape", 2D) = "black" {} _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            struct a { float4 v : POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; }; struct f { float4 p : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            f vert (a i) { f o; o.p = UnityObjectToClipPos(i.v); o.c = i.c; o.uv = i.uv; return o; }
            half S (float2 u) { return tex2D(_MainTex, u).a; }
            fixed4 frag (f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy; half m = S(i.uv) * .36 + (S(i.uv + t * float2(1.4, 0)) + S(i.uv - t * float2(1.4, 0)) + S(i.uv + t * float2(0, 1.4)) + S(i.uv - t * float2(0, 1.4))) * .16;
                half line_ = saturate(1 - abs(m - .5) * 5.2), glow = saturate(1 - abs(m - .38) * 2.6); float2 e = saturate(min(i.uv, 1 - i.uv) * 14); return fixed4(lerp(i.c.rgb, 1, line_ * .35), i.c.a * (line_ * .95 + glow * glow * .28) * e.x * e.y);
            }
            ENDCG
        }
    }
}
