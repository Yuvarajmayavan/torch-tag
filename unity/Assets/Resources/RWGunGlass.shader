// See-through parts of Gun Studio guns: sight lenses and clear magazines. In Resources so it is always in the app.
Shader "RoomWars/GunGlass"
{
    Properties { _Color ("Tint (alpha = how solid)", Color) = (.2,.35,.5,.2) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal(v.normal); return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn), v = normalize(_WorldSpaceCameraPos - i.wp), r = reflect(-v, n);
                float fres = pow(1 - saturate(abs(dot(n, v))), 3);
                float shine = smoothstep(.8, .97, r.y * .5 + .5) * .6 + fres * .5;
                return fixed4(_Color.rgb + shine, saturate(_Color.a + shine * .5));
            }
            ENDCG
        }
    }
}
