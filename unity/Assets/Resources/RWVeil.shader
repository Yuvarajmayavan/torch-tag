// The last boss's shield: a dome of dark red light with a honeycomb in it, bright where it is hit.
Shader "RoomWars/Veil"
{
    Properties { _Color ("Colour", Color) = (1,.16,.06,1) _Hit ("Hit", Range(0,1)) = 0 _Show ("There", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One ZWrite Off Cull Back
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Hit, _Show;
            struct v2f { float4 pos : SV_POSITION; float3 o : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.o = v.vertex.xyz * 2; o.n = UnityObjectToWorldNormal(v.normal); o.v = WorldSpaceViewDir(v.vertex); return o; }
            float hex (float2 p) { p.x *= 1.1547; p.y += fmod(abs(floor(p.x)), 2) * .5; p = abs(frac(p) - .5); return abs(max(p.x * 1.5 + p.y, p.y * 2) - 1); }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.o); float f = pow(1 - saturate(dot(normalize(i.n), normalize(i.v))), 2.4), t = _Time.y; float2 uv = float2(atan2(n.x, n.z) * 5.1, n.y * 7.5); float e = smoothstep(.12, .0, hex(uv)), w = .5 + .5 * sin(n.y * 9 - t * 3.1 + sin(n.x * 5 + t) * 1.4);
                float a = f * .85 + e * (.10 + .32 * w * w) + _Hit * (e * .8 + .12); a *= smoothstep(0, .15, _Show * 1.15 - (n.y * .5 + .5)); return fixed4(_Color.rgb * a + _Hit * f * .3, 1);
            }
            ENDCG
        }
    }
}
