// What the seventh door does to the player's own floor: a kolam of rice flour in front of it, the shade under the door, and the
// light of the two clay lamps. Red: flour. Green: shade. Blue: light.
Shader "RoomWars/Kolam"
{
    Properties { _MainTex ("Flour, shade, light", 2D) = "black" {} _LampK ("Lamps", Range(0,3)) = 1 _LampC ("Their colour", Color) = (1,.62,.30,1) _Room ("Room light", Color) = (.8,.8,.8,1) _Show ("There", Range(0,1)) = 1 _Pool ("Light on the floor", Range(0,1)) = .4 }
    SubShader
    {
        Tags { "Queue" = "Transparent-30" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; half4 _LampC, _Room; half _LampK, _Show, _Pool;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (float4 v : POSITION, float2 uv : TEXCOORD0) { v2f o; o.pos = UnityObjectToClipPos(v); o.uv = uv; return o; }
            half4 frag (v2f i) : SV_Target
            {
                half3 t = tex2D(_MainTex, i.uv).rgb; half pool = t.b * t.b * 4 * _LampK, k = t.r * _Show, a = saturate(k * .96 + t.g * _Show * .62 * (1 - k));
                half3 light = min(1.05, _Room.rgb + _LampC.rgb * pool * .75); return half4((k * light * .94 + (1 - k) * _LampC.rgb * pool * _Pool) , a);
            }
            ENDCG
        }
    }
}
