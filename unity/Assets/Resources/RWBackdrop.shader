// The room behind the players on the home screen: one rendered picture on a surface that has the room's real depth, so it
// shifts like a real place when the phone tilts. Can go soft and dark while something else is in front.
Shader "RoomWars/Backdrop"
{
    Properties { _MainTex ("Room", 2D) = "black" {} _Blur ("Soft", Range(0,1)) = 0 _Dim ("Dark", Range(0,1)) = 0 _Warm ("Glow", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; half _Blur, _Dim, _Warm;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                half3 c;
                if (_Blur < .02) c = tex2D(_MainTex, i.uv).rgb;
                else
                {
                    float2 r = float2(.0042, .0101) * _Blur * 2; float m = 1 + _Blur * 2.4; c = tex2Dlod(_MainTex, float4(i.uv, 0, m)).rgb * 2;
                    c += tex2Dlod(_MainTex, float4(i.uv + r * float2(1, 0), 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv - r * float2(1, 0), 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv + r * float2(0, 1), 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv - r * float2(0, 1), 0, m)).rgb;
                    c += tex2Dlod(_MainTex, float4(i.uv + r * .7, 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv - r * .7, 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv + r * float2(.7, -.7), 0, m)).rgb + tex2Dlod(_MainTex, float4(i.uv + r * float2(-.7, .7), 0, m)).rgb; c *= .1;
                }
                c *= 1 + _Warm * half3(.10, .05, .02); return fixed4(c * (1 - _Dim), 1);
            }
            ENDCG
        }
    }
}
