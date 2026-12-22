// The room behind the players on the home screen: one rendered picture on a surface that has the room's real depth, so it
// shifts like a real place when the phone tilts. While something else is in front it goes out of focus (two more pictures,
// blurred like a lens does it) and the surface goes flat, so nothing stretches when the camera comes close.
Shader "RoomWars/Backdrop"
{
    Properties { _MainTex ("Room", 2D) = "black" {} _Mid ("Room, soft", 2D) = "black" {} _Far ("Room, very soft", 2D) = "black" {} _Blur ("Soft", Range(0,1)) = 0 _Dim ("Dark", Range(0,1)) = 0 _Warm ("Glow", Range(0,1)) = 0 _Eye ("Where the picture was taken", Vector) = (0,0,0,0) _Fwd ("Its direction", Vector) = (0,0,1,0) _Neon ("Neon", Range(0,2)) = 1 _T ("Time", Float) = 0 _Flat ("Outside sits in the door", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Mid, _Far; half _Blur, _Dim, _Warm; float4 _Eye, _Fwd; float _Neon, _T, _Flat;
            struct a { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; fixed4 color : COLOR; }; struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half g : TEXCOORD1; };
            v2f vert (a v)
            {
                v2f o; float3 d = v.vertex.xyz - _Eye.xyz; float z = max(.1, dot(d, _Fwd.xyz)); float k = lerp(1, min(1, 10.6 / z), _Flat); float3 p = _Eye.xyz + d * lerp(k, 13 / z, saturate(_Blur * 2.2));
                o.pos = UnityObjectToClipPos(float4(p, 1)); 
                // the wind in the palms (r: how much a place moves), the flicker of the signs (g)
                float2 q = v.texcoord; float w = sin(_T * 1.05 + q.x * 17) + .45 * sin(_T * 2.3 + q.x * 41 + q.y * 9) + .5 * sin(_T * .37); o.uv = q + v.color.r * float2(w * .0021, sin(_T * 1.4 + q.x * 29) * .0009); o.g = 1 + v.color.g * (_Neon - 1); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                half3 c, m = tex2D(_Mid, i.uv).rgb; half k = _Blur * 2;
                if (k < 1) c = lerp(tex2D(_MainTex, i.uv).rgb, m, k); else c = lerp(m, tex2D(_Far, i.uv).rgb, k - 1);
                c *= i.g + _Warm * half3(.10, .05, .02); return fixed4(c * (1 - _Dim), 1);
            }
            ENDCG
        }
    }
}
