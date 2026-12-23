// Fireworks far behind a film set. They shine only where the picture of that set shows sky, so palm leaves and roofs stay in front.
Shader "RoomWars/Sky"
{
    Properties { _MainTex ("Spark", 2D) = "white" {} _TintColor ("Light", Color) = (.5,.5,.5,.5) _Mask ("Where the sky is", 2D) = "white" {} _Eye ("Where the picture was taken", Vector) = (0,0,0,0) _R ("Its right", Vector) = (1,0,0,0) _U ("Its up", Vector) = (0,1,0,0) _F ("Its direction", Vector) = (0,0,1,0) }
    SubShader
    {
        Tags { "Queue" = "Background+60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha One Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Mask; half4 _TintColor; float4x4 _ToRig; float4 _Eye, _R, _U, _F;
            struct a { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; }; struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 q : TEXCOORD1; };
            v2f vert (a v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; float3 d = mul(_ToRig, float4(mul(unity_ObjectToWorld, v.vertex).xyz, 1)).xyz - _Eye.xyz; o.q = float3(dot(d, _R.xyz), dot(d, _U.xyz), dot(d, _F.xyz)); return o; }
            fixed4 frag (v2f i) : SV_Target { half4 c = 2 * i.color * _TintColor * tex2D(_MainTex, i.uv); float2 m = i.q.xy / max(.01, i.q.z) * .5 + .5; c.a = saturate(c.a) * tex2D(_Mask, m).r; return c; }
            ENDCG
        }
    }
}
