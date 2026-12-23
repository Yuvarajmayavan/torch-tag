// The phone's camera picture behind everything, like ARCore's own shader (Unlit/ARCoreBackground, Unity Companion License), and
// one thing more: it can be drawn a little turned and closer (_RWTurn), so the room goes on moving between two camera pictures
// (Steady, SteadyView.cs). Where the camera has not seen anything yet, at the very edge, the picture is mirrored, and gets darker further out.
// On a computer the same code draws a plain texture: that is how the build checks it.
Shader "RoomWars/Camera"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _EnvironmentDepth("Texture", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "ForceNoShadowCasting" = "True" }
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite On
            Lighting Off
            LOD 100
            Tags { "LightMode" = "Always" }

            GLSLPROGRAM
            #pragma multi_compile_local __ ARCORE_ENVIRONMENT_DEPTH_ENABLED
            #pragma only_renderers gles3 glcore
            #include "UnityCG.glslinc"
#ifdef SHADER_API_GLES3
#extension GL_OES_EGL_image_external_essl3 : enable
#endif
            uniform mat4 _UnityDisplayTransform;
            uniform mat4 _RWTurn;

#ifdef VERTEX
            varying vec3 place;
            void main()
            {
                gl_Position = gl_ModelViewProjectionMatrix * gl_Vertex;
                // from this place on the turned screen to its place in the picture, and from there into the texture. Straight lines stay
                // straight, so the corners are enough: z is divided out for every dot
                vec3 p = (_RWTurn * vec4(gl_MultiTexCoord0.x, gl_MultiTexCoord0.y, 1.0, 0.0)).xyz;
                place = vec3((_UnityDisplayTransform * vec4(p.x, p.z - p.y, p.z, 0.0)).xy, p.z);
            }
#endif

#ifdef FRAGMENT
            varying vec3 place;
#ifdef SHADER_API_GLES3
            uniform samplerExternalOES _MainTex;
#else
            uniform sampler2D _MainTex;
#endif
            uniform float _UnityCameraForwardScale;
#ifdef ARCORE_ENVIRONMENT_DEPTH_ENABLED
            uniform sampler2D _EnvironmentDepth;
#endif
            float ConvertDistanceToDepth(float d)
            {
                d = _UnityCameraForwardScale > 0.0 ? _UnityCameraForwardScale * d : d;
                float zBufferParamsW = 1.0 / _ProjectionParams.y;
                float zBufferParamsY = _ProjectionParams.z * zBufferParamsW;
                float zBufferParamsX = 1.0 - zBufferParamsY;
                float zBufferParamsZ = zBufferParamsX * _ProjectionParams.w;
                return (d < _ProjectionParams.y) ? 1.0 : ((1.0 / zBufferParamsZ) * ((1.0 / d) - zBufferParamsW));
            }
            void main()
            {
                vec2 at = place.xy / place.z;
                vec2 beyond = max(abs(at - 0.5) - 0.5, 0.0);
                at = 1.0 - abs(1.0 - abs(at));
                vec3 result = texture(_MainTex, at).xyz * (1.0 - 0.5 * smoothstep(0.015, 0.10, beyond.x + beyond.y));
                float depth = 1.0;
#ifdef ARCORE_ENVIRONMENT_DEPTH_ENABLED
                depth = ConvertDistanceToDepth(texture(_EnvironmentDepth, at).x);
#endif
                gl_FragColor = vec4(result, 1.0);
                gl_FragDepth = depth;
            }
#endif
            ENDGLSL
        }
    }
    FallBack Off
}
