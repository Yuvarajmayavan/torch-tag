// What is behind an opened door: a deep corridor of light, in the colour of the team that opened it.
Shader "RoomWars/SdInside"
{
    Properties { _Color ("Colour", Color) = (1,.75,.3,1) _Open ("Open", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "Always" } Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "SdLight.cginc"
            half4 _Color; half _Open;
            struct ai { float4 p : POSITION; float2 u : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 u : TEXCOORD0; float3 e : TEXCOORD1; };      // the quad is 1.5 x 2.35 metres and looks along its own -z
            v2f vert (ai v) { v2f o; o.pos = UnityObjectToClipPos(v.p); o.u = (v.u - float2(.5, 0)) * float2(1.5, 2.35); o.e = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; return o; }
            half4 frag (v2f i) : SV_Target
            {
                float3 p = float3(i.u, 0), d = normalize(p - i.e); float3 s = d < 0 ? -1 : 1; float3 id = 1 / (abs(d) + 1e-4); float tx = (.75 - p.x * s.x) * id.x, ty = ((d.y > 0 ? 2.35 - p.y : p.y)) * id.y, tz = 7 * id.z, t = min(min(tx, ty), tz); float3 q = p + d * t; half z = saturate(q.z / 7);
                // ribs on the walls, a bright end
                half rib = smoothstep(.35, .5, abs(frac(q.z * 1.1 - _Time.y * .35) - .5)); half2 m = half2(q.x / .75, q.y / 1.175 - 1); half end = saturate(1 - dot(m, m) * .55); half3 c = _Color.rgb * (.10 + z * z * 1.5 + rib * (.35 + z)); c += (_Color.rgb * .5 + .5) * (t >= tz - .001 ? 2.2 * end : pow(z, 5) * 2.4);
                return half4(SdFilm(c * _Open), 1);
            }
            ENDCG
        }
    }
}
