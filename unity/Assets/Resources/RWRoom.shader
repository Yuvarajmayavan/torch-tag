// The player's real room, seen through the phone's camera, gets dark during a scene of the story, and the light of the seventh
// door, of the voice without a body, of a small golden light falls on the real floor and the real walls. Drawn right over the
// camera picture, before anything virtual. Twice the product, so it can make the picture darker and brighter.
Shader "RoomWars/Room"
{
    Properties { _Night ("Night", Color) = (1,1,1,0) }
    SubShader
    {
        Tags { "Queue" = "Background+10" "RenderType" = "Background" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend DstColor SrcColor
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Night, _DoorC, _LampC, _Flash; float4 _DoorP, _DoorIn, _LampP; float _FloorY;
            struct v2f { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; float2 s : TEXCOORD1; };
            // the sheet's corners are the corners of the screen, wherever the camera looks
            v2f vert (float4 v : POSITION)
            {
                v2f o; o.pos = float4(v.x, v.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1); o.s = v.xy; float4 h = mul(unity_CameraInvProjection, float4(v.xy, 1, 1)); float3 e = h.xyz / h.w; e /= max(1e-4, abs(e.z)); e.z = -e.z; o.ray = mul((float3x3)unity_CameraToWorld, e); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.ray), o = _WorldSpaceCameraPos; float down = d.y < -.012 ? min(40, (_FloorY - o.y) / d.y) : 40; float3 f = o + d * down; half onFloor = smoothstep(16, 7, down); half3 l = 0;
                // the door: a path of light on the floor in front of it, and a glow on what stands around it
                float3 q = f - _DoorP.xyz; float z = -dot(q.xz, _DoorIn.xz), x = abs(q.x * _DoorIn.z - q.z * _DoorIn.x); half way = onFloor * smoothstep(-.10, .30, z) * smoothstep(1, .10, x / (.66 + max(0, z) * .46)) / (1 + .24 * z * z);
                float3 m = _DoorP.xyz + float3(0, 1.05, 0) - _DoorIn.xyz * .45 - o; float t = max(0, dot(m, d)); m -= d * t; m.y *= .72; half halo = 1 / (1 + 1.15 * dot(m, m)); l += _DoorC.rgb * (way * 1.35 + halo * halo * .95);
                // one small light that moves
                m = _LampP.xyz - o; t = max(0, dot(m, d)); m -= d * t; halo = 1 / (1 + 4.5 * dot(m, m)); q = f - _LampP.xyz; l += _LampC.rgb * (halo * halo * .75 + onFloor * .85 / (1 + 2.2 * dot(q, q)));
                half v = dot(i.s, i.s) * .5; half3 a = lerp(half3(1, 1, 1), _Night.rgb * (1 - .55 * v), _Night.a) + _Flash.rgb * (.65 + .35 * i.s.x * _Flash.a);
                float n = frac(52.9829189 * frac(dot(i.pos.xy, float2(.06711056, .00583715)))) - .5;   // a grain too fine to see, or the soft light would show rings
                return fixed4(min(half3(1, 1, 1), (a + l) * .5 + n * .0085), 1);
            }
            ENDCG
        }
    }
}
