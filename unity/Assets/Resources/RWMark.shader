// Bullet marks on real things. The phone only knows roughly how far a wall is, so a mark placed exactly on it would flicker
// in and out of the wall. Here the mark is drawn where it is, but sorted as if it were a little nearer, so it stays whole
// while people and furniture in front still cover it. Colour and fading come with every corner: all marks are one mesh.
Shader "RoomWars/Mark"
{
    Properties { _MainTex ("Marks", 2D) = "white" {} _Color ("Colour", Color) = (1,1,1,1) [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 5 [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 10 _Near ("Pull", Float) = .06 _Light ("Room light counts", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend [_Src] [_Dst] ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; half4 _Color; float _Near, _Light, _RWLight;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            v2f vert (float4 v : POSITION, float2 uv : TEXCOORD0, float4 c : COLOR)
            {
                v2f o; float3 w = mul(unity_ObjectToWorld, v).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.uv = uv; o.c = c * _Color;
                float3 e = _WorldSpaceCameraPos - w; float d = length(e); float4 q = mul(UNITY_MATRIX_VP, float4(w + e / max(d, .01) * min(d * .4, .05 + d * _Near), 1));
                o.pos.z = q.z / q.w * o.pos.w; return o;
            }
            fixed4 frag (v2f i) : SV_Target { half4 c = tex2D(_MainTex, i.uv) * i.c; c.rgb *= lerp(1, _RWLight > 0 ? _RWLight : 1, _Light); return c; }
            ENDCG
        }
    }
}
