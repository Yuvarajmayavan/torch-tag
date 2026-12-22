// Paints a player's face onto a fighter's head picture. Pass 0: the head in the player's skin tone. Pass 1: the photo, point by
// point in its place, light matched, soft at the edge.
Shader "RoomWars/FaceBake"
{
    Properties { _MainTex ("Head", 2D) = "white" {} _Mask ("Skin (g)", 2D) = "black" {} _Photo ("Photo", 2D) = "gray" {} _Tint ("Skin tone / 2", Color) = (.5,.5,.5,1) }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Mask, _Photo; half4 _Tint;
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag (v2f_img i) : SV_Target { half3 c = tex2D(_MainTex, i.uv).rgb; half k = tex2D(_Mask, i.uv).g; return fixed4(saturate(c * lerp(half3(1,1,1), _Tint.rgb * 2, k)), 1); }
            ENDCG
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct a { float4 v : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; }; struct f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            f vert (a i) { f o; o.p = float4(i.v.xy, .5, 1);
            #if UNITY_UV_STARTS_AT_TOP
            o.p.y = -o.p.y;
            #endif
            o.uv = i.uv; o.c = i.c; return o; }
            fixed4 frag (f i) : SV_Target { half3 c = tex2D(_Photo, i.uv).rgb * i.c.rgb * 3; half k = i.c.a; return fixed4(saturate(c), k * k * (3 - 2 * k)); }
            ENDCG
        }
    }
}
