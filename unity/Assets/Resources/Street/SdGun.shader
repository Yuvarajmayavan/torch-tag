// A gun in somebody else's hands: one mesh with its colours in the corners, lit like the person who carries it.
Shader "RoomWars/SdGun"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+28" }
        Pass
        {
            Tags { "LightMode" = "Always" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            half4 _AX, _BX, _AY, _BY, _AZ, _BZ; float4 _Lamp; half4 _LampC;
            struct ai { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
            struct v2f { float4 pos : SV_POSITION; half4 c : TEXCOORD0; half3 n : TEXCOORD1; half3 v : TEXCOORD2; half3 amb : TEXCOORD3; half4 air : TEXCOORD4; };
            v2f vert (ai v) { v2f o; float3 w = mul(unity_ObjectToWorld, float4(v.p.xyz, 1)).xyz; o.v = _WorldSpaceCameraPos - w; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); half3 n = UnityObjectToWorldNormal(v.n), q = n * n; o.n = n; o.c = half4(v.c.rgb * v.c.rgb * .55, v.c.a); o.amb = (n.x > 0 ? _AX.rgb : _BX.rgb) * q.x + (n.y > 0 ? _AY.rgb : _BY.rgb) * q.y + (n.z > 0 ? _AZ.rgb : _BZ.rgb) * q.z; o.air = SdAir(w); return o; }
            half4 frag (v2f i) : SV_Target
            {
                half3 n = normalize(i.n), v = normalize(i.v), l = _Lamp.xyz, h = normalize(l + v); half d = saturate(dot(n, l)), f = 1 - saturate(dot(n, v)); f *= f; half s = exp2((dot(n, h) - 1) * (12 + 60 * i.c.a)) * (.3 + i.c.a);
                half3 o = i.c.rgb * (i.amb + _SdLift.rgb * 1.5 + _LampC.rgb * d + SdGun(i.v, n)) + (_LampC.rgb + i.amb) * (s * .35 + f * f * .22); return half4(SdFilm(lerp(o, i.air.rgb, i.air.a * .8)), 1);
            }
            ENDCG
        }
    }
}
